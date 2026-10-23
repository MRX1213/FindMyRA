using HousingApp.Api.Extensions;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Enums;
using HousingApp.Application.Services;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly HousingDbContext _dbContext;
    private readonly IHostEnvironment _environment;
    private readonly IAuditService _auditService;
    private readonly EmailLoginService _emailLoginService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        AuthService authService,
        HousingDbContext dbContext,
        IHostEnvironment environment,
        IAuditService auditService,
        EmailLoginService emailLoginService,
        ILogger<AuthController> logger)
    {
        _authService = authService;
        _dbContext = dbContext;
        _environment = environment;
        _auditService = auditService;
        _emailLoginService = emailLoginService;
        _logger = logger;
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
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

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
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var users = await _dbContext.UsersSet
            .AsNoTracking()
            .Where(u => u.IsActive && !u.IsOwner)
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

    [HttpPost("email-code/request")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(EmailCodeRequestResponse), StatusCodes.Status202Accepted)]
    public async Task<ActionResult<EmailCodeRequestResponse>> RequestEmailCode(
        [FromBody] EmailCodeRequest request,
        CancellationToken cancellationToken)
    {
        if (!await _emailLoginService.IsEligibleForEmailLoginAsync(request.Email, cancellationToken))
        {
            EmailDeliveryDiagnostics.Write(_logger, "EmailCodeEligibilitySuppressed", null,
                System.Diagnostics.Activity.Current?.TraceId.ToString() ?? HttpContext.TraceIdentifier, reason: "domain");
            return ControllerExtensions.BadRequestError(
                "EMAIL_DOMAIN_NOT_ALLOWED",
                "Use an approved school email address.",
                HttpContext);
        }

        var result = await _emailLoginService.RequestAsync(
            request.Email,
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            cancellationToken);
        return Accepted(result);
    }

    [HttpPost("email-code/verify")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> VerifyEmailCode(
        [FromBody] EmailCodeVerifyRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _emailLoginService.VerifyAsync(request, cancellationToken);
        return result is null
            ? ControllerExtensions.UnauthorizedError("AUTH_CODE_INVALID", "The sign-in code is invalid or expired.", HttpContext)
            : Ok(result);
    }

    [HttpPut("dev/users/{userId:guid}/role")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(DevUserSummary), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DevUserSummary>> UpdateDevUserRole(
        Guid userId,
        [FromBody] DevRoleUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        if (!Enum.TryParse<UserRole>(request.Role?.Trim(), ignoreCase: true, out var role) ||
            !Enum.IsDefined(role))
        {
            return ControllerExtensions.BadRequestError(
                "DEV_ROLE_INVALID",
                "Choose Student, RA, RD, or HousingAdmin.",
                HttpContext);
        }

        var user = await _dbContext.UsersSet
            .FirstOrDefaultAsync(item => item.Id == userId && item.IsActive && !item.IsOwner, cancellationToken);
        if (user is null)
        {
            return ControllerExtensions.NotFoundError(
                "DEV_USER_NOT_FOUND",
                "The development account was not found.",
                HttpContext);
        }

        if (user.Role != role)
        {
            foreach (var session in await _dbContext.RefreshTokensSet
                         .Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(cancellationToken))
                session.RevokedAt = DateTimeOffset.UtcNow;
        }
        user.Role = role;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(
            null,
            "auth.dev_role_updated",
            "User",
            user.Id.ToString(),
            AuditResult.Success,
            new { Role = role.ToString() },
            cancellationToken);

        return Ok(new DevUserSummary(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Role.ToString(),
            "Development-only account. Not for production use."));
    }
}
