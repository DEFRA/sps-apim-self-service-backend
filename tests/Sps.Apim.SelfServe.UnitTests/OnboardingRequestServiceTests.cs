using Microsoft.EntityFrameworkCore;
using Sps.Apim.SelfServe.Application.Onboarding;
using Sps.Apim.SelfServe.Domain.Entities;
using Sps.Apim.SelfServe.Infrastructure.Onboarding;
using Sps.Apim.SelfServe.Infrastructure.Persistence;
using Xunit;

namespace Sps.Apim.SelfServe.UnitTests;

public sealed class OnboardingRequestServiceTests
{
    [Fact]
    public async Task CreateDraftAsync_requires_active_project_access_and_trims_values()
    {
        await using var dbContext = CreateDbContext();
        var userId = Guid.NewGuid();
        var project = new Project { Name = "Water API" };
        dbContext.Projects.Add(project);
        dbContext.UserProjects.Add(new UserProject { UserId = userId, Project = project });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = new OnboardingRequestService(dbContext);

        var response = await service.CreateDraftAsync(
            userId,
            ValidRequest(apiName: " Water API "),
            TestContext.Current.CancellationToken);

        Assert.NotEqual(Guid.Empty, response.Id);
        Assert.Equal("Water API", response.ApiName);
        Assert.Equal("Water service", response.ApiDisplayName);
        Assert.Equal("v1", response.ApiVersion);
        Assert.Equal("https://api.example.test", response.BaseBackendUrl);
        Assert.Equal("Draft", response.Status);
        Assert.Single(await dbContext.OnboardingRequests.ToListAsync(
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CreateDraftAsync_rejects_missing_or_inactive_project_access()
    {
        await using var dbContext = CreateDbContext();
        var userId = Guid.NewGuid();
        var inactiveProject = new Project { Name = "Water API", IsActive = false };
        dbContext.Projects.Add(inactiveProject);
        dbContext.UserProjects.Add(new UserProject { UserId = userId, Project = inactiveProject });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = new OnboardingRequestService(dbContext);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.CreateDraftAsync(
                userId,
                ValidRequest(),
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("http://api.example.test")]
    [InlineData("not a url")]
    public async Task CreateDraftAsync_rejects_non_https_backend_urls(string baseUrl)
    {
        await using var dbContext = CreateDbContext();
        var userId = await AddProjectAccessAsync(dbContext);
        var service = new OnboardingRequestService(dbContext);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateDraftAsync(
                userId,
                ValidRequest(baseUrl: baseUrl),
                TestContext.Current.CancellationToken));

        Assert.Equal("BaseBackendUrl must be a valid HTTPS URL.", error.Message);
    }

    [Fact]
    public async Task GetRequestsAsync_and_admin_listing_are_newest_first_and_user_scoped()
    {
        await using var dbContext = CreateDbContext();
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var older = Onboarding("older", userId, DateTimeOffset.UtcNow.AddDays(-1));
        var newer = Onboarding("newer", userId, DateTimeOffset.UtcNow);
        var other = Onboarding("other", otherUserId, DateTimeOffset.UtcNow.AddDays(1));
        dbContext.OnboardingRequests.AddRange(older, newer, other);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = new OnboardingRequestService(dbContext);

        var mine = await service.GetRequestsAsync(userId, TestContext.Current.CancellationToken);
        var adminView = await service.GetAdminRequestsAsync(TestContext.Current.CancellationToken);

        Assert.Equal([newer.ApiDisplayName, older.ApiDisplayName], mine.Select(item => item.ApiDisplayName));
        Assert.Equal(
            [other.ApiDisplayName, newer.ApiDisplayName, older.ApiDisplayName],
            adminView.Select(item => item.ApiDisplayName));
        Assert.Equal(3, await service.GetActiveRequestCountAsync(TestContext.Current.CancellationToken));
        other.Status = "Completed";
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, await service.GetActiveRequestCountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(older.Id, (await service.GetRequestAsync(userId, older.Id, TestContext.Current.CancellationToken))!.Id);
        Assert.Null(await service.GetRequestAsync(otherUserId, older.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UpdateDraftAsync_updates_only_a_draft_owned_by_the_user()
    {
        await using var dbContext = CreateDbContext();
        var userId = await AddProjectAccessAsync(dbContext);
        var draft = Onboarding("old", userId, DateTimeOffset.UtcNow.AddDays(-1));
        dbContext.OnboardingRequests.Add(draft);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = new OnboardingRequestService(dbContext);

        var updated = await service.UpdateDraftAsync(
            userId,
            draft.Id,
            ValidRequest(displayName: " Updated API "),
            TestContext.Current.CancellationToken);

        Assert.Equal("Updated API", updated!.ApiDisplayName);
        Assert.True(updated.UpdatedAtUtc > draft.CreatedAtUtc);
        var otherUserId = await AddProjectAccessAsync(dbContext);
        Assert.Null(await service.UpdateDraftAsync(
            otherUserId,
            draft.Id,
            ValidRequest(),
            TestContext.Current.CancellationToken));

        draft.Status = "Submitted";
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Null(await service.UpdateDraftAsync(
            userId,
            draft.Id,
            ValidRequest(),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveOpenApiDocumentAsync_validates_and_stores_json_metadata()
    {
        await using var dbContext = CreateDbContext();
        var userId = Guid.NewGuid();
        var draft = Onboarding("water", userId, DateTimeOffset.UtcNow);
        dbContext.OnboardingRequests.Add(draft);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var content = """
            {
              "openapi": "3.1.0",
              "info": { "title": "Water API", "version": "2.0" },
              "paths": { "/water": {}, "/quality": {} }
            }
            """;

        var response = await new OnboardingRequestService(dbContext).SaveOpenApiDocumentAsync(
            userId,
            draft.Id,
            "C:\\uploads\\water.json",
            content,
            TestContext.Current.CancellationToken);

        Assert.Equal("water.json", response.FileName);
        Assert.Equal(System.Text.Encoding.UTF8.GetByteCount(content), response.FileSize);
        Assert.Equal("3.1.0", response.FormatVersion);
        Assert.Equal("Water API", response.Title);
        Assert.Equal("2.0", response.ApiVersion);
        Assert.Equal(2, response.PathCount);
        Assert.Equal(content, (await dbContext.OnboardingRequests.SingleAsync(
            TestContext.Current.CancellationToken)).OpenApiDocument);
    }

    [Fact]
    public async Task SaveOpenApiDocumentAsync_accepts_yaml_and_swagger_metadata()
    {
        await using var dbContext = CreateDbContext();
        var userId = Guid.NewGuid();
        var draft = Onboarding("water", userId, DateTimeOffset.UtcNow);
        dbContext.OnboardingRequests.Add(draft);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        const string content = """
            swagger: "2.0"
            info:
              title: Water API
              version: v1
            paths:
              /water:
                get:
                  responses: {}
            """;

        var response = await new OnboardingRequestService(dbContext).SaveOpenApiDocumentAsync(
            userId,
            draft.Id,
            "water.YML",
            content,
            TestContext.Current.CancellationToken);

        Assert.Equal("water.YML", response.FileName);
        Assert.Equal("2.0", response.FormatVersion);
        Assert.Equal("Water API", response.Title);
        Assert.Equal("v1", response.ApiVersion);
        Assert.Equal(1, response.PathCount);
    }

    [Theory]
    [InlineData("spec.txt", "{}", "Choose a JSON, YAML or YML file.")]
    [InlineData("spec.json", "{", "The JSON file is not valid JSON.")]
    [InlineData("spec.yaml", ":", "The document must include an OpenAPI or Swagger version, API title, API version and at least one path.")]
    [InlineData("spec.json", "{\"openapi\":\"3.0.0\"}", "The document must include an OpenAPI or Swagger version, API title, API version and at least one path.")]
    [InlineData("spec.yaml", "openapi: 3.0.0\ninfo: [broken", "The YAML file is not valid YAML.")]
    public async Task SaveOpenApiDocumentAsync_rejects_unsupported_or_invalid_documents(
        string fileName,
        string content,
        string expectedMessage)
    {
        await using var dbContext = CreateDbContext();
        var service = new OnboardingRequestService(dbContext);

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            service.SaveOpenApiDocumentAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                fileName,
                content,
                TestContext.Current.CancellationToken));

        Assert.Equal(expectedMessage, error.Message);
    }

    [Fact]
    public async Task SaveOpenApiDocumentAsync_rejects_documents_over_five_megabytes()
    {
        await using var dbContext = CreateDbContext();
        var service = new OnboardingRequestService(dbContext);

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            service.SaveOpenApiDocumentAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "spec.json",
                new string('a', 5 * 1024 * 1024 + 1),
                TestContext.Current.CancellationToken));

        Assert.Equal("The file must be 5 MB or smaller.", error.Message);
    }

    [Fact]
    public async Task SubmitRequestAsync_requires_validated_spec_and_is_idempotent_after_submission()
    {
        await using var dbContext = CreateDbContext();
        var userId = Guid.NewGuid();
        var draft = Onboarding("water", userId, DateTimeOffset.UtcNow);
        dbContext.OnboardingRequests.Add(draft);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = new OnboardingRequestService(dbContext);

        var missingSpec = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SubmitRequestAsync(userId, draft.Id, TestContext.Current.CancellationToken));
        Assert.Equal(
            "Upload and validate an OpenAPI specification before submitting.",
            missingSpec.Message);

        await service.SaveOpenApiDocumentAsync(
            userId,
            draft.Id,
            "water.json",
            """{"openapi":"3.1.0","info":{"title":"Water API","version":"v1"},"paths":{"/water":{}}}""",
            TestContext.Current.CancellationToken);
        var submitted = await service.SubmitRequestAsync(
            userId,
            draft.Id,
            TestContext.Current.CancellationToken);
        var repeated = await service.SubmitRequestAsync(
            userId,
            draft.Id,
            TestContext.Current.CancellationToken);

        Assert.Equal("Submitted", submitted!.Status);
        Assert.Equal("Submitted", repeated!.Status);
        Assert.Null(await service.SubmitRequestAsync(
            Guid.NewGuid(),
            draft.Id,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SubmitRequestAsync_rejects_statuses_other_than_draft_or_submitted()
    {
        await using var dbContext = CreateDbContext();
        var userId = Guid.NewGuid();
        var request = Onboarding("water", userId, DateTimeOffset.UtcNow);
        request.Status = "Completed";
        dbContext.OnboardingRequests.Add(request);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OnboardingRequestService(dbContext).SubmitRequestAsync(
                userId,
                request.Id,
                TestContext.Current.CancellationToken));

        Assert.Equal("This request cannot be submitted in its current status.", error.Message);
    }

    private static ApplicationDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static async Task<Guid> AddProjectAccessAsync(ApplicationDbContext dbContext)
    {
        var userId = Guid.NewGuid();
        var project = new Project { Name = "Water API" };
        dbContext.Projects.Add(project);
        dbContext.UserProjects.Add(new UserProject { UserId = userId, Project = project });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return userId;
    }

    private static CreateOnboardingRequest ValidRequest(
        string apiName = "Water API",
        string displayName = "Water service",
        string baseUrl = "https://api.example.test") =>
        new()
        {
            ApiName = apiName,
            ApiDisplayName = displayName,
            ApiVersion = "v1",
            BaseBackendUrl = baseUrl,
            BackendScopeIdKeyName = "scope",
            FrontendClientIdKeyName = "client",
            TenantId = "tenant",
            RateLimitCalls = 100,
            RateLimitPeriodSeconds = 60,
            DevelopmentBackendUrl = "https://dev.example.test",
            TestBackendUrl = "https://test.example.test",
            PreProductionBackendUrl = "https://preprod.example.test"
        };

    private static OnboardingRequest Onboarding(
        string displayName,
        Guid userId,
        DateTimeOffset updatedAt) =>
        new()
        {
            UserId = userId,
            ApiName = "Water API",
            ApiDisplayName = displayName,
            ApiVersion = "v1",
            BaseBackendUrl = "https://api.example.test",
            BackendScopeIdKeyName = "scope",
            FrontendClientIdKeyName = "client",
            TenantId = "tenant",
            RateLimitCalls = 100,
            RateLimitPeriodSeconds = 60,
            DevelopmentBackendUrl = "https://dev.example.test",
            TestBackendUrl = "https://test.example.test",
            PreProductionBackendUrl = "https://preprod.example.test",
            UpdatedAtUtc = updatedAt
        };
}
