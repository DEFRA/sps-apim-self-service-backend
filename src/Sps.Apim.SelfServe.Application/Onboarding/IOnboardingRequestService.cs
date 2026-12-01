namespace Sps.Apim.SelfServe.Application.Onboarding;

public interface IOnboardingRequestService
{
    Task<OnboardingRequestResponse> CreateDraftAsync(
        Guid userId,
        CreateOnboardingRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<OnboardingRequestResponse>> GetRequestsAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<AdminOnboardingRequestSummaryResponse>> GetAdminRequestsAsync(
        CancellationToken cancellationToken);

    Task<int> GetActiveRequestCountAsync(
        CancellationToken cancellationToken);

    Task<OnboardingRequestResponse?> GetRequestAsync(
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

    Task<OnboardingRequestResponse?> SubmitRequestAsync(
        Guid userId,
        Guid requestId,
        CancellationToken cancellationToken);
}
