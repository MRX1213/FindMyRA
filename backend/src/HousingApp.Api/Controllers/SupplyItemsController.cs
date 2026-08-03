using HousingApp.Application;
using HousingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/supply-items")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public class SupplyItemsController(HousingDbContext dbContext) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetActive(CancellationToken cancellationToken)
    {
        var items = await dbContext.SupplyItems
            .AsNoTracking()
            .Where(item => item.IsActive)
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
