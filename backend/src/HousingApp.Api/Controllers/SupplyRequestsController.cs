using HousingApp.Api.Extensions;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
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

    public SupplyRequestsController(
        HousingDbContext dbContext,
        ICurrentUserService currentUserService,
        IAssignmentAuthorizationService authorizationService)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _authorizationService = authorizationService;
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUserService.UserId is null || _currentUserService.Role is null)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var request = await _dbContext.SupplyRequestsSet
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new
            {
                r.Id,
                r.StudentId,
                r.SectionId,
                r.Status,
                r.Notes,
                r.CreatedAt,
                r.UpdatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (request is null)
        {
            return ControllerExtensions.NotFoundError("REQUEST_NOT_FOUND", "Supply request was not found.", HttpContext);
        }

        var authorized = await _authorizationService.CanAccessSupplyRequestAsync(
            _currentUserService.UserId.Value,
            _currentUserService.Role.Value,
            id,
            cancellationToken);

        if (!authorized)
        {
            return ControllerExtensions.ForbiddenError(
                "REQUEST_NOT_AUTHORIZED",
                "You do not have permission to access this request.",
                HttpContext);
        }

        return Ok(request);
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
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

        var query = _dbContext.SupplyRequestsSet.AsNoTracking();
        var userId = _currentUserService.UserId.Value;
        var role = _currentUserService.Role.Value;

        query = role switch
        {
            UserRole.Student => query.Where(r => r.StudentId == userId),
            UserRole.RA => query.Where(r =>
                _dbContext.StaffAssignmentsSet.Any(a =>
                    a.UserId == userId &&
                    a.SectionId == r.SectionId &&
                    a.Status == AssignmentStatus.Active)),
            UserRole.RD => query.Where(r =>
                _dbContext.SectionsSet.Any(s =>
                    s.Id == r.SectionId &&
                    _dbContext.StaffAssignmentsSet.Any(a =>
                        a.UserId == userId &&
                        a.ResidenceHallId == s.ResidenceHallId &&
                        a.Status == AssignmentStatus.Active))),
            UserRole.HousingAdmin => query,
            _ => query.Where(_ => false)
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new
            {
                r.Id,
                r.StudentId,
                r.SectionId,
                r.Status,
                r.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(new
        {
            items,
            page,
            pageSize,
            totalCount
        });
    }
}
