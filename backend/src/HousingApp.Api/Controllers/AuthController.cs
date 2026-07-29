using HousingApp.Api.Extensions;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Application.Services;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly HousingDbContext _dbContext;

    public AuthController(AuthService authService, HousingDbContext dbContext)
    {
        _authService = authService;
        _dbContext = dbContext;
    }

    /// <summary>
    /// Development-only login by selecting a seeded user ID.
    /// </summary>
    [HttpPost("dev/login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> DevLogin([FromBody] DevLoginRequest request, CancellationToken cancellationToken)
    {
        var result = await _authService.DevLoginAsync(request, cancellationToken);
        if (result is null)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_FAILED", "Development login failed.", HttpContext);
        }

        return Ok(result);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> Refresh([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var result = await _authService.RefreshAsync(request, cancellationToken);
        if (result is null)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REFRESH_FAILED", "Refresh token is invalid or expired.", HttpContext);
        }

        return Ok(result);
    }

    /// <summary>
    /// Lists development-only accounts for the mobile login picker.
    /// </summary>
    [HttpGet("dev/users")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<DevUserSummary>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DevUserSummary>>> GetDevUsers(CancellationToken cancellationToken)
    {
        var users = await _dbContext.UsersSet
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.Role)
            .ThenBy(u => u.DisplayName)
            .Select(u => new DevUserSummary(
                u.Id,
                u.Email,
                u.DisplayName,
                u.Role.ToString(),
                "Development-only account. Not for production use."))
            .ToListAsync(cancellationToken);

        return Ok(users);
    }
}
