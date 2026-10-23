using HousingApp.Api.Extensions;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Housing;
using HousingApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/housing-confirmations")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public sealed class HousingConfirmationsController(
    HousingConfirmationService confirmationService,
    ICurrentUserService currentUserService) : ControllerBase
{
    [HttpGet("pending")]
    [ProducesResponseType(typeof(PendingHousingConfirmationListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PendingHousingConfirmationListResponse>> ListPending(
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } actorId || currentUserService.Role is not { } role)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication required.", HttpContext);
        }

        var result = await confirmationService.ListPendingAsync(actorId, role, cancellationToken);
        if (!result.Succeeded)
        {
            return ControllerExtensions.ForbiddenError(result.ErrorCode!, result.ErrorMessage!, HttpContext);
        }

        return Ok(result.Value);
    }

    [HttpPost("{userId:guid}/confirm")]
    [ProducesResponseType(typeof(HousingConfirmationActionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HousingConfirmationActionResponse>> Confirm(
        Guid userId,
        [FromBody] ConfirmHousingRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } actorId || currentUserService.Role is not { } role)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication required.", HttpContext);
        }

        var result = await confirmationService.ConfirmAsync(actorId, role, userId, request, cancellationToken);
        return MapActionResult(result);
    }

    [HttpPost("{userId:guid}/reject")]
    [ProducesResponseType(typeof(HousingConfirmationActionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HousingConfirmationActionResponse>> Reject(
        Guid userId,
        [FromBody] RejectHousingRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } actorId || currentUserService.Role is not { } role)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication required.", HttpContext);
        }

        var result = await confirmationService.RejectAsync(actorId, role, userId, request, cancellationToken);
        return MapActionResult(result);
    }

    private ActionResult MapActionResult(HousingConfirmationResult<HousingConfirmationActionResponse> result)
    {
        if (result.Succeeded)
        {
            return Ok(result.Value);
        }

        return result.ErrorCode switch
        {
            "TARGET_NOT_FOUND" => ControllerExtensions.NotFoundError(result.ErrorCode, result.ErrorMessage!, HttpContext),
            "CONFIRMATION_FORBIDDEN" or "CONFIRMATION_OUT_OF_SCOPE" or "ACTOR_INACTIVE" =>
                ControllerExtensions.ForbiddenError(result.ErrorCode, result.ErrorMessage!, HttpContext),
            "PENDING_STALE" or "SECTION_MAPPING_AMBIGUOUS" =>
                ControllerExtensions.ConflictError(result.ErrorCode, result.ErrorMessage!, HttpContext),
            _ => ControllerExtensions.BadRequestError(result.ErrorCode!, result.ErrorMessage!, HttpContext)
        };
    }
}
