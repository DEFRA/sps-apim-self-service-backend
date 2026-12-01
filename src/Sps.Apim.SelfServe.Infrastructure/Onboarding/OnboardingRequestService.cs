using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sps.Apim.SelfServe.Application.Onboarding;
using Sps.Apim.SelfServe.Domain.Entities;
using Sps.Apim.SelfServe.Infrastructure.Persistence;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Sps.Apim.SelfServe.Infrastructure.Onboarding;

public sealed class OnboardingRequestService(
    ApplicationDbContext dbContext)
    : IOnboardingRequestService
{
    private const int MaximumDocumentSize = 5 * 1024 * 1024;
    private readonly ApplicationDbContext _dbContext = dbContext;

    public async Task<OnboardingRequestResponse> CreateDraftAsync(
        Guid userId,
        CreateOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureProjectAccessAsync(userId, request.ApiName, cancellationToken);
        ValidateHttpsUrl(request.BaseBackendUrl, nameof(request.BaseBackendUrl));
        ValidateHttpsUrl(request.DevelopmentBackendUrl, nameof(request.DevelopmentBackendUrl));
        ValidateHttpsUrl(request.TestBackendUrl, nameof(request.TestBackendUrl));
        ValidateHttpsUrl(request.PreProductionBackendUrl, nameof(request.PreProductionBackendUrl));

        var entity = new OnboardingRequest
        {
            UserId = userId,
            ApiName = request.ApiName.Trim(),
            ApiDisplayName = request.ApiDisplayName.Trim(),
            ApiVersion = request.ApiVersion.Trim(),
            BaseBackendUrl = request.BaseBackendUrl.Trim(),
            BackendScopeIdKeyName = request.BackendScopeIdKeyName.Trim(),
            FrontendClientIdKeyName = request.FrontendClientIdKeyName.Trim(),
            TenantId = request.TenantId.Trim(),
            RateLimitCalls = request.RateLimitCalls,
            RateLimitPeriodSeconds = request.RateLimitPeriodSeconds,
            DevelopmentBackendUrl = request.DevelopmentBackendUrl.Trim(),
            TestBackendUrl = request.TestBackendUrl.Trim(),
            PreProductionBackendUrl = request.PreProductionBackendUrl.Trim()
        };

        _dbContext.OnboardingRequests.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(entity);
    }

    public async Task<IReadOnlyCollection<OnboardingRequestResponse>> GetRequestsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var drafts = await _dbContext.OnboardingRequests
            .AsNoTracking()
            .Where(request => request.UserId == userId)
            .OrderByDescending(request => request.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

        return drafts.Select(ToResponse).ToArray();
    }

    public async Task<IReadOnlyCollection<AdminOnboardingRequestSummaryResponse>> GetAdminRequestsAsync(
        CancellationToken cancellationToken)
    {
        var requests = await _dbContext.OnboardingRequests
            .AsNoTracking()
            .OrderByDescending(request => request.UpdatedAtUtc)
            .Select(request => new AdminOnboardingRequestSummaryResponse
            {
                Id = request.Id,
                ApiDisplayName = request.ApiDisplayName,
                ApiVersion = request.ApiVersion,
                Status = request.Status,
                CreatedAtUtc = request.CreatedAtUtc,
                UpdatedAtUtc = request.UpdatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return requests;
    }

    public Task<int> GetActiveRequestCountAsync(
        CancellationToken cancellationToken) =>
        _dbContext.OnboardingRequests
            .CountAsync(request => request.Status != "Completed", cancellationToken);

    public async Task<OnboardingRequestResponse?> GetRequestAsync(
        Guid userId,
        Guid requestId,
        CancellationToken cancellationToken)
    {
        var request = await _dbContext.OnboardingRequests
            .AsNoTracking()
            .SingleOrDefaultAsync(
                request => request.Id == requestId &&
                    request.UserId == userId,
                cancellationToken);

        return request is null ? null : ToResponse(request);
    }

    public async Task<OnboardingRequestResponse?> UpdateDraftAsync(
        Guid userId,
        Guid requestId,
        CreateOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureProjectAccessAsync(userId, request.ApiName, cancellationToken);
        ValidateHttpsUrl(request.BaseBackendUrl, nameof(request.BaseBackendUrl));
        ValidateHttpsUrl(request.DevelopmentBackendUrl, nameof(request.DevelopmentBackendUrl));
        ValidateHttpsUrl(request.TestBackendUrl, nameof(request.TestBackendUrl));
        ValidateHttpsUrl(request.PreProductionBackendUrl, nameof(request.PreProductionBackendUrl));

        var draft = await _dbContext.OnboardingRequests
            .SingleOrDefaultAsync(
                item => item.Id == requestId &&
                    item.UserId == userId &&
                    item.Status == "Draft",
                cancellationToken);

        if (draft is null)
        {
            return null;
        }

        draft.ApiName = request.ApiName.Trim();
        draft.ApiDisplayName = request.ApiDisplayName.Trim();
        draft.ApiVersion = request.ApiVersion.Trim();
        draft.BaseBackendUrl = request.BaseBackendUrl.Trim();
        draft.BackendScopeIdKeyName = request.BackendScopeIdKeyName.Trim();
        draft.FrontendClientIdKeyName = request.FrontendClientIdKeyName.Trim();
        draft.TenantId = request.TenantId.Trim();
        draft.RateLimitCalls = request.RateLimitCalls;
        draft.RateLimitPeriodSeconds = request.RateLimitPeriodSeconds;
        draft.DevelopmentBackendUrl = request.DevelopmentBackendUrl.Trim();
        draft.TestBackendUrl = request.TestBackendUrl.Trim();
        draft.PreProductionBackendUrl = request.PreProductionBackendUrl.Trim();
        draft.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(draft);
    }

    public async Task<OpenApiValidationResponse> SaveOpenApiDocumentAsync(
        Guid userId,
        Guid requestId,
        string fileName,
        string content,
        CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension is not (".json" or ".yaml" or ".yml"))
        {
            throw new InvalidDataException("Choose a JSON, YAML or YML file.");
        }

        if (Encoding.UTF8.GetByteCount(content) > MaximumDocumentSize)
        {
            throw new InvalidDataException("The file must be 5 MB or smaller.");
        }

        var metadata = ValidateDocument(content, extension);
        var request = await _dbContext.OnboardingRequests
            .SingleOrDefaultAsync(
                item => item.Id == requestId &&
                    item.UserId == userId &&
                    item.Status == "Draft",
                cancellationToken);

        if (request is null)
        {
            throw new KeyNotFoundException("The onboarding draft was not found.");
        }

        request.OpenApiFileName = Path.GetFileName(fileName.Replace('\\', '/'));
        request.OpenApiDocument = content;
        request.OpenApiFormatVersion = metadata.FormatVersion;
        request.OpenApiTitle = metadata.Title;
        request.OpenApiApiVersion = metadata.ApiVersion;
        request.OpenApiPathCount = metadata.PathCount;
        request.OpenApiValidatedAtUtc = DateTimeOffset.UtcNow;
        request.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new OpenApiValidationResponse
        {
            FileName = request.OpenApiFileName,
            FileSize = Encoding.UTF8.GetByteCount(content),
            FormatVersion = metadata.FormatVersion,
            Title = metadata.Title,
            ApiVersion = metadata.ApiVersion,
            PathCount = metadata.PathCount
        };
    }

    public async Task<OnboardingRequestResponse?> SubmitRequestAsync(
        Guid userId,
        Guid requestId,
        CancellationToken cancellationToken)
    {
        var request = await _dbContext.OnboardingRequests
            .SingleOrDefaultAsync(
                item => item.Id == requestId && item.UserId == userId,
                cancellationToken);

        if (request is null)
        {
            return null;
        }

        if (request.Status == "Submitted")
        {
            return ToResponse(request);
        }

        if (request.Status != "Draft")
        {
            throw new InvalidOperationException(
                "This request cannot be submitted in its current status.");
        }

        if (string.IsNullOrWhiteSpace(request.OpenApiDocument) ||
            string.IsNullOrWhiteSpace(request.OpenApiFileName) ||
            string.IsNullOrWhiteSpace(request.OpenApiFormatVersion) ||
            string.IsNullOrWhiteSpace(request.OpenApiTitle) ||
            string.IsNullOrWhiteSpace(request.OpenApiApiVersion) ||
            request.OpenApiPathCount is null ||
            request.OpenApiValidatedAtUtc is null)
        {
            throw new InvalidOperationException(
                "Upload and validate an OpenAPI specification before submitting.");
        }

        request.Status = "Submitted";
        request.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(request);
    }

    private static DocumentMetadata ValidateDocument(string content, string extension)
    {
        try
        {
            if (extension == ".json")
            {
                using var document = JsonDocument.Parse(content);
                var root = document.RootElement;
                var formatVersion = GetJsonString(root, "openapi") ??
                    GetJsonString(root, "swagger");
                var info = GetJsonObject(root, "info");
                var title = info is null ? null : GetJsonString(info.Value, "title");
                var apiVersion = info is null ? null : GetJsonString(info.Value, "version");
                var pathCount = GetJsonObject(root, "paths")?.EnumerateObject().Count() ?? 0;
                return CreateMetadata(formatVersion, title, apiVersion, pathCount);
            }

            var yaml = new YamlStream();
            yaml.Load(new StringReader(content));
            if (yaml.Documents.Count == 0 ||
                yaml.Documents[0].RootNode is not YamlMappingNode rootNode)
            {
                throw new InvalidDataException("The file must contain an OpenAPI document.");
            }

            var format = GetYamlValue(rootNode, "openapi") ??
                GetYamlValue(rootNode, "swagger");
            var infoNode = GetYamlNode(rootNode, "info") as YamlMappingNode;
            var titleValue = infoNode is null ? null : GetYamlValue(infoNode, "title");
            var apiVersionValue = infoNode is null ? null : GetYamlValue(infoNode, "version");
            var pathsNode = GetYamlNode(rootNode, "paths") as YamlMappingNode;
            return CreateMetadata(
                format,
                titleValue,
                apiVersionValue,
                pathsNode?.Children.Count ?? 0);
        }
        catch (JsonException)
        {
            throw new InvalidDataException("The JSON file is not valid JSON.");
        }
        catch (YamlException)
        {
            throw new InvalidDataException("The YAML file is not valid YAML.");
        }
    }

    private static DocumentMetadata CreateMetadata(
        string? formatVersion,
        string? title,
        string? apiVersion,
        int pathCount)
    {
        if (string.IsNullOrWhiteSpace(formatVersion) ||
            string.IsNullOrWhiteSpace(title) ||
            string.IsNullOrWhiteSpace(apiVersion) ||
            pathCount < 1)
        {
            throw new InvalidDataException(
                "The document must include an OpenAPI or Swagger version, API title, API version and at least one path.");
        }

        return new DocumentMetadata(formatVersion, title, apiVersion, pathCount);
    }

    private static string? GetJsonString(JsonElement element, string propertyName) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(propertyName, out var value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static JsonElement? GetJsonObject(JsonElement element, string propertyName) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(propertyName, out var value) &&
        value.ValueKind == JsonValueKind.Object
            ? value
            : null;

    private static YamlNode? GetYamlNode(YamlMappingNode mapping, string key) =>
        mapping.Children.TryGetValue(new YamlScalarNode(key), out var value)
            ? value
            : null;

    private static string? GetYamlValue(YamlMappingNode mapping, string key) =>
        (GetYamlNode(mapping, key) as YamlScalarNode)?.Value;

    private static void ValidateHttpsUrl(string value, string fieldName)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                $"{fieldName} must be a valid HTTPS URL.");
        }
    }

    private async Task EnsureProjectAccessAsync(
        Guid userId,
        string apiName,
        CancellationToken cancellationToken)
    {
        var hasProjectAccess = await _dbContext.UserProjects
            .AnyAsync(
                userProject => userProject.UserId == userId &&
                    userProject.Project.IsActive &&
                    userProject.Project.Name == apiName.Trim(),
                cancellationToken);

        if (!hasProjectAccess)
        {
            throw new UnauthorizedAccessException(
                "Select a project you have access to.");
        }
    }

    private static OnboardingRequestResponse ToResponse(OnboardingRequest request) =>
        new()
        {
            Id = request.Id,
            ApiName = request.ApiName,
            ApiDisplayName = request.ApiDisplayName,
            ApiVersion = request.ApiVersion,
            BaseBackendUrl = request.BaseBackendUrl,
            BackendScopeIdKeyName = request.BackendScopeIdKeyName,
            FrontendClientIdKeyName = request.FrontendClientIdKeyName,
            TenantId = request.TenantId,
            RateLimitCalls = request.RateLimitCalls,
            RateLimitPeriodSeconds = request.RateLimitPeriodSeconds,
            DevelopmentBackendUrl = request.DevelopmentBackendUrl,
            TestBackendUrl = request.TestBackendUrl,
            PreProductionBackendUrl = request.PreProductionBackendUrl,
            Status = request.Status,
            OpenApiFileName = request.OpenApiFileName,
            OpenApiFileSize = request.OpenApiDocument is null
                ? null
                : Encoding.UTF8.GetByteCount(request.OpenApiDocument),
            OpenApiFormatVersion = request.OpenApiFormatVersion,
            OpenApiTitle = request.OpenApiTitle,
            OpenApiApiVersion = request.OpenApiApiVersion,
            OpenApiPathCount = request.OpenApiPathCount,
            CreatedAtUtc = request.CreatedAtUtc,
            UpdatedAtUtc = request.UpdatedAtUtc
        };

    private sealed record DocumentMetadata(
        string FormatVersion,
        string Title,
        string ApiVersion,
        int PathCount);
}
