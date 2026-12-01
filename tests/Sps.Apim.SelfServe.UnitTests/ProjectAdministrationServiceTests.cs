using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sps.Apim.SelfServe.Application.AccountManagement;
using Sps.Apim.SelfServe.Domain.Entities;
using Sps.Apim.SelfServe.Infrastructure.AccountManagement;
using Sps.Apim.SelfServe.Infrastructure.Auditing;
using Sps.Apim.SelfServe.Infrastructure.Identity;
using Sps.Apim.SelfServe.Infrastructure.Persistence;
using Xunit;

namespace Sps.Apim.SelfServe.UnitTests;

public sealed class ProjectAdministrationServiceTests
{
    [Fact]
    public async Task GetProjects_returns_only_active_projects_in_name_order()
    {
        await using var context = CreateContext();
        context.Projects.AddRange(
            new Project { Name = "Zulu", IsActive = true },
            new Project { Name = "Legacy", IsActive = false },
            new Project { Name = "Alpha", IsActive = true });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = CreateService(context);

        var projects = await service.GetProjectsAsync(
            TestContext.Current.CancellationToken);

        Assert.Collection(
            projects,
            project =>
            {
                Assert.Equal("Alpha", project.Name);
                Assert.True(project.IsActive);
            },
            project =>
            {
                Assert.Equal("Zulu", project.Name);
                Assert.True(project.IsActive);
            });
    }

    [Fact]
    public async Task GetAllProjects_returns_active_and_inactive_projects_in_name_order()
    {
        await using var context = CreateContext();
        context.Projects.AddRange(
            new Project { Name = "Zulu", IsActive = true },
            new Project { Name = "Legacy", IsActive = false },
            new Project { Name = "Alpha", IsActive = true });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = CreateService(context);

        var projects = await service.GetAllProjectsAsync(
            TestContext.Current.CancellationToken);

        Assert.Collection(
            projects,
            project => Assert.Equal("Alpha", project.Name),
            project =>
            {
                Assert.Equal("Legacy", project.Name);
                Assert.False(project.IsActive);
            },
            project => Assert.Equal("Zulu", project.Name));
    }

    [Fact]
    public async Task CreateProject_trims_name_creates_active_project_and_writes_audit()
    {
        await using var context = CreateContext();
        var service = CreateService(context);
        var administratorId = Guid.NewGuid();

        var result = await service.CreateProjectAsync(
            Administrator(administratorId),
            new CreateProjectRequest { Name = "  Water API  " },
            "trace-123",
            TestContext.Current.CancellationToken);

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal("Water API", result.Name);
        Assert.True(result.IsActive);

        var storedProject = await context.Projects.SingleAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(result.Id, storedProject.Id);
        Assert.Equal("Water API", storedProject.Name);
        Assert.True(storedProject.IsActive);

        var audit = await context.AuditEvents.SingleAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal("PROJECT_CREATED", audit.EventType);
        Assert.Equal(administratorId, audit.ActorUserId);
        Assert.Equal("Water API", audit.Outcome);
        Assert.Equal("trace-123", audit.CorrelationId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateProject_rejects_empty_or_whitespace_name(string name)
    {
        await using var context = CreateContext();
        var service = CreateService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateProjectAsync(
                Administrator(Guid.NewGuid()),
                new CreateProjectRequest { Name = name },
                null,
                TestContext.Current.CancellationToken));

        Assert.Equal("Enter a project name.", exception.Message);
        Assert.Empty(await context.Projects.ToListAsync(
            TestContext.Current.CancellationToken));
        Assert.Empty(await context.AuditEvents.ToListAsync(
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CreateProject_rejects_name_over_200_characters()
    {
        await using var context = CreateContext();
        var service = CreateService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateProjectAsync(
                Administrator(Guid.NewGuid()),
                new CreateProjectRequest { Name = new string('P', 201) },
                null,
                TestContext.Current.CancellationToken));

        Assert.Equal(
            "Project names must be 200 characters or fewer.",
            exception.Message);
        Assert.Empty(await context.Projects.ToListAsync(
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CreateProject_rejects_duplicate_name_without_writing_audit()
    {
        await using var context = CreateContext();
        context.Projects.Add(new Project { Name = "Water API" });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = CreateService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateProjectAsync(
                Administrator(Guid.NewGuid()),
                new CreateProjectRequest { Name = " Water API " },
                null,
                CancellationToken.None));

        Assert.Equal(
            "A project with this name already exists.",
            exception.Message);
        Assert.Single(await context.Projects.ToListAsync(
            TestContext.Current.CancellationToken));
        Assert.Empty(await context.AuditEvents.ToListAsync(
            TestContext.Current.CancellationToken));
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private static AccountAdministrationService CreateService(
        ApplicationDbContext context)
    {
        var store = new UserStore<
            ApplicationUser,
            ApplicationRole,
            ApplicationDbContext,
            Guid>(context);
        var userManager = new UserManager<ApplicationUser>(
            store,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            [],
            [],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(),
            NullLogger<UserManager<ApplicationUser>>.Instance);

        return new AccountAdministrationService(
            userManager,
            context,
            new AuditWriter(context),
            Options.Create(new AccountLifecycleOptions()),
            notifications: null!);
    }

    private static ClaimsPrincipal Administrator(Guid userId) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
            "test"));
}
