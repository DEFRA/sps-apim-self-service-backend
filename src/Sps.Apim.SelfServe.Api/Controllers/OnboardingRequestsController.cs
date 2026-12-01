using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sps.Apim.SelfServe.Application.Onboarding;

namespace Sps.Apim.SelfServe.Api.Controllers;

[ApiController]
[Route("api/onboarding-requests")]
[Authorize]
public sealed class OnboardingRequestsController(
    IOnboardingRequestService onboardingRequests)
    : ControllerBase
{
    private const long MaximumUploadBytes = 5 * 1024 * 1024;
    private const long MaximumRequestBytes = MaximumUploadBytes + 64 * 1024;

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateDraft(
        CreateOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var response = await onboardingRequests.CreateDraftAsync(
                userId,
                request,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetRequest),
                new { requestId = response.Id },
                response);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "The API configuration is invalid.",
                Detail = exception.Message
            });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetRequests(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        return Ok(await onboardingRequests.GetRequestsAsync(userId, cancellationToken));
    }

    [HttpGet("{requestId:guid}")]
    public async Task<IActionResult> GetRequest(
        Guid requestId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var response = await onboardingRequests.GetRequestAsync(
            userId,
            requestId,
            cancellationToken);

        return response is null ? NotFound() : Ok(response);
    }

    [HttpPut("{requestId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateDraft(
        Guid requestId,
        CreateOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var response = await onboardingRequests.UpdateDraftAsync(
                userId,
                requestId,
                request,
                cancellationToken);

            return response is null ? NotFound() : Ok(response);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "The API configuration is invalid.",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("{requestId:guid}/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitRequest(
        Guid requestId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var response = await onboardingRequests.SubmitRequestAsync(
                userId,
                requestId,
                cancellationToken);

            return response is null ? NotFound() : Ok(response);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "The onboarding request cannot be submitted.",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("{requestId:guid}/openapi")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaximumRequestBytes)]
    public async Task<IActionResult> UploadOpenApi(
        Guid requestId,
        [FromForm] IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Choose an OpenAPI specification."
            });
        }

        if (file.Length > MaximumUploadBytes)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "The file must be 5 MB or smaller."
            });
        }

        try
        {
            await using var stream = file.OpenReadStream();
            using var reader = new StreamReader(
                stream,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true);
            var content = await reader.ReadToEndAsync(cancellationToken);

            var response = await onboardingRequests.SaveOpenApiDocumentAsync(
                userId,
                requestId,
                file.FileName,
                content,
                cancellationToken);

            return Ok(response);
        }
        catch (InvalidDataException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "The OpenAPI specification could not be validated.",
                Detail = exception.Message
            });
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out userId);
}
