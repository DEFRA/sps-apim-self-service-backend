using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sps.Apim.SelfServe.Application.Onboarding;
using Sps.Apim.SelfServe.Domain.Constants;

namespace Sps.Apim.SelfServe.Api.Controllers;

[ApiController]
[Route("api/admin/onboarding-requests")]
[Authorize(Roles = RoleNames.Administrator + "," + RoleNames.IccAdministrator)]
public sealed class AdminOnboardingRequestsController(
    IOnboardingRequestService onboardingRequests)
    : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyCollection<AdminOnboardingRequestSummaryResponse>> GetRequests(
        CancellationToken cancellationToken) =>
        await onboardingRequests.GetAdminRequestsAsync(cancellationToken);
}
