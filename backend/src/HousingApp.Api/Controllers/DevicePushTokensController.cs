using HousingApp.Api.Extensions;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/devices/push-tokens")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public class DevicePushTokensController(
    IDevicePushTokenService devicePushTokenService,
    ICurrentUserService currentUserService) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(8_192)]
    public async Task<IActionResult> Register(
        RegisterPushTokenRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        try
        {
            var result = await devicePushTokenService.RegisterAsync(userId, request, cancellationToken);
            // Never echo the push token back to the client.
            return Ok(result);
        }
        catch (ArgumentException exception)
        {
            return ControllerExtensions.BadRequestError(
                "INVALID_PUSH_TOKEN_REGISTRATION",
                exception.Message,
                HttpContext);
        }
    }

    [HttpDelete]
    public async Task<IActionResult> Unlink(
        [FromQuery] string deviceId,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        await devicePushTokenService.UnlinkAsync(userId, deviceId, cancellationToken);
        return NoContent();
    }
}
