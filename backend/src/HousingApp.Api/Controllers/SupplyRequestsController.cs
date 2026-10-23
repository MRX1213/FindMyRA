using HousingApp.Api.Extensions;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.Services;
using HousingApp.Application.Supply;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/supply-requests")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public class SupplyRequestsController : ControllerBase
{
    private readonly HousingDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAssignmentAuthorizationService _authorizationService;
    private readonly ISupplyCatalogEligibilityService _supplyCatalogEligibility;
    private readonly INotificationDispatchService _notificationDispatchService;
    private readonly TimeProvider _timeProvider;

    public SupplyRequestsController(
        HousingDbContext dbContext,
        ICurrentUserService currentUserService,
        IAssignmentAuthorizationService authorizationService,
        ISupplyCatalogEligibilityService supplyCatalogEligibility,
        INotificationDispatchService notificationDispatchService,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _authorizationService = authorizationService;
        _supplyCatalogEligibility = supplyCatalogEligibility;
        _notificationDispatchService = notificationDispatchService;
        _timeProvider = timeProvider;
    }

    [HttpPost]
    [RequestSizeLimit(16_384)]
    public async Task<IActionResult> Create(CreateSupplyRequest request, CancellationToken cancellationToken)
    {
        if (_currentUserService.UserId is not { } studentId || _currentUserService.Role is not { } role)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        if (role != UserRole.Student)
        {
            return ControllerExtensions.ForbiddenError(
                "SUPPLY_REQUEST_STUDENT_ONLY",
                "Only students can create supply requests.",
                HttpContext);
        }

        var requestedItems = request.Items ?? [];
        if (requestedItems.Count > 20)
        {
            return ControllerExtensions.BadRequestError(
                "SUPPLY_REQUEST_TOO_LARGE",
                "A supply request cannot contain more than 20 line items.",
                HttpContext);
        }

        var notes = request.Notes?.ReplaceLineEndings("\n").Trim();
        if (string.IsNullOrWhiteSpace(notes))
        {
            notes = null;
        }

        if (notes?.Length > 500)
        {
            return ControllerExtensions.BadRequestError(
                "SUPPLY_NOTES_TOO_LONG",
                "Supply request notes cannot exceed 500 characters.",
                HttpContext);
        }

        if (notes?.Any(character => char.IsControl(character) && character is not '\n' and not '\t') == true)
        {
            return ControllerExtensions.BadRequestError(
                "SUPPLY_NOTES_INVALID_CHARACTERS",
                "Supply request notes contain unsupported control characters.",
                HttpContext);
        }

        var sectionId = await _authorizationService.GetActiveStudentSectionIdAsync(studentId, cancellationToken);
        if (sectionId is null)
        {
            return ControllerExtensions.BadRequestError("ACTIVE_ASSIGNMENT_REQUIRED", "An active housing assignment is required.", HttpContext);
        }

        var restrictedIds = await _supplyCatalogEligibility.GetRestrictedSupplyItemIdsAsync(
            studentId,
            role,
            cancellationToken);
        if (requestedItems.Any(item => restrictedIds.Contains(item.SupplyItemId)))
        {
            return ControllerExtensions.BadRequestError(
                LivingstonAlexanderSupplyRestriction.RestrictedItemErrorCode,
                LivingstonAlexanderSupplyRestriction.RestrictedItemErrorMessage,
                HttpContext);
        }

        var requestedIds = requestedItems.Select(item => item.SupplyItemId).Distinct().ToList();
        var catalogItems = await _dbContext.SupplyItems
            .Where(item => requestedIds.Contains(item.Id) && item.IsActive)
            .ToListAsync(cancellationToken);
        var catalogById = catalogItems.ToDictionary(item => item.Id);

        if (requestedItems.Count == 0 || requestedIds.Count != requestedItems.Count ||
            catalogItems.Count != requestedItems.Count || requestedItems.Any(item =>
                item.Quantity <= 0 || item.Quantity > catalogById[item.SupplyItemId].DefaultMaximumQuantity))
        {
            return ControllerExtensions.BadRequestError("INVALID_SUPPLY_ITEMS", "At least one active catalog item is required, with a positive quantity no greater than its maximum.", HttpContext);
        }

        var now = _timeProvider.GetUtcNow();
        var windows = SupplyRequestRateLimitPolicy.GetWindows(now);
        await using var quotaTransaction = _dbContext.Database.IsRelational()
            ? await _dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (quotaTransaction is not null)
        {
            var lockKey = GetStudentQuotaLockKey(studentId);
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({lockKey})",
                cancellationToken);
        }

        var requestsToday = await _dbContext.SupplyRequestsSet.CountAsync(existing =>
            existing.StudentId == studentId && existing.CreatedAt >= windows.DayStartUtc &&
            existing.CreatedAt < windows.DayEndUtc,
            cancellationToken);
        var requestsThisWeek = await _dbContext.SupplyRequestsSet.CountAsync(existing =>
            existing.StudentId == studentId && existing.CreatedAt >= windows.WeekStartUtc &&
            existing.CreatedAt < windows.WeekEndUtc,
            cancellationToken);

        // Weekly exhaustion has the later effective reset when both windows are full.
        if (requestsThisWeek >= SupplyRequestRateLimitPolicy.WeeklyLimit)
        {
            Response.Headers.RetryAfter = windows.WeekEndUtc.ToString("R");
            return ControllerExtensions.TooManyRequestsError(
                "SUPPLY_REQUEST_WEEKLY_LIMIT_REACHED",
                "A student account can submit two supply requests per ISO week. The weekly limit resets Monday at 00:00 UTC.",
                HttpContext);
        }

        if (requestsToday >= SupplyRequestRateLimitPolicy.DailyLimit)
        {
            Response.Headers.RetryAfter = windows.DayEndUtc.ToString("R");
            return ControllerExtensions.TooManyRequestsError(
                "SUPPLY_REQUEST_DAILY_LIMIT_REACHED",
                "A student account can submit one supply request per UTC calendar day. Try again after the next UTC midnight.",
                HttpContext);
        }

        var supplyRequest = new SupplyRequest
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            SectionId = sectionId.Value,
            Status = SupplyRequestStatus.Submitted,
            Notes = notes,
            CreatedAt = now,
            UpdatedAt = now,
            Items = requestedItems.Select(item => new SupplyRequestItem
            {
                Id = Guid.NewGuid(),
                SupplyItemId = item.SupplyItemId,
                Quantity = item.Quantity
            }).ToList()
        };

        _dbContext.SupplyRequestsSet.Add(supplyRequest);
        await _notificationDispatchService.DispatchSupplyRequestSubmittedAsync(
            supplyRequest.Id,
            supplyRequest.SectionId,
            studentId,
            cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        if (quotaTransaction is not null)
        {
            await quotaTransaction.CommitAsync(cancellationToken);
        }

        return CreatedAtAction(nameof(GetById), new { id = supplyRequest.Id }, ToDetail(supplyRequest, catalogItems));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUserService.UserId is null || _currentUserService.Role is null)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var request = await _dbContext.SupplyRequestsSet
            .AsNoTracking()
            .Include(r => r.Items)
            .ThenInclude(item => item.SupplyItem)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request is null)
        {
            return ControllerExtensions.NotFoundError("REQUEST_NOT_FOUND", "Supply request was not found.", HttpContext);
        }

        if (!await _authorizationService.CanAccessSupplyRequestAsync(
                _currentUserService.UserId.Value,
                _currentUserService.Role.Value,
                id,
                cancellationToken))
        {
            return ControllerExtensions.ForbiddenError("REQUEST_NOT_AUTHORIZED", "You do not have permission to access this request.", HttpContext);
        }

        return Ok(ToDetail(request, request.Items.Select(item => item.SupplyItem)));
    }

    [HttpPut("{id:guid}/fulfillment")]
    public async Task<IActionResult> Fulfill(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUserService.UserId is not { } userId || _currentUserService.Role is not { } role)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        if (role != UserRole.RA)
        {
            return ControllerExtensions.ForbiddenError(
                "SUPPLY_REQUEST_FULFILLMENT_RA_ONLY",
                "Only an assigned RA can fulfill a supply request.",
                HttpContext);
        }

        var request = await _dbContext.SupplyRequestsSet
            .Include(r => r.Items)
            .ThenInclude(item => item.SupplyItem)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (request is null)
        {
            return ControllerExtensions.NotFoundError("REQUEST_NOT_FOUND", "Supply request was not found.", HttpContext);
        }

        if (!await _authorizationService.CanAccessSupplyRequestAsync(userId, role, id, cancellationToken))
        {
            return ControllerExtensions.ForbiddenError(
                "REQUEST_NOT_AUTHORIZED",
                "You do not have permission to fulfill this request.",
                HttpContext);
        }

        if (request.Status is SupplyRequestStatus.Rejected or SupplyRequestStatus.Cancelled)
        {
            return ControllerExtensions.BadRequestError(
                "REQUEST_NOT_FULFILLABLE",
                "Rejected or cancelled supply requests cannot be fulfilled.",
                HttpContext);
        }

        if (request.Status != SupplyRequestStatus.Completed)
        {
            var now = DateTimeOffset.UtcNow;
            request.Status = SupplyRequestStatus.Completed;
            request.CompletedAt = now;
            request.UpdatedAt = now;
            await _notificationDispatchService.DispatchSupplyRequestFulfilledAsync(
                request.Id,
                request.StudentId,
                cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return Ok(ToDetail(request, request.Items.Select(item => item.SupplyItem)));
    }

    [HttpGet]
    public async Task<IActionResult> GetMine(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is null || _currentUserService.Role is null)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var userId = _currentUserService.UserId.Value;
        var query = _dbContext.SupplyRequestsSet.AsNoTracking();

        query = _currentUserService.Role.Value switch
        {
            UserRole.Student => query.Where(r => r.StudentId == userId),
            UserRole.RA => query.Where(r => _dbContext.StaffAssignmentsSet.Any(a =>
                a.UserId == userId && a.SectionId == r.SectionId && a.Status == AssignmentStatus.Active &&
                a.StartsAt <= DateTimeOffset.UtcNow && (a.EndsAt == null || a.EndsAt > DateTimeOffset.UtcNow))),
            UserRole.RD => query.Where(r => _dbContext.SectionsSet.Any(s => s.Id == r.SectionId &&
                _dbContext.StaffAssignmentsSet.Any(a => a.UserId == userId && a.ResidenceHallId == s.ResidenceHallId &&
                    a.Status == AssignmentStatus.Active && a.StartsAt <= DateTimeOffset.UtcNow &&
                    (a.EndsAt == null || a.EndsAt > DateTimeOffset.UtcNow)))),
            UserRole.HousingAdmin => query,
            _ => query.Where(_ => false)
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(r => r.Items)
            .ThenInclude(item => item.SupplyItem)
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return Ok(new
        {
            items = items.Select(r => ToDetail(r, r.Items.Select(item => item.SupplyItem))),
            page,
            pageSize,
            totalCount
        });
    }

    private static long GetStudentQuotaLockKey(Guid studentId)
    {
        var bytes = studentId.ToByteArray();
        return BitConverter.ToInt64(bytes, 0) ^ BitConverter.ToInt64(bytes, 8);
    }

    private static object ToDetail(SupplyRequest request, IEnumerable<SupplyItem> catalogItems)
    {
        var catalogById = catalogItems.ToDictionary(item => item.Id);
        return new
        {
            request.Id,
            request.StudentId,
            request.SectionId,
            Status = request.Status.ToString(),
            request.Notes,
            request.CreatedAt,
            request.UpdatedAt,
            request.CompletedAt,
            Items = request.Items.Select(item => new
            {
                item.SupplyItemId,
                Name = catalogById[item.SupplyItemId].Name,
                Description = catalogById[item.SupplyItemId].Description,
                item.Quantity
            })
        };
    }
}

public sealed record CreateSupplyRequest(IReadOnlyList<CreateSupplyRequestItem>? Items, string? Notes);
public sealed record CreateSupplyRequestItem(Guid SupplyItemId, int Quantity);
