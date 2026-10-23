using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.Services;
using HousingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/supply-items")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public class SupplyItemsController(
    HousingDbContext dbContext,
    ICurrentUserService currentUserService,
    ISupplyCatalogEligibilityService supplyCatalogEligibility) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetActive(CancellationToken cancellationToken)
    {
        var itemsQuery = dbContext.SupplyItems
            .AsNoTracking()
            .Where(item => item.IsActive);

        if (currentUserService.UserId is { } userId &&
            currentUserService.Role is { } role)
        {
            var restrictedIds = await supplyCatalogEligibility.GetRestrictedSupplyItemIdsAsync(
                userId,
                role,
                cancellationToken);
            if (restrictedIds.Count > 0)
            {
                itemsQuery = itemsQuery.Where(item => !restrictedIds.Contains(item.Id));
            }
        }

        var items = await itemsQuery
            .OrderBy(item => item.Name)
            .Select(item => new
            {
                item.Id,
                item.Name,
                item.Description,
                item.DefaultMaximumQuantity
            })
            .ToListAsync(cancellationToken);

        return Ok(items);
    }
}
