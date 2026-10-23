using System.ComponentModel.DataAnnotations;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Users;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

public sealed class OwnerUserAdminService(
    IApplicationDbContext dbContext,
    IAuditService auditService,
    SessionRevocationService sessionRevocation,
    TimeProvider timeProvider)
{
    public async Task<bool> IsActiveOwnerAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await dbContext.Users.AsNoTracking().AnyAsync(
            user => user.Id == userId && user.IsOwner && user.IsActive,
            cancellationToken);
    }

    public async Task<AdminUserListResponse> SearchAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = dbContext.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(user =>
                user.NormalizedEmail.Contains(term) ||
                user.DisplayName.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderBy(user => user.DisplayName)
            .ThenBy(user => user.Email)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = new List<AdminUserSummaryDto>(users.Count);
        foreach (var user in users)
        {
            items.Add(await MapSummaryAsync(user, cancellationToken));
        }

        return new AdminUserListResponse(items, page, pageSize, total);
    }

    public async Task<OwnerAdminResult<AdminUserSummaryDto>> CreateAsync(
        Guid actorUserId,
        AdminUserCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await dbContext.ExecuteSerializableAsync(
                () => CreateCoreAsync(actorUserId, request, cancellationToken), cancellationToken);
        }
        catch (MutationConflictException)
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail("PENDING_STALE", "Concurrent change. Refresh and retry.");
        }
    }

    private async Task<OwnerAdminResult<AdminUserSummaryDto>> CreateCoreAsync(
        Guid actorUserId,
        AdminUserCreateRequest request,
        CancellationToken cancellationToken)
    {
        if (!await IsActiveOwnerAsync(actorUserId, cancellationToken))
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail("OWNER_REQUIRED", "Only the active owner may manage users.");
        }

        if (!TryParseAssignableRole(request.Role, out var role))
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail(
                "ROLE_INVALID",
                "Role must be Student, RA, or RD. Owner and HousingAdmin cannot be granted.");
        }

        var email = OwnerBootstrapService.NormalizeEmail(request.Email);
        var displayName = request.DisplayName.Trim();
        if (displayName.Length is < 2 or > 200)
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail("NAME_INVALID", "Display name must be 2–200 characters.");
        }

        if (email.Length > 256 || !new EmailAddressAttribute().IsValid(email))
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail("EMAIL_INVALID", "A valid email address is required.");
        }

        if (await dbContext.Users.AnyAsync(user => user.NormalizedEmail == email, cancellationToken))
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail("USER_EXISTS", "A user already exists for that email.");
        }

        var placementError = await ValidatePlacementForRoleAsync(role, request.SectionId, request.ResidenceHallId, cancellationToken);
        if (placementError is not null)
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail(placementError.Value.Code, placementError.Value.Message);
        }

        var now = timeProvider.GetUtcNow();
        var user = new User
        {
            Id = Guid.NewGuid(),
            UniversityUserId = $"pending:{email}",
            Email = email,
            NormalizedEmail = email,
            DisplayName = displayName,
            FirstName = NormalizeOptionalName(request.FirstName),
            LastName = NormalizeOptionalName(request.LastName),
            Role = role,
            IsOwner = false,
            IsActive = true,
            OnboardingCompletedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };

        if (user.FirstName is not null && user.LastName is not null)
        {
            user.DisplayName = $"{user.FirstName} {user.LastName}";
        }

        dbContext.AddUser(user);
        await EndActiveAssignmentsAsync(user.Id, now, cancellationToken);
        await CreateAssignmentForRoleAsync(user, role, request.SectionId, request.ResidenceHallId, now, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditService.LogAsync(
            actorUserId,
            "owner.user_created",
            "User",
            user.Id.ToString(),
            AuditResult.Success,
            new { user.Email, Role = user.Role.ToString(), request.SectionId, request.ResidenceHallId },
            cancellationToken);

        return OwnerAdminResult<AdminUserSummaryDto>.Ok(await MapSummaryAsync(user, cancellationToken));
    }

    public async Task<OwnerAdminResult<AdminUserSummaryDto>> UpdateAsync(
        Guid actorUserId,
        Guid targetUserId,
        AdminUserUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await dbContext.ExecuteSerializableAsync(
                () => UpdateCoreAsync(actorUserId, targetUserId, request, cancellationToken), cancellationToken);
        }
        catch (MutationConflictException)
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail("PENDING_STALE", "Concurrent change. Refresh and retry.");
        }
    }

    private async Task<OwnerAdminResult<AdminUserSummaryDto>> UpdateCoreAsync(
        Guid actorUserId,
        Guid targetUserId,
        AdminUserUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (!await IsActiveOwnerAsync(actorUserId, cancellationToken))
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail("OWNER_REQUIRED", "Only the active owner may manage users.");
        }

        var target = await dbContext.Users.FirstOrDefaultAsync(user => user.Id == targetUserId, cancellationToken);
        if (target is null)
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail("USER_NOT_FOUND", "User was not found.");
        }

        if (target.IsOwner)
        {
            if (request.IsActive == false ||
                (request.Role is not null &&
                 !string.Equals(request.Role, UserRole.HousingAdmin.ToString(), StringComparison.OrdinalIgnoreCase)))
            {
                return OwnerAdminResult<AdminUserSummaryDto>.Fail(
                    "OWNER_LOCKOUT_FORBIDDEN",
                    "The owner cannot be deactivated or demoted through admin mutations.");
            }
        }

        var roleChanging = false;
        UserRole? newRole = null;
        if (request.Role is not null)
        {
            if (string.Equals(request.Role, UserRole.HousingAdmin.ToString(), StringComparison.OrdinalIgnoreCase) ||
                string.Equals(request.Role, "Owner", StringComparison.OrdinalIgnoreCase))
            {
                return OwnerAdminResult<AdminUserSummaryDto>.Fail(
                    "OWNER_PRIVILEGE_FORBIDDEN",
                    "Owner and HousingAdmin privileges cannot be granted to other users.");
            }

            if (!TryParseAssignableRole(request.Role, out var role))
            {
                return OwnerAdminResult<AdminUserSummaryDto>.Fail("ROLE_INVALID", "Role must be Student, RA, or RD.");
            }

            newRole = role;
            roleChanging = role != target.Role;
        }

        var activeChanging = request.IsActive is not null && request.IsActive.Value != target.IsActive;
        var placementChanging = request.SectionId is not null || request.ResidenceHallId is not null;
        var sensitive = roleChanging || activeChanging || placementChanging;

        if (sensitive && !request.ConfirmSensitiveChange)
        {
            return OwnerAdminResult<AdminUserSummaryDto>.Fail(
                "CONFIRMATION_REQUIRED",
                "Sensitive role, active-state, or placement changes require confirmSensitiveChange.");
        }

        var effectiveRole = newRole ?? target.Role;
        if (roleChanging || placementChanging)
        {
            var placementError = await ValidatePlacementForRoleAsync(
                effectiveRole,
                request.SectionId,
                request.ResidenceHallId,
                cancellationToken);
            if (placementError is not null)
            {
                return OwnerAdminResult<AdminUserSummaryDto>.Fail(placementError.Value.Code, placementError.Value.Message);
            }
        }

        var previousRole = target.Role;
        var previousActive = target.IsActive;
        var now = timeProvider.GetUtcNow();

        if (!string.IsNullOrWhiteSpace(request.DisplayName))
        {
            var displayName = request.DisplayName.Trim();
            if (displayName.Length is < 2 or > 200)
            {
                return OwnerAdminResult<AdminUserSummaryDto>.Fail("NAME_INVALID", "Display name must be 2–200 characters.");
            }

            target.DisplayName = displayName;
        }

        if (newRole is not null)
        {
            target.Role = newRole.Value;
            target.OnboardingCompletedAt ??= now;
        }

        if (request.IsActive is not null)
        {
            target.IsActive = request.IsActive.Value;
        }

        if (roleChanging || placementChanging)
        {
            await EndActiveAssignmentsAsync(target.Id, now, cancellationToken);
            await CreateAssignmentForRoleAsync(
                target,
                target.Role,
                request.SectionId,
                request.ResidenceHallId,
                now,
                cancellationToken);
        }

        target.UpdatedAt = now;
        await dbContext.SaveChangesAsync(cancellationToken);

        if (sensitive)
        {
            await sessionRevocation.RevokeAllRefreshTokensAsync(target.Id, cancellationToken);
        }

        await auditService.LogAsync(
            actorUserId,
            "owner.user_updated",
            "User",
            target.Id.ToString(),
            AuditResult.Success,
            new
            {
                PreviousRole = previousRole.ToString(),
                NewRole = target.Role.ToString(),
                PreviousActive = previousActive,
                NewActive = target.IsActive,
                request.SectionId,
                request.ResidenceHallId
            },
            cancellationToken);

        return OwnerAdminResult<AdminUserSummaryDto>.Ok(await MapSummaryAsync(target, cancellationToken));
    }

    private static bool TryParseAssignableRole(string? role, out UserRole parsed)
    {
        parsed = default;
        if (!Enum.TryParse(role, true, out parsed) || !Enum.IsDefined(parsed))
        {
            return false;
        }

        return parsed is UserRole.Student or UserRole.RA or UserRole.RD;
    }

    private async Task<(string Code, string Message)?> ValidatePlacementForRoleAsync(
        UserRole role,
        Guid? sectionId,
        Guid? residenceHallId,
        CancellationToken cancellationToken)
    {
        switch (role)
        {
            case UserRole.Student:
            case UserRole.RA:
                if (sectionId is null)
                {
                    return ("PLACEMENT_REQUIRED", "Student and RA accounts require an active section placement.");
                }

                var sectionOk = await dbContext.Sections
                    .AsNoTracking()
                    .AnyAsync(
                        item => item.Id == sectionId && item.IsActive && item.ResidenceHall.IsActive,
                        cancellationToken);
                return sectionOk
                    ? null
                    : ("PLACEMENT_INVALID", "The selected section is not active.");

            case UserRole.RD:
                if (residenceHallId is null)
                {
                    return ("PLACEMENT_REQUIRED", "RD accounts require an active residence hall assignment.");
                }

                var hallOk = await dbContext.ResidenceHalls.AsNoTracking().AnyAsync(
                    hall => hall.Id == residenceHallId && hall.IsActive,
                    cancellationToken);
                return hallOk
                    ? null
                    : ("PLACEMENT_INVALID", "The selected residence hall is not active.");

            default:
                return ("ROLE_INVALID", "Unsupported role.");
        }
    }

    private async Task EndActiveAssignmentsAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var housing = await dbContext.HousingAssignments
            .Where(item => item.UserId == userId && item.Status == AssignmentStatus.Active)
            .ToListAsync(cancellationToken);
        foreach (var assignment in housing)
        {
            assignment.Status = AssignmentStatus.Ended;
            assignment.EndsAt = now;
        }

        var staff = await dbContext.StaffAssignments
            .Where(item => item.UserId == userId && item.Status == AssignmentStatus.Active)
            .ToListAsync(cancellationToken);
        foreach (var assignment in staff)
        {
            assignment.Status = AssignmentStatus.Ended;
            assignment.EndsAt = now;
        }
    }

    private async Task CreateAssignmentForRoleAsync(
        User user,
        UserRole role,
        Guid? sectionId,
        Guid? residenceHallId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (role == UserRole.Student && sectionId is not null)
        {
            dbContext.AddHousingAssignment(new HousingAssignment
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                SectionId = sectionId.Value,
                StartsAt = now,
                Status = AssignmentStatus.Active
            });
            return;
        }

        if (role == UserRole.RA && sectionId is not null)
        {
            var section = await dbContext.Sections
                .AsNoTracking()
                .FirstAsync(item => item.Id == sectionId.Value, cancellationToken);
            dbContext.AddStaffAssignment(new StaffAssignment
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                ResidenceHallId = section.ResidenceHallId,
                SectionId = section.Id,
                StartsAt = now,
                Status = AssignmentStatus.Active
            });
            return;
        }

        if (role == UserRole.RD && residenceHallId is not null)
        {
            dbContext.AddStaffAssignment(new StaffAssignment
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                ResidenceHallId = residenceHallId.Value,
                SectionId = null,
                StartsAt = now,
                Status = AssignmentStatus.Active
            });
        }
    }

    private static string? NormalizeOptionalName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length is < 1 or > 100 ? null : trimmed;
    }

    private async Task<AdminUserSummaryDto> MapSummaryAsync(User user, CancellationToken cancellationToken)
    {
        CurrentHousingAssignmentDto? housing = null;
        CurrentStaffAssignmentDto? staff = null;

        if (user.Role == UserRole.Student)
        {
            var assignment = await dbContext.HousingAssignments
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
            var assignment = await dbContext.StaffAssignments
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

        return new AdminUserSummaryDto(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Role.ToString(),
            user.IsActive,
            user.IsOwner,
            housing,
            staff);
    }
}
