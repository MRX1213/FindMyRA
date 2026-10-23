using HousingApp.Api.Extensions;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/notifications")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public class NotificationsController(
    INotificationInboxService inboxService,
    ICurrentUserService currentUserService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var result = await inboxService.ListAsync(userId, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var result = await inboxService.GetUnreadCountAsync(userId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var updated = await inboxService.MarkReadAsync(userId, id, cancellationToken);
        if (!updated)
        {
            return ControllerExtensions.NotFoundError(
                "NOTIFICATION_NOT_FOUND",
                "Notification was not found.",
                HttpContext);
        }

        return Ok(new { id, isRead = true });
    }
}
