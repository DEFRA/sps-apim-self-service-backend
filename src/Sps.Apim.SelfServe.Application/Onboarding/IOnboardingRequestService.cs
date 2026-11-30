namespace Sps.Apim.SelfServe.Application.Onboarding;

public interface IOnboardingRequestService
{
    Task<OnboardingRequestResponse> CreateDraftAsync(
        Guid userId,
        CreateOnboardingRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<OnboardingRequestResponse>> GetDraftsAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<OnboardingRequestResponse?> GetDraftAsync(
        Guid userId,
        Guid requestId,
        CancellationToken cancellationToken);

    Task<OnboardingRequestResponse?> UpdateDraftAsync(
        Guid userId,
        Guid requestId,
        CreateOnboardingRequest request,
        CancellationToken cancellationToken);

    Task<OpenApiValidationResponse> SaveOpenApiDocumentAsync(
        Guid userId,
        Guid requestId,
        string fileName,
        string content,
        CancellationToken cancellationToken);
}
