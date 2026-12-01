using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sps.Apim.SelfServe.Application.AccountManagement;
using Sps.Apim.SelfServe.Domain.Constants;

namespace Sps.Apim.SelfServe.Api.Controllers;

[ApiController]
[Route("api/admin/projects")]
[Authorize(Roles = RoleNames.Administrator + "," + RoleNames.IccAdministrator)]
public sealed class AdminProjectsController(
    IAccountAdministrationService accounts)
    : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyCollection<ProjectResponse>> GetAll(
        CancellationToken cancellationToken)
    {
        return await accounts.GetAllProjectsAsync(cancellationToken);
    }
}
