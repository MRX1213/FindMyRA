using HousingApp.Application;
using HousingApp.Application.DTOs.Housing;
using HousingApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/housing-catalog")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public sealed class HousingCatalogController(HousingCatalogService housingCatalog) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(HousingCatalogResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<HousingCatalogResponse> GetCatalog() => Ok(housingCatalog.GetCatalog());
}
