using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Sps.Apim.SelfServe.Application.AccountManagement;
using Sps.Apim.SelfServe.Application.Notifications;
using Sps.Apim.SelfServe.Domain.Constants;
using Sps.Apim.SelfServe.Domain.Entities;
using Sps.Apim.SelfServe.Infrastructure.AccountManagement;
using Sps.Apim.SelfServe.Infrastructure.Persistence;
using Xunit;

namespace Sps.Apim.SelfServe.UnitTests;

public sealed class AccessRequestServiceTests
{
    [Fact]
    public async Task SubmitAsync_trims_and_persists_request_before_sending_notification()
    {
        await using var dbContext = CreateDbContext();
        var notifications = new FakeNotifications();
        var service = CreateService(dbContext, notifications);
        var request = new AccessRequestRequest
        {
            FirstName = " Ada ",
            LastName = " Lovelace ",
            Email = " ada@example.com ",
            RequestType = " Onboard a new API ",
            Reason = " Needs access "
        };

        await service.SubmitAsync(request, TestContext.Current.CancellationToken);

        var saved = await dbContext.AccessRequests.SingleAsync(TestContext.Current.CancellationToken);
        Assert.NotEqual(Guid.Empty, saved.Id);
        Assert.Equal("Ada", saved.FirstName);
        Assert.Equal("Lovelace", saved.LastName);
        Assert.Equal("ada@example.com", saved.Email);
        Assert.Equal(" Onboard a new API ", saved.RequestType);
        Assert.Equal("Needs access", saved.Reason);
        Assert.Equal(AccessRequestStatuses.AwaitingReview, saved.Status);
        Assert.Equal("ada@example.com", Assert.Single(notifications.SubmittedRequests).Email);
    }

    [Fact]
    public async Task GetAllAsync_orders_newest_first_and_GetCountAsync_counts_only_pending()
    {
        await using var dbContext = CreateDbContext();
        var oldest = Request("old@example.com", DateTimeOffset.UtcNow.AddDays(-2));
        var newest = Request("new@example.com", DateTimeOffset.UtcNow);
        var decided = Request("decided@example.com", DateTimeOffset.UtcNow.AddDays(-1));
        decided.Status = AccessRequestStatuses.Rejected;
        dbContext.AccessRequests.AddRange(oldest, newest, decided);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = CreateService(dbContext);

        var results = await service.GetAllAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            [newest.Email, decided.Email, oldest.Email],
            results.Select(result => result.Email));
        Assert.Equal(2, await service.GetCountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(oldest.Id, (await service.GetAsync(oldest.Id, TestContext.Current.CancellationToken))!.Id);
        Assert.Null(await service.GetAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("", "Rejected", "Enter a decision note.")]
    [InlineData("  ", "Rejected", "Enter a decision note.")]
    [InlineData("Reviewed", "Invalid", "Select a valid request outcome.")]
    public async Task RecordDecisionAsync_rejects_missing_note_or_invalid_outcome(
        string note,
        string outcome,
        string expectedMessage)
    {
        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RecordDecisionAsync(
                Administrator(),
                Guid.NewGuid(),
                new AccessRequestDecisionRequest { DecisionNote = note, Outcome = outcome },
                "trace",
                TestContext.Current.CancellationToken));

        Assert.Equal(expectedMessage, error.Message);
    }

    [Fact]
    public async Task RecordDecisionAsync_rejects_a_request_without_creating_an_account()
    {
        await using var dbContext = CreateDbContext();
        var request = Request("ada@example.com", DateTimeOffset.UtcNow);
        dbContext.AccessRequests.Add(request);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var accountAdministration = new FakeAccountAdministrationService();
        var service = CreateService(dbContext, accountAdministration: accountAdministration);
        var administratorId = Guid.NewGuid();

        var result = await service.RecordDecisionAsync(
            Administrator(administratorId),
            request.Id,
            new AccessRequestDecisionRequest
            {
                Outcome = AccessRequestStatuses.Rejected,
                DecisionNote = "  Not eligible.  ",
                Role = "Ignored"
            },
            "trace",
            TestContext.Current.CancellationToken);

        Assert.Equal(AccessRequestStatuses.Rejected, result.Status);
        Assert.Equal("Not eligible.", result.DecisionNote);
        Assert.Null(result.AssignedRole);
        Assert.Null(result.AccountUserId);
        Assert.Equal(
            administratorId,
            (await dbContext.AccessRequests.SingleAsync(TestContext.Current.CancellationToken)).DecidedByUserId);
        Assert.Null(accountAdministration.ApprovalRequest);
    }

    [Fact]
    public async Task RecordDecisionAsync_approval_creates_user_and_associates_project()
    {
        await using var dbContext = CreateDbContext();
        var project = new Project { Name = "Water API" };
        var request = Request("ada@example.com", DateTimeOffset.UtcNow);
        dbContext.AddRange(project, request);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var accountUserId = Guid.NewGuid();
        var accountAdministration = new FakeAccountAdministrationService
        {
            ApprovedUser = new CreateUserResponse
            {
                Id = accountUserId,
                Email = request.Email,
                DisplayName = "Ada Lovelace",
                Status = "PendingActivation"
            }
        };
        var service = CreateService(dbContext, accountAdministration: accountAdministration);
        var decision = new AccessRequestDecisionRequest
        {
            Outcome = AccessRequestStatuses.Approved,
            Role = "API Developer",
            ProjectId = project.Id,
            DecisionNote = "  Approved.  "
        };

        var result = await service.RecordDecisionAsync(
            Administrator(),
            request.Id,
            decision,
            "approval-trace",
            TestContext.Current.CancellationToken);

        Assert.Equal(accountUserId, result.AccountUserId);
        Assert.Equal("API Developer", result.AssignedRole);
        Assert.Equal("Water API", result.ProjectName);
        Assert.Equal("Approved.", result.DecisionNote);
        Assert.Equal("Ada Lovelace", accountAdministration.ApprovalRequest!.DisplayName);
        Assert.Equal("API Developer", accountAdministration.ApprovalRequest.Role);
        Assert.Equal([project.Id], accountAdministration.ApprovalRequest.ProjectIds);
        Assert.Equal("AR-" + request.Id.ToString("N")[..8], accountAdministration.ApprovalRequest.ApprovalReference);
        Assert.Equal("approval-trace", accountAdministration.ApprovalCorrelationId);
    }

    [Fact]
    public async Task RecordDecisionAsync_requires_role_for_approval_and_rejects_duplicate_decisions()
    {
        await using var dbContext = CreateDbContext();
        var request = Request("ada@example.com", DateTimeOffset.UtcNow);
        dbContext.AccessRequests.Add(request);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = CreateService(dbContext);

        var missingRole = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RecordDecisionAsync(
                Administrator(),
                request.Id,
                new AccessRequestDecisionRequest
                {
                    Outcome = AccessRequestStatuses.Approved,
                    DecisionNote = "Reviewed"
                },
                null,
                TestContext.Current.CancellationToken));
        Assert.Equal("Select a portal role before approving this request.", missingRole.Message);

        await service.RecordDecisionAsync(
            Administrator(),
            request.Id,
            new AccessRequestDecisionRequest
            {
                Outcome = AccessRequestStatuses.Rejected,
                DecisionNote = "Reviewed"
            },
            null,
            TestContext.Current.CancellationToken);

        var alreadyDecided = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RecordDecisionAsync(
                Administrator(),
                request.Id,
                new AccessRequestDecisionRequest
                {
                    Outcome = AccessRequestStatuses.Rejected,
                    DecisionNote = "Again"
                },
                null,
                TestContext.Current.CancellationToken));
        Assert.Equal("This access request has already been decided.", alreadyDecided.Message);
    }

    [Fact]
    public async Task SendDecisionEmailAsync_requires_a_decision_then_sends_only_once()
    {
        await using var dbContext = CreateDbContext();
        var request = Request("ada@example.com", DateTimeOffset.UtcNow);
        dbContext.AccessRequests.Add(request);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var notifications = new FakeNotifications();
        var service = CreateService(dbContext, notifications);

        var pendingError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SendDecisionEmailAsync(request.Id, TestContext.Current.CancellationToken));
        Assert.Equal("Record a decision before sending a decision email.", pendingError.Message);

        request.Status = AccessRequestStatuses.Rejected;
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        await service.SendDecisionEmailAsync(request.Id, TestContext.Current.CancellationToken);
        await service.SendDecisionEmailAsync(request.Id, TestContext.Current.CancellationToken);

        Assert.Single(notifications.DecisionEmails);
        Assert.Equal(request.Id, Assert.Single(notifications.DecisionEmails).Id);
        Assert.NotNull(
            (await dbContext.AccessRequests.SingleAsync(TestContext.Current.CancellationToken)).DecisionEmailSentAtUtc);
    }

    [Fact]
    public async Task SendDecisionEmailAsync_throws_when_request_does_not_exist()
    {
        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.SendDecisionEmailAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }

    private static ApplicationDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings =>
                warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options);

    private static AccessRequestService CreateService(
        ApplicationDbContext dbContext,
        FakeNotifications? notifications = null,
        FakeAccountAdministrationService? accountAdministration = null) =>
        new(
            dbContext,
            notifications ?? new FakeNotifications(),
            accountAdministration ?? new FakeAccountAdministrationService());

    private static AccessRequest Request(string email, DateTimeOffset submittedAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            FirstName = "Ada",
            LastName = "Lovelace",
            Email = email,
            RequestType = "Onboard a new API",
            Reason = "Needs access",
            SubmittedAtUtc = submittedAt
        };

    private static ClaimsPrincipal Administrator(Guid? id = null) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, (id ?? Guid.NewGuid()).ToString())],
            "test"));

    private sealed class FakeNotifications : INotificationService
    {
        public List<AccessRequestRequest> SubmittedRequests { get; } = [];
        public List<AccessRequestResponse> DecisionEmails { get; } = [];

        public Task SendAccessRequestEmailAsync(
            AccessRequestRequest request,
            CancellationToken cancellationToken)
        {
            SubmittedRequests.Add(request);
            return Task.CompletedTask;
        }

        public Task SendAccessDecisionEmailAsync(
            AccessRequestResponse request,
            CancellationToken cancellationToken)
        {
            DecisionEmails.Add(request);
            return Task.CompletedTask;
        }

        public Task SendPasswordResetEmailAsync(
            string emailAddress,
            string resetUrl,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendActivationEmailAsync(
            string emailAddress,
            string activationUrl,
            CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeAccountAdministrationService : IAccountAdministrationService
    {
        public CreateUserResponse ApprovedUser { get; init; } = new();
        public CreateUserRequest? ApprovalRequest { get; private set; }
        public string? ApprovalCorrelationId { get; private set; }

        public Task<CreateUserResponse> EnsureApprovedUserAsync(
            ClaimsPrincipal administrator,
            CreateUserRequest request,
            string? correlationId,
            CancellationToken cancellationToken)
        {
            ApprovalRequest = request;
            ApprovalCorrelationId = correlationId;
            return Task.FromResult(ApprovedUser);
        }

        public Task<CreateUserResponse> CreateUserAsync(
            ClaimsPrincipal administrator,
            CreateUserRequest request,
            string? correlationId,
            CancellationToken cancellationToken) => Unsupported<CreateUserResponse>();

        public Task<ReissueActivationResponse> ReissueActivationAsync(
            ClaimsPrincipal administrator,
            Guid userId,
            ReissueActivationRequest request,
            string? correlationId,
            CancellationToken cancellationToken) => Unsupported<ReissueActivationResponse>();

        public Task<IReadOnlyCollection<UserSummaryResponse>> GetUsersAsync(
            CancellationToken cancellationToken) => Unsupported<IReadOnlyCollection<UserSummaryResponse>>();

        public Task<int> GetUserCountAsync(CancellationToken cancellationToken) => Unsupported<int>();

        public Task<IReadOnlyCollection<ProjectResponse>> GetProjectsAsync(
            CancellationToken cancellationToken) => Unsupported<IReadOnlyCollection<ProjectResponse>>();

        public Task<IReadOnlyCollection<ProjectResponse>> GetAllProjectsAsync(
            CancellationToken cancellationToken) => Unsupported<IReadOnlyCollection<ProjectResponse>>();

        public Task<ProjectResponse> CreateProjectAsync(
            ClaimsPrincipal administrator,
            CreateProjectRequest request,
            string? correlationId,
            CancellationToken cancellationToken) => Unsupported<ProjectResponse>();

        public Task<UserAccessResponse> GetUserAccessAsync(
            Guid userId,
            CancellationToken cancellationToken) => Unsupported<UserAccessResponse>();

        public Task UpdateUserAccessAsync(
            ClaimsPrincipal administrator,
            Guid userId,
            UpdateUserAccessRequest request,
            string? correlationId,
            CancellationToken cancellationToken) => Unsupported();

        public Task UnlockAsync(
            ClaimsPrincipal administrator,
            Guid userId,
            string? correlationId,
            CancellationToken cancellationToken) => Unsupported();

        public Task DisableAsync(
            ClaimsPrincipal administrator,
            Guid userId,
            string reason,
            string? correlationId,
            CancellationToken cancellationToken) => Unsupported();

        public Task EnableAsync(
            ClaimsPrincipal administrator,
            Guid userId,
            string reason,
            string? correlationId,
            CancellationToken cancellationToken) => Unsupported();

        private static Task<T> Unsupported<T>() =>
            Task.FromException<T>(new NotSupportedException());

        private static Task Unsupported() =>
            Task.FromException(new NotSupportedException());
    }
}
