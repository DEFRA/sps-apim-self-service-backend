using Microsoft.EntityFrameworkCore; using Microsoft.EntityFrameworkCore.Metadata.Builders; using Sps.Apim.SelfServe.Domain.Constants; using Sps.Apim.SelfServe.Domain.Entities; using Sps.Apim.SelfServe.Infrastructure.Identity;
namespace Sps.Apim.SelfServe.Infrastructure.Persistence.Configurations;
public sealed class ProjectConfiguration:IEntityTypeConfiguration<Project>{public void Configure(EntityTypeBuilder<Project>b){b.ToTable("Projects");b.HasKey(x=>x.Id);b.Property(x=>x.Name).HasMaxLength(200).IsRequired();b.HasIndex(x=>x.Name).IsUnique();}}
public sealed class UserProjectConfiguration:IEntityTypeConfiguration<UserProject>{public void Configure(EntityTypeBuilder<UserProject>b){b.ToTable("UserProjects");b.HasKey(x=>new{x.UserId,x.ProjectId});b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.Cascade);b.HasOne(x=>x.Project).WithMany().HasForeignKey(x=>x.ProjectId).OnDelete(DeleteBehavior.Cascade);}}
public sealed class AuditEventConfiguration:IEntityTypeConfiguration<AuditEvent>{public void Configure(EntityTypeBuilder<AuditEvent>b){b.ToTable("AuditEvents");b.HasKey(x=>x.Id);b.Property(x=>x.EventType).HasMaxLength(100).IsRequired();b.Property(x=>x.Outcome).HasMaxLength(500).IsRequired();b.Property(x=>x.CorrelationId).HasMaxLength(100);b.HasIndex(x=>x.OccurredAtUtc);}}
public sealed class AccessRequestConfiguration:IEntityTypeConfiguration<AccessRequest>{public void Configure(EntityTypeBuilder<AccessRequest>b){b.ToTable("AccessRequests");b.HasKey(x=>x.Id);b.Property(x=>x.FirstName).HasMaxLength(100).IsRequired();b.Property(x=>x.LastName).HasMaxLength(100).IsRequired();b.Property(x=>x.Email).HasMaxLength(254).IsRequired();b.Property(x=>x.RequestType).HasMaxLength(100).IsRequired();b.Property(x=>x.Reason).HasMaxLength(3000).IsRequired();b.Property(x=>x.Status).HasMaxLength(40).HasDefaultValue(AccessRequestStatuses.AwaitingReview).IsRequired();b.Property(x=>x.DecisionNote).HasMaxLength(1000);b.Property(x=>x.AssignedRole).HasMaxLength(100);b.Property(x=>x.RowVersion).IsRowVersion();b.HasIndex(x=>x.SubmittedAtUtc);b.HasIndex(x=>x.Status);}}

public sealed class OnboardingRequestConfiguration
    : IEntityTypeConfiguration<OnboardingRequest>
{
    public void Configure(EntityTypeBuilder<OnboardingRequest> builder)
    {
        builder.ToTable("OnboardingRequests");
        builder.HasKey(request => request.Id);
        builder.Property(request => request.ApiName).HasMaxLength(100).IsRequired();
        builder.Property(request => request.ApiDisplayName).HasMaxLength(200).IsRequired();
        builder.Property(request => request.ApiVersion).HasMaxLength(50).IsRequired();
        builder.Property(request => request.BaseBackendUrl).HasMaxLength(2048).IsRequired();
        builder.Property(request => request.BackendScopeIdKeyName).HasMaxLength(200).IsRequired();
        builder.Property(request => request.FrontendClientIdKeyName).HasMaxLength(200).IsRequired();
        builder.Property(request => request.TenantId).HasMaxLength(100).IsRequired();
        builder.Property(request => request.DevelopmentBackendUrl).HasMaxLength(2048).IsRequired();
        builder.Property(request => request.TestBackendUrl).HasMaxLength(2048).IsRequired();
        builder.Property(request => request.PreProductionBackendUrl).HasMaxLength(2048).IsRequired();
        builder.Property(request => request.Status).HasMaxLength(40).IsRequired();
        builder.Property(request => request.OpenApiFileName).HasMaxLength(255);
        builder.Property(request => request.OpenApiDocument).HasColumnType("nvarchar(max)");
        builder.Property(request => request.OpenApiFormatVersion).HasMaxLength(30);
        builder.Property(request => request.OpenApiTitle).HasMaxLength(200);
        builder.Property(request => request.OpenApiApiVersion).HasMaxLength(50);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(request => request.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(request => new { request.UserId, request.Status });
        builder.HasIndex(request => request.CreatedAtUtc);
    }
}
