using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Application.DTOs.Users;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

public class AuthService
{
    private readonly IIdentityProvider _identityProvider;
    private readonly ITokenService _tokenService;
    private readonly IAuditService _auditService;
    private readonly IApplicationDbContext _dbContext;

    public AuthService(
        IIdentityProvider identityProvider,
        ITokenService tokenService,
        IAuditService auditService,
        IApplicationDbContext dbContext)
    {
        _identityProvider = identityProvider;
        _tokenService = tokenService;
        _auditService = auditService;
        _dbContext = dbContext;
    }

    public async Task<TokenResponse?> DevLoginAsync(DevLoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _identityProvider.AuthenticateDevUserAsync(request.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            await _auditService.LogAsync(request.UserId, "auth.dev_login", "User", request.UserId.ToString(), AuditResult.Failure, cancellationToken: cancellationToken);
            return null;
        }

        var (accessToken, expiresAt) = _tokenService.CreateAccessToken(user);
        var refreshToken = _tokenService.GenerateRefreshToken();
        var refreshEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = _tokenService.HashToken(refreshToken),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
            CreatedAt = DateTimeOffset.UtcNow
        };

        _dbContext.AddRefreshToken(refreshEntity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(user.Id, "auth.dev_login", "User", user.Id.ToString(), AuditResult.Success, cancellationToken: cancellationToken);

        return new TokenResponse(
            accessToken,
            refreshToken,
            expiresAt,
            user.Id,
            user.Role.ToString(),
            user.DisplayName);
    }

    public async Task<TokenResponse?> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var hash = _tokenService.HashToken(request.RefreshToken);
        var existing = await _dbContext.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.RevokedAt == null, cancellationToken);

        if (existing is null || existing.ExpiresAt <= DateTimeOffset.UtcNow || !existing.User.IsActive)
        {
            await _auditService.LogAsync(null, "auth.refresh", "RefreshToken", null, AuditResult.Failure, cancellationToken: cancellationToken);
            return null;
        }

        existing.RevokedAt = DateTimeOffset.UtcNow;

        var newRefreshToken = _tokenService.GenerateRefreshToken();
        var newHash = _tokenService.HashToken(newRefreshToken);
        existing.ReplacedByTokenHash = newHash;

        var replacement = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = existing.UserId,
            TokenHash = newHash,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
            CreatedAt = DateTimeOffset.UtcNow
        };
        _dbContext.AddRefreshToken(replacement);

        var (accessToken, expiresAt) = _tokenService.CreateAccessToken(existing.User);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(existing.UserId, "auth.refresh", "User", existing.UserId.ToString(), AuditResult.Success, cancellationToken: cancellationToken);

        return new TokenResponse(
            accessToken,
            newRefreshToken,
            expiresAt,
            existing.User.Id,
            existing.User.Role.ToString(),
            existing.User.DisplayName);
    }
}

public class UserProfileService
{
    private readonly IApplicationDbContext _dbContext;

    public UserProfileService(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);

        if (user is null)
        {
            return null;
        }

        CurrentHousingAssignmentDto? housing = null;
        CurrentStaffAssignmentDto? staff = null;

        if (user.Role == UserRole.Student)
        {
            var assignment = await _dbContext.HousingAssignments
                .AsNoTracking()
                .Include(a => a.Section)
                .ThenInclude(s => s.ResidenceHall)
                .Where(a => a.UserId == userId && a.Status == AssignmentStatus.Active)
                .OrderByDescending(a => a.StartsAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (assignment is not null)
            {
                housing = new CurrentHousingAssignmentDto(
                    assignment.Id,
                    assignment.SectionId,
                    assignment.Section.Name,
                    assignment.Section.ResidenceHallId,
                    assignment.Section.ResidenceHall.Name,
                    assignment.Section.ResidenceHall.Campus,
                    assignment.StartsAt,
                    assignment.EndsAt,
                    assignment.Status.ToString());
            }
        }
        else if (user.Role is UserRole.RA or UserRole.RD)
        {
            var assignment = await _dbContext.StaffAssignments
                .AsNoTracking()
                .Include(a => a.ResidenceHall)
                .Include(a => a.Section)
                .Where(a => a.UserId == userId && a.Status == AssignmentStatus.Active)
                .OrderByDescending(a => a.StartsAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (assignment is not null)
            {
                staff = new CurrentStaffAssignmentDto(
                    assignment.Id,
                    assignment.ResidenceHallId,
                    assignment.ResidenceHall.Name,
                    assignment.SectionId,
                    assignment.Section?.Name,
                    assignment.StartsAt,
                    assignment.EndsAt,
                    assignment.Status.ToString());
            }
        }

        return new CurrentUserResponse(
            user.Id,
            user.UniversityUserId,
            user.Email,
            user.DisplayName,
            user.Role.ToString(),
            user.IsActive,
            housing,
            staff);
    }
}
