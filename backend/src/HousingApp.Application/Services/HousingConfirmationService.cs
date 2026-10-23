using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Housing;
using HousingApp.Application.DTOs.Users;
using HousingApp.Application.Options;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HousingApp.Application.Services;

public sealed class HousingConfirmationService(
    IApplicationDbContext dbContext,
    IAssignmentAuthorizationService assignmentAuthorization,
    CatalogSectionMappingService mappingService,
    HousingCatalogService housingCatalog,
    IAuditService auditService,
    TimeProvider timeProvider,
    IOptions<HousingConfirmationOptions> options)
{
    private readonly HousingConfirmationOptions _options = options.Value;

    public async Task<HousingConfirmationResult<PendingHousingConfirmationListResponse>> ListPendingAsync(
        Guid actorUserId,
        UserRole actorRole,
        CancellationToken cancellationToken = default)
    {
        var actor = await dbContext.Users.AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == actorUserId && user.IsActive, cancellationToken);
        if (actor is null)
        {
            return HousingConfirmationResult<PendingHousingConfirmationListResponse>.Fail(
                "ACTOR_INACTIVE",
                "Current user is inactive.");
        }

        if (!await CanConfirmGenerallyAsync(actor, actorRole, cancellationToken))
        {
            return HousingConfirmationResult<PendingHousingConfirmationListResponse>.Fail(
                "CONFIRMATION_FORBIDDEN",
                "You are not permitted to review housing confirmations.");
        }

        var now = timeProvider.GetUtcNow();
        var candidates = await dbContext.Users
            .AsNoTracking()
            .Where(user =>
                user.IsActive &&
                user.Role == UserRole.Student &&
                user.SelfReportedHouseCode != null &&
                user.SelfReportedRoomCode != null &&
                user.SelfReportedBedLocationCode != null)
            .OrderBy(user => user.UpdatedAt)
            .ToListAsync(cancellationToken);

        var items = new List<PendingHousingConfirmationDto>();
        foreach (var student in candidates)
        {
            var approved = await dbContext.HousingAssignments.AsNoTracking().Where(
                a => a.UserId == student.Id && a.Status == AssignmentStatus.Active &&
                     a.StartsAt <= now && (a.EndsAt == null || a.EndsAt > now))
                .ToListAsync(cancellationToken);
            if (approved.Any(a => MatchesReport(a, student)))
            {
                continue;
            }

            var mapping = await mappingService.ResolveAsync(
                student.SelfReportedHouseCode,
                student.SelfReportedFloorCode,
                cancellationToken);

            if (!await IsActorInScopeAsync(actor, actorRole, mapping, cancellationToken))
            {
                continue;
            }

            items.Add(new PendingHousingConfirmationDto(
                student.Id,
                student.DisplayName,
                student.Email,
                new SelfReportedHousingDto(
                    student.SelfReportedHouseCode,
                    student.SelfReportedFloorCode,
                    student.SelfReportedRoomCode,
                    student.SelfReportedBedLocationCode),
                student.UpdatedAt,
                mapping.Status,
                mapping.Candidates));
        }

        return HousingConfirmationResult<PendingHousingConfirmationListResponse>.Ok(
            new PendingHousingConfirmationListResponse(items));
    }

    public async Task<HousingConfirmationResult<HousingConfirmationActionResponse>> ConfirmAsync(
        Guid actorUserId, UserRole actorRole, Guid targetUserId, ConfirmHousingRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await dbContext.ExecuteSerializableAsync(
                () => ConfirmCoreAsync(actorUserId, actorRole, targetUserId, request, cancellationToken), cancellationToken);
        }
        catch (MutationConflictException)
        {
            return FailAction("PENDING_STALE", "Concurrent change. Refresh and retry.");
        }
    }

    private async Task<HousingConfirmationResult<HousingConfirmationActionResponse>> ConfirmCoreAsync(
        Guid actorUserId, UserRole actorRole, Guid targetUserId, ConfirmHousingRequest request,
        CancellationToken cancellationToken)
    {
        var actor = await dbContext.Users
            .FirstOrDefaultAsync(user => user.Id == actorUserId && user.IsActive, cancellationToken);
        if (actor is null)
        {
            return FailAction("ACTOR_INACTIVE", "Current user is inactive.");
        }

        if (!await CanConfirmGenerallyAsync(actor, actorRole, cancellationToken))
        {
            return FailAction("CONFIRMATION_FORBIDDEN", "You are not permitted to confirm housing.");
        }

        var student = await dbContext.Users
            .FirstOrDefaultAsync(user => user.Id == targetUserId, cancellationToken);
        if (student is null || student.Role != UserRole.Student || !student.IsActive)
        {
            return FailAction("TARGET_NOT_FOUND", "Pending student was not found.");
        }

        if (student.UpdatedAt != request.ExpectedUpdatedAt)
        {
            return FailAction("PENDING_STALE", "The pending self-report changed. Refresh and try again.");
        }

        if (!housingCatalog.TryValidateSelection(
                student.ClassStanding?.ToString(),
                student.SelfReportedHouseCode,
                student.SelfReportedFloorCode,
                student.SelfReportedRoomCode,
                student.SelfReportedBedLocationCode,
                out var validationCode,
                out var validationMessage))
        {
            return FailAction(validationCode ?? "HOUSING_SELECTION_INVALID", validationMessage ?? "Invalid catalog selection.");
        }

        var mapping = await mappingService.ResolveAsync(
            student.SelfReportedHouseCode,
            student.SelfReportedFloorCode,
            cancellationToken);

        if (mapping.Status == CatalogSectionMappingService.Unconfigured ||
            mapping.Status == CatalogSectionMappingService.Incomplete)
        {
            return FailAction(
                "SECTION_MAPPING_UNCONFIGURED",
                "Catalog-to-section mapping is not configured for this self-report. Choose a configured placement or update hall catalog codes.");
        }

        Guid sectionId;
        if (mapping.Status == CatalogSectionMappingService.Mapped)
        {
            sectionId = mapping.Candidates[0].SectionId;
            if (request.SectionId is not null && request.SectionId != sectionId)
            {
                return FailAction("SECTION_MISMATCH", "Provided section does not match the unique catalog mapping.");
            }
        }
        else
        {
            if (request.SectionId is null)
            {
                return FailAction(
                    "SECTION_MAPPING_AMBIGUOUS",
                    "Multiple sections match this catalog location. Provide an explicit sectionId.");
            }

            if (mapping.Candidates.All(option => option.SectionId != request.SectionId))
            {
                return FailAction("SECTION_NOT_CANDIDATE", "sectionId is not a valid candidate for this catalog location.");
            }

            sectionId = request.SectionId.Value;
        }

        // Re-check actor scope against the resolved target section/hall (not the student's current placement).
        var section = await dbContext.Sections
            .AsNoTracking()
            .Include(item => item.ResidenceHall)
            .FirstOrDefaultAsync(item => item.Id == sectionId && item.IsActive && item.ResidenceHall.IsActive, cancellationToken);
        if (section is null)
        {
            return FailAction("PLACEMENT_INVALID", "Resolved section is not active.");
        }

        var scopedMapping = new CatalogSectionMappingResult(
            CatalogSectionMappingService.Mapped,
            [new StudentAccountPlacementOption(
                section.Id,
                section.Name,
                section.Floor,
                section.ResidenceHallId,
                section.ResidenceHall.Name,
                section.ResidenceHall.Campus)],
            section.ResidenceHallId,
            section.ResidenceHall.Name);

        if (!await IsActorInScopeAsync(actor, actorRole, scopedMapping, cancellationToken))
        {
            return FailAction("CONFIRMATION_OUT_OF_SCOPE", "You are not assigned to the pending target section or hall.");
        }

        var now = timeProvider.GetUtcNow();
        var existingActive = await dbContext.HousingAssignments
            .Where(assignment => assignment.UserId == student.Id && assignment.Status == AssignmentStatus.Active)
            .ToListAsync(cancellationToken);

        // A replay is only the same approved report, not merely the same section.
        if (existingActive.Count == 1 && existingActive[0].SectionId == sectionId &&
            MatchesReport(existingActive[0], student) && existingActive[0].StartsAt <= now &&
            (existingActive[0].EndsAt == null || existingActive[0].EndsAt > now))
        {
            return HousingConfirmationResult<HousingConfirmationActionResponse>.Ok(
                new HousingConfirmationActionResponse(student.Id, "confirm", section.Id,
                    section.Name, section.ResidenceHallId, section.ResidenceHall.Name));
        }

        // A previously consumed report cannot restore an ended/expired approval or
        // overwrite a later operator placement. Only the active replay above is safe.
        if (await dbContext.HousingAssignments.AnyAsync(
                assignment => assignment.UserId == student.Id &&
                              assignment.ApprovedReportVersion == student.UpdatedAt,
                cancellationToken))
        {
            return FailAction("PENDING_STALE", "This report was already approved. Submit a new housing report for review.");
        }

        foreach (var assignment in existingActive)
        {
            assignment.Status = AssignmentStatus.Ended;
            assignment.EndsAt = now;
        }

        dbContext.AddHousingAssignment(new HousingAssignment
        {
            Id = Guid.NewGuid(),
            UserId = student.Id,
            SectionId = sectionId,
            ApprovedReportVersion = student.UpdatedAt,
            ApprovedHouseCode = student.SelfReportedHouseCode,
            ApprovedFloorCode = student.SelfReportedFloorCode,
            ApprovedRoomCode = student.SelfReportedRoomCode,
            ApprovedBedLocationCode = student.SelfReportedBedLocationCode,
            ApprovedClassStanding = student.ClassStanding?.ToString(),
            ApprovedByUserId = actorUserId,
            StartsAt = now,
            Status = AssignmentStatus.Active
        });

        var oldHouse = student.SelfReportedHouseCode;
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditService.LogAsync(
            actorUserId,
            "housing.confirmation_confirmed",
            "User",
            student.Id.ToString(),
            AuditResult.Success,
            new
            {
                ActorUserId = actorUserId,
                TargetUserId = student.Id,
                OldSelfReportedHouseCode = oldHouse,
                NewSectionId = sectionId,
                NewResidenceHallId = section.ResidenceHallId
            },
            cancellationToken);

        return HousingConfirmationResult<HousingConfirmationActionResponse>.Ok(
            new HousingConfirmationActionResponse(
                student.Id,
                "confirm",
                section.Id,
                section.Name,
                section.ResidenceHallId,
                section.ResidenceHall.Name));
    }

    public async Task<HousingConfirmationResult<HousingConfirmationActionResponse>> RejectAsync(
        Guid actorUserId, UserRole actorRole, Guid targetUserId, RejectHousingRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await dbContext.ExecuteSerializableAsync(
                () => RejectCoreAsync(actorUserId, actorRole, targetUserId, request, cancellationToken), cancellationToken);
        }
        catch (MutationConflictException)
        {
            return FailAction("PENDING_STALE", "Concurrent change. Refresh and retry.");
        }
    }

    private async Task<HousingConfirmationResult<HousingConfirmationActionResponse>> RejectCoreAsync(
        Guid actorUserId, UserRole actorRole, Guid targetUserId, RejectHousingRequest request,
        CancellationToken cancellationToken)
    {
        var actor = await dbContext.Users
            .FirstOrDefaultAsync(user => user.Id == actorUserId && user.IsActive, cancellationToken);
        if (actor is null)
        {
            return FailAction("ACTOR_INACTIVE", "Current user is inactive.");
        }

        if (!await CanConfirmGenerallyAsync(actor, actorRole, cancellationToken))
        {
            return FailAction("CONFIRMATION_FORBIDDEN", "You are not permitted to reject housing.");
        }

        var student = await dbContext.Users
            .FirstOrDefaultAsync(user => user.Id == targetUserId, cancellationToken);
        if (student is null || student.Role != UserRole.Student || !student.IsActive)
        {
            return FailAction("TARGET_NOT_FOUND", "Pending student was not found.");
        }

        if (student.UpdatedAt != request.ExpectedUpdatedAt)
        {
            return FailAction("PENDING_STALE", "The pending self-report changed. Refresh and try again.");
        }

        var mapping = await mappingService.ResolveAsync(
            student.SelfReportedHouseCode,
            student.SelfReportedFloorCode,
            cancellationToken);
        if (!await IsActorInScopeAsync(actor, actorRole, mapping, cancellationToken))
        {
            return FailAction("CONFIRMATION_OUT_OF_SCOPE", "You are not assigned to the pending target section or hall.");
        }

        var old = new
        {
            student.SelfReportedHouseCode,
            student.SelfReportedFloorCode,
            student.SelfReportedRoomCode,
            student.SelfReportedBedLocationCode
        };

        student.SelfReportedHouseCode = null;
        student.SelfReportedFloorCode = null;
        student.SelfReportedRoomCode = null;
        student.SelfReportedBedLocationCode = null;
        student.UpdatedAt = timeProvider.GetUtcNow();
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditService.LogAsync(
            actorUserId,
            "housing.confirmation_rejected",
            "User",
            student.Id.ToString(),
            AuditResult.Success,
            new { ActorUserId = actorUserId, TargetUserId = student.Id, Old = old },
            cancellationToken);

        return HousingConfirmationResult<HousingConfirmationActionResponse>.Ok(
            new HousingConfirmationActionResponse(student.Id, "reject", null, null, null, null));
    }

    private async Task<bool> CanConfirmGenerallyAsync(User actor, UserRole actorRole, CancellationToken cancellationToken)
    {
        // Revalidate DB role/owner rather than trusting JWT alone for owner path.
        if (actor.IsOwner && actor.IsActive && _options.AllowOwner)
        {
            return true;
        }

        if (actorRole == UserRole.RA && actor.Role == UserRole.RA && _options.AllowRa)
        {
            return true;
        }

        if (actorRole == UserRole.RD && actor.Role == UserRole.RD && _options.AllowRd)
        {
            return true;
        }

        await Task.CompletedTask;
        return false;
    }

    private async Task<bool> IsActorInScopeAsync(
        User actor,
        UserRole actorRole,
        CatalogSectionMappingResult mapping,
        CancellationToken cancellationToken)
    {
        if (actor.IsOwner && _options.AllowOwner)
        {
            return true;
        }

        if (mapping.ResidenceHallId is null && mapping.Candidates.Count == 0)
        {
            // Unconfigured mappings: owner already handled; staff cannot invent scope.
            return false;
        }

        if (actor.Role == UserRole.RA && actorRole == UserRole.RA && _options.AllowRa)
        {
            foreach (var candidate in mapping.Candidates)
            {
                if (await assignmentAuthorization.HasActiveRaSectionAssignmentAsync(
                        actor.Id,
                        candidate.SectionId,
                        cancellationToken))
                {
                    return true;
                }
            }

            return false;
        }

        if (actor.Role == UserRole.RD && actorRole == UserRole.RD && _options.AllowRd)
        {
            var hallId = mapping.ResidenceHallId ?? mapping.Candidates.FirstOrDefault()?.ResidenceHallId;
            if (hallId is null)
            {
                return false;
            }

            return await assignmentAuthorization.HasActiveRdResidenceHallAccessAsync(
                actor.Id,
                hallId.Value,
                cancellationToken);
        }

        return false;
    }

    private static bool MatchesReport(HousingAssignment assignment, User student) =>
        assignment.ApprovedReportVersion == student.UpdatedAt &&
        assignment.ApprovedHouseCode == student.SelfReportedHouseCode &&
        assignment.ApprovedFloorCode == student.SelfReportedFloorCode &&
        assignment.ApprovedRoomCode == student.SelfReportedRoomCode &&
        assignment.ApprovedBedLocationCode == student.SelfReportedBedLocationCode &&
        assignment.ApprovedClassStanding == student.ClassStanding?.ToString();

    private static HousingConfirmationResult<HousingConfirmationActionResponse> FailAction(string code, string message) =>
        HousingConfirmationResult<HousingConfirmationActionResponse>.Fail(code, message);
}
