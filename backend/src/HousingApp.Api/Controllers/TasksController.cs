using HousingApp.Api.Extensions;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/tasks")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public sealed class TasksController(
    HousingDbContext dbContext,
    ICurrentUserService currentUserService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.RA)]
    public async Task<IActionResult> ListAssigned(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var tasks = await dbContext.Tasks
            .AsNoTracking()
            .Where(task => task.AssignedToUserId == userId)
            .OrderBy(task => task.Status == WorkTaskStatus.Completed)
            .ThenBy(task => task.DueAt)
            .ThenByDescending(task => task.CreatedAt)
            .Select(SummaryProjection)
            .ToListAsync(cancellationToken);

        return Ok(tasks);
    }

    [HttpPut("{id:guid}/completion")]
    [Authorize(Policy = AuthorizationPolicies.RA)]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var task = await dbContext.Tasks.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (task is null)
        {
            return ControllerExtensions.NotFoundError("TASK_NOT_FOUND", "Task was not found.", HttpContext);
        }

        if (task.AssignedToUserId != userId)
        {
            return ControllerExtensions.ForbiddenError(
                "TASK_NOT_AUTHORIZED",
                "You do not have permission to complete this task.",
                HttpContext);
        }

        if (task.Status == WorkTaskStatus.Cancelled)
        {
            return ControllerExtensions.BadRequestError(
                "TASK_NOT_COMPLETABLE",
                "Cancelled tasks cannot be completed.",
                HttpContext);
        }

        if (task.Status != WorkTaskStatus.Completed)
        {
            task.Status = WorkTaskStatus.Completed;
            task.CompletedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return Ok(ToSummary(task));
    }

    private static object ToSummary(TaskItem task) => new
    {
        task.Id,
        task.Title,
        task.Description,
        Status = task.Status.ToString(),
        Priority = task.Priority.ToString(),
        task.DueAt,
        task.CreatedAt,
        task.CompletedAt,
        task.RelatedEntityType,
        task.RelatedEntityId
    };

    private static readonly System.Linq.Expressions.Expression<Func<TaskItem, object>> SummaryProjection =
        task => new
        {
            task.Id,
            task.Title,
            task.Description,
            Status = task.Status.ToString(),
            Priority = task.Priority.ToString(),
            task.DueAt,
            task.CreatedAt,
            task.CompletedAt,
            task.RelatedEntityType,
            task.RelatedEntityId
        };
}
