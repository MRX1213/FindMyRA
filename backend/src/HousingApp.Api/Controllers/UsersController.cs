using HousingApp.Api.Extensions;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Users;
using HousingApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public class UsersController : ControllerBase
{
    private readonly UserProfileService _userProfileService;
    private readonly ICurrentUserService _currentUserService;

    public UsersController(UserProfileService userProfileService, ICurrentUserService currentUserService)
    {
        _userProfileService = userProfileService;
        _currentUserService = currentUserService;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CurrentUserResponse>> GetCurrentUser(CancellationToken cancellationToken)
    {
        if (_currentUserService.UserId is null)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var profile = await _userProfileService.GetCurrentUserAsync(_currentUserService.UserId.Value, cancellationToken);
        if (profile is null)
        {
            return ControllerExtensions.NotFoundError("USER_NOT_FOUND", "Current user was not found.", HttpContext);
        }

        return Ok(profile);
    }

    [HttpPut("me/onboarding")]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CurrentUserResponse>> UpdateOnboarding(
        [FromBody] UpdateOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUserService.UserId is null)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var result = await _userProfileService.UpdateOnboardingAsync(
            _currentUserService.UserId.Value,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return result.ErrorCode switch
            {
                "USER_NOT_FOUND" => ControllerExtensions.NotFoundError(
                    result.ErrorCode,
                    result.ErrorMessage!,
                    HttpContext),
                "ONBOARDING_NOT_APPLICABLE" => ControllerExtensions.ForbiddenError(
                    result.ErrorCode,
                    result.ErrorMessage!,
                    HttpContext),
                _ => ControllerExtensions.BadRequestError(
                    result.ErrorCode!,
                    result.ErrorMessage!,
                    HttpContext)
            };
        }

        return Ok(result.Profile!);
    }
}
