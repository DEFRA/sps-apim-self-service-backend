using System.ComponentModel.DataAnnotations;

namespace Sps.Apim.SelfServe.Application.Onboarding;

public sealed class CreateOnboardingRequest
{
    [Required, MaxLength(100), RegularExpression(@".*\S.*")]
    public string ApiName { get; init; } = string.Empty;

    [Required, MaxLength(200), RegularExpression(@".*\S.*")]
    public string ApiDisplayName { get; init; } = string.Empty;

    [Required, MaxLength(50), RegularExpression(@"^[A-Za-z0-9][A-Za-z0-9._-]*$")]
    public string ApiVersion { get; init; } = string.Empty;

    [Required, MaxLength(2048), RegularExpression(@"^https://\S+$")]
    public string BaseBackendUrl { get; init; } = string.Empty;

    [Required, MaxLength(200), RegularExpression(@".*\S.*")]
    public string BackendScopeIdKeyName { get; init; } = string.Empty;

    [Required, MaxLength(200), RegularExpression(@".*\S.*")]
    public string FrontendClientIdKeyName { get; init; } = string.Empty;

    [Required, MaxLength(100), RegularExpression(@".*\S.*")]
    public string TenantId { get; init; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int RateLimitCalls { get; init; }

    [Range(1, int.MaxValue)]
    public int RateLimitPeriodSeconds { get; init; }

    [Required, MaxLength(2048), RegularExpression(@"^https://\S+$")]
    public string DevelopmentBackendUrl { get; init; } = string.Empty;

    [Required, MaxLength(2048), RegularExpression(@"^https://\S+$")]
    public string TestBackendUrl { get; init; } = string.Empty;

    [Required, MaxLength(2048), RegularExpression(@"^https://\S+$")]
    public string PreProductionBackendUrl { get; init; } = string.Empty;
}

public sealed class OnboardingRequestResponse
{
    public Guid Id { get; init; }
    public string ApiName { get; init; } = string.Empty;
    public string ApiDisplayName { get; init; } = string.Empty;
    public string ApiVersion { get; init; } = string.Empty;
    public string BaseBackendUrl { get; init; } = string.Empty;
    public string BackendScopeIdKeyName { get; init; } = string.Empty;
    public string FrontendClientIdKeyName { get; init; } = string.Empty;
    public string TenantId { get; init; } = string.Empty;
    public int RateLimitCalls { get; init; }
    public int RateLimitPeriodSeconds { get; init; }
    public string DevelopmentBackendUrl { get; init; } = string.Empty;
    public string TestBackendUrl { get; init; } = string.Empty;
    public string PreProductionBackendUrl { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? OpenApiFileName { get; init; }
    public long? OpenApiFileSize { get; init; }
    public string? OpenApiFormatVersion { get; init; }
    public string? OpenApiTitle { get; init; }
    public string? OpenApiApiVersion { get; init; }
    public int? OpenApiPathCount { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset UpdatedAtUtc { get; init; }
}

public sealed class AdminOnboardingRequestSummaryResponse
{
    public Guid Id { get; init; }
    public string ApiDisplayName { get; init; } = string.Empty;
    public string ApiVersion { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset UpdatedAtUtc { get; init; }
}

public sealed class OpenApiValidationResponse
{
    public string FileName { get; init; } = string.Empty;
    public long FileSize { get; init; }
    public string FormatVersion { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string ApiVersion { get; init; } = string.Empty;
    public int PathCount { get; init; }
}
