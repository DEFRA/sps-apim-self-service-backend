namespace Sps.Apim.SelfServe.Domain.Entities;

public sealed class OnboardingRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public string ApiName { get; set; } = string.Empty;

    public string ApiDisplayName { get; set; } = string.Empty;

    public string ApiVersion { get; set; } = string.Empty;

    public string BaseBackendUrl { get; set; } = string.Empty;

    public string BackendScopeIdKeyName { get; set; } = string.Empty;

    public string FrontendClientIdKeyName { get; set; } = string.Empty;

    public string TenantId { get; set; } = string.Empty;

    public int RateLimitCalls { get; set; }

    public int RateLimitPeriodSeconds { get; set; }

    public string DevelopmentBackendUrl { get; set; } = string.Empty;

    public string TestBackendUrl { get; set; } = string.Empty;

    public string PreProductionBackendUrl { get; set; } = string.Empty;

    public string Status { get; set; } = "Draft";

    public string? OpenApiFileName { get; set; }

    public string? OpenApiDocument { get; set; }

    public string? OpenApiFormatVersion { get; set; }

    public string? OpenApiTitle { get; set; }

    public string? OpenApiApiVersion { get; set; }

    public int? OpenApiPathCount { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? OpenApiValidatedAtUtc { get; set; }
}
