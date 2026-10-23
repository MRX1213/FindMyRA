using HousingApp.Api.Extensions;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Users;
using HousingApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/admin/users")]
[Authorize(Policy = AuthorizationPolicies.Owner)]
public sealed class AdminUsersController(
    OwnerUserAdminService ownerUserAdminService,
    ICurrentUserService currentUserService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(AdminUserListResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminUserListResponse>> Search(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await ownerUserAdminService.SearchAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [ProducesResponseType(typeof(AdminUserSummaryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserSummaryDto>> Create(
        [FromBody] AdminUserCreateRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } actorId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication required.", HttpContext);
        }

        var result = await ownerUserAdminService.CreateAsync(actorId, request, cancellationToken);
        if (!result.Succeeded)
        {
            return MapError(result.ErrorCode!, result.ErrorMessage!);
        }

        return Created($"/api/v1/admin/users/{result.Value!.Id}", result.Value);
    }

    [HttpPut("{userId:guid}")]
    [ProducesResponseType(typeof(AdminUserSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserSummaryDto>> Update(
        Guid userId,
        [FromBody] AdminUserUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } actorId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication required.", HttpContext);
        }

        var result = await ownerUserAdminService.UpdateAsync(actorId, userId, request, cancellationToken);
        if (!result.Succeeded)
        {
            return MapError(result.ErrorCode!, result.ErrorMessage!);
        }

        return Ok(result.Value);
    }

    private ActionResult MapError(string code, string message) => code switch
    {
        "USER_NOT_FOUND" => ControllerExtensions.NotFoundError(code, message, HttpContext),
        "USER_EXISTS" => ControllerExtensions.ConflictError(code, message, HttpContext),
        "OWNER_REQUIRED" or "OWNER_LOCKOUT_FORBIDDEN" or "OWNER_PRIVILEGE_FORBIDDEN" =>
            ControllerExtensions.ForbiddenError(code, message, HttpContext),
        "PENDING_STALE" or "CONFIRMATION_REQUIRED" => ControllerExtensions.ConflictError(code, message, HttpContext),
        _ => ControllerExtensions.BadRequestError(code, message, HttpContext)
    };
}
