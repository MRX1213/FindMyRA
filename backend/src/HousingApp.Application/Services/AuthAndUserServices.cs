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
    private readonly TimeProvider _timeProvider;

    public AuthService(
        IIdentityProvider identityProvider,
        ITokenService tokenService,
        IAuditService auditService,
        IApplicationDbContext dbContext,
        TimeProvider timeProvider)
    {
        _identityProvider = identityProvider;
        _tokenService = tokenService;
        _auditService = auditService;
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<TokenResponse?> DevLoginAsync(DevLoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _identityProvider.AuthenticateDevUserAsync(request.UserId, cancellationToken);
        if (user is null || !user.IsActive || user.IsOwner)
        {
            await _auditService.LogAsync(request.UserId, "auth.dev_login", "User", request.UserId.ToString(), AuditResult.Failure, cancellationToken: cancellationToken);
            return null;
        }

        var sessionId = Guid.NewGuid();
        var (accessToken, expiresAt) = _tokenService.CreateAccessToken(user, sessionId);
        var refreshToken = _tokenService.GenerateRefreshToken();
        var refreshEntity = new RefreshToken
        {
            Id = sessionId,
            UserId = user.Id,
            TokenHash = _tokenService.HashToken(refreshToken),
            ExpiresAt = _timeProvider.GetUtcNow().AddDays(7),
            CreatedAt = _timeProvider.GetUtcNow()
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
            .FirstOrDefaultAsync(t => (t.TokenHash == hash || t.TokenHash == "otp:" + hash) && t.RevokedAt == null, cancellationToken);

        if (existing is null || existing.ExpiresAt <= _timeProvider.GetUtcNow() || !existing.User.IsActive ||
            (existing.User.IsOwner && !existing.TokenHash.StartsWith("otp:", StringComparison.Ordinal)))
        {
            await _auditService.LogAsync(null, "auth.refresh", "RefreshToken", null, AuditResult.Failure, cancellationToken: cancellationToken);
            return null;
        }

        existing.RevokedAt = _timeProvider.GetUtcNow();

        var newRefreshToken = _tokenService.GenerateRefreshToken();
        var emailVerified = existing.TokenHash.StartsWith("otp:", StringComparison.Ordinal);
        var newHash = (emailVerified ? "otp:" : "") + _tokenService.HashToken(newRefreshToken);
        existing.ReplacedByTokenHash = newHash;

        var replacement = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = existing.UserId,
            TokenHash = newHash,
            ExpiresAt = _timeProvider.GetUtcNow().AddDays(7),
            CreatedAt = _timeProvider.GetUtcNow()
        };
        _dbContext.AddRefreshToken(replacement);

        var (accessToken, expiresAt) = _tokenService.CreateAccessToken(existing.User, replacement.Id, emailVerified: emailVerified);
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
    private readonly HousingCatalogService _housingCatalog;
    private readonly TimeProvider _timeProvider;

    public UserProfileService(
        IApplicationDbContext dbContext,
        HousingCatalogService housingCatalog,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _housingCatalog = housingCatalog;
        _timeProvider = timeProvider;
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

        return await MapCurrentUserAsync(user, cancellationToken);
    }

    public async Task<OnboardingUpdateResult> UpdateOnboardingAsync(
        Guid userId,
        UpdateOnboardingRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);
        if (user is null)
        {
            return new OnboardingUpdateResult(
                null!,
                "USER_NOT_FOUND",
                "Current user was not found.");
        }

        if (user.Role != UserRole.Student)
        {
            return new OnboardingUpdateResult(
                await MapCurrentUserAsync(user, cancellationToken),
                "ONBOARDING_NOT_APPLICABLE",
                "Only student accounts complete self-serve onboarding.");
        }

        var firstName = NormalizeName(request.FirstName);
        var lastName = NormalizeName(request.LastName);
        ClassStanding? classStanding = null;
        if (!string.IsNullOrWhiteSpace(request.ClassStanding))
        {
            if (!Enum.TryParse<ClassStanding>(request.ClassStanding.Trim(), ignoreCase: true, out var parsed) ||
                !Enum.IsDefined(parsed))
            {
                return new OnboardingUpdateResult(
                    await MapCurrentUserAsync(user, cancellationToken),
                    "CLASS_STANDING_INVALID",
                    "Class standing must be Freshman or Upperclassman.");
            }

            classStanding = parsed;
        }

        var effectiveClassStanding = classStanding?.ToString() ?? user.ClassStanding?.ToString();
        if (!_housingCatalog.TryValidateSelection(
                effectiveClassStanding,
                request.Housing?.HouseCode,
                request.Housing?.FloorCode,
                request.Housing?.RoomCode,
                request.Housing?.BedLocationCode,
                out var housingErrorCode,
                out var housingErrorMessage))
        {
            return new OnboardingUpdateResult(
                await MapCurrentUserAsync(user, cancellationToken),
                housingErrorCode,
                housingErrorMessage);
        }

        if (firstName is not null)
        {
            user.FirstName = firstName;
        }

        if (lastName is not null)
        {
            user.LastName = lastName;
        }

        if (classStanding is not null)
        {
            user.ClassStanding = classStanding;
        }

        if (request.Complete)
        {
            if (string.IsNullOrWhiteSpace(user.FirstName) || string.IsNullOrWhiteSpace(user.LastName))
            {
                return new OnboardingUpdateResult(
                    await MapCurrentUserAsync(user, cancellationToken),
                    "ONBOARDING_NAME_REQUIRED",
                    "First and last name are required to finish onboarding.");
            }

            if (user.ClassStanding is null)
            {
                return new OnboardingUpdateResult(
                    await MapCurrentUserAsync(user, cancellationToken),
                    "CLASS_STANDING_REQUIRED",
                    "Class standing is required to finish onboarding.");
            }
        }

        if (user.FirstName is not null && user.LastName is not null)
        {
            user.DisplayName = $"{user.FirstName} {user.LastName}";
        }

        // Self-reported codes are stored only after catalog validation. They never create
        // HousingAssignment rows or private-chat membership.
        if (request.Housing is not null)
        {
            user.SelfReportedHouseCode = NormalizeCode(request.Housing.HouseCode);
            user.SelfReportedFloorCode = NormalizeCode(request.Housing.FloorCode);
            user.SelfReportedRoomCode = NormalizeCode(request.Housing.RoomCode);
            user.SelfReportedBedLocationCode = NormalizeCode(request.Housing.BedLocationCode);
        }

        if (request.Complete)
        {
            user.OnboardingCompletedAt ??= _timeProvider.GetUtcNow();
        }

        user.UpdatedAt = _timeProvider.GetUtcNow();
        await _dbContext.SaveChangesAsync(cancellationToken);

        var profile = await GetCurrentUserAsync(userId, cancellationToken);
        return new OnboardingUpdateResult(profile!);
    }

    private async Task<CurrentUserResponse> MapCurrentUserAsync(User user, CancellationToken cancellationToken)
    {
        CurrentHousingAssignmentDto? housing = null;
        CurrentStaffAssignmentDto? staff = null;

        if (user.Role == UserRole.Student)
        {
            var assignment = await _dbContext.HousingAssignments
                .AsNoTracking()
                .Include(a => a.Section)
                .ThenInclude(s => s.ResidenceHall)
                .Where(a => a.UserId == user.Id && a.Status == AssignmentStatus.Active)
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
                .Where(a => a.UserId == user.Id && a.Status == AssignmentStatus.Active)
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

        SelfReportedHousingDto? selfReported = null;
        if (user.SelfReportedHouseCode is not null ||
            user.SelfReportedFloorCode is not null ||
            user.SelfReportedRoomCode is not null ||
            user.SelfReportedBedLocationCode is not null)
        {
            selfReported = new SelfReportedHousingDto(
                user.SelfReportedHouseCode,
                user.SelfReportedFloorCode,
                user.SelfReportedRoomCode,
                user.SelfReportedBedLocationCode);
        }

        return new CurrentUserResponse(
            user.Id,
            user.UniversityUserId,
            user.Email,
            user.DisplayName,
            user.Role.ToString(),
            user.IsActive,
            user.IsOwner,
            user.NeedsOnboarding,
            user.IsOnboardingComplete,
            user.FirstName,
            user.LastName,
            user.ClassStanding?.ToString(),
            selfReported,
            housing,
            staff);
    }

    private static string? NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length is < 1 or > 100 ? null : trimmed;
    }

    private static string? NormalizeCode(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
