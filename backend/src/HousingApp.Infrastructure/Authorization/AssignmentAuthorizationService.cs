using System.Text.Json;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Infrastructure.Authorization;

public class AssignmentAuthorizationService : IAssignmentAuthorizationService
{
    private readonly HousingDbContext _dbContext;

    public AssignmentAuthorizationService(HousingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> HasActiveStudentAssignmentAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken = default)
    {
        if (!await HasCurrentIdentityAsync(userId, UserRole.Student, cancellationToken))
            return false;
        var now = DateTimeOffset.UtcNow;
        return await _dbContext.HousingAssignmentsSet.AnyAsync(
            a => a.UserId == userId && a.SectionId == sectionId && a.Status == AssignmentStatus.Active &&
                 a.StartsAt <= now && (a.EndsAt == null || a.EndsAt > now),
            cancellationToken);
    }

    public async Task<bool> HasActiveRaSectionAssignmentAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken = default)
    {
        if (!await HasCurrentIdentityAsync(userId, UserRole.RA, cancellationToken))
            return false;
        var now = DateTimeOffset.UtcNow;
        return await _dbContext.StaffAssignmentsSet.AnyAsync(
            a => a.UserId == userId && a.SectionId == sectionId && a.Status == AssignmentStatus.Active &&
                 a.StartsAt <= now && (a.EndsAt == null || a.EndsAt > now),
            cancellationToken);
    }

    public async Task<bool> HasActiveRdResidenceHallAccessAsync(Guid userId, Guid residenceHallId, CancellationToken cancellationToken = default)
    {
        if (!await HasCurrentIdentityAsync(userId, UserRole.RD, cancellationToken))
            return false;
        var now = DateTimeOffset.UtcNow;
        return await _dbContext.StaffAssignmentsSet.AnyAsync(
            a => a.UserId == userId && a.ResidenceHallId == residenceHallId && a.Status == AssignmentStatus.Active &&
                 a.StartsAt <= now && (a.EndsAt == null || a.EndsAt > now),
            cancellationToken);
    }

    public async Task<bool> CanAccessSectionAsync(Guid userId, UserRole role, Guid sectionId, CancellationToken cancellationToken = default)
    {
        if (!await HasCurrentIdentityAsync(userId, role, cancellationToken))
            return false;
        return role switch
        {
            UserRole.HousingAdmin => true,
            UserRole.Student => await HasActiveStudentAssignmentAsync(userId, sectionId, cancellationToken),
            UserRole.RA => await HasActiveRaSectionAssignmentAsync(userId, sectionId, cancellationToken),
            UserRole.RD => await HasRdSectionAccessAsync(userId, sectionId, cancellationToken),
            _ => false
        };
    }

    public async Task<bool> CanAccessSupplyRequestAsync(Guid userId, UserRole role, Guid supplyRequestId, CancellationToken cancellationToken = default)
    {
        if (!await HasCurrentIdentityAsync(userId, role, cancellationToken))
            return false;
        var request = await _dbContext.SupplyRequestsSet
            .AsNoTracking()
            .Select(r => new { r.Id, r.StudentId, r.SectionId })
            .FirstOrDefaultAsync(r => r.Id == supplyRequestId, cancellationToken);

        if (request is null)
        {
            return false;
        }

        return role switch
        {
            UserRole.HousingAdmin => true,
            UserRole.Student => request.StudentId == userId,
            UserRole.RA => await HasActiveRaSectionAssignmentAsync(userId, request.SectionId, cancellationToken),
            UserRole.RD => await HasRdSectionAccessAsync(userId, request.SectionId, cancellationToken),
            _ => false
        };
    }

    public async Task<bool> CanAccessConversationAsync(Guid userId, UserRole role, Guid conversationId, CancellationToken cancellationToken = default)
    {
        if (!await HasCurrentIdentityAsync(userId, role, cancellationToken))
            return false;
        var conversation = await _dbContext.ConversationsSet
            .AsNoTracking()
            .Where(c => c.Id == conversationId && c.IsActive)
            .Select(c => new { c.SectionId, c.Type })
            .FirstOrDefaultAsync(cancellationToken);
        if (conversation is null)
        {
            return false;
        }

        var isMember = await _dbContext.ConversationMembersSet.AnyAsync(
            m => m.ConversationId == conversationId && m.UserId == userId && m.LeftAt == null,
            cancellationToken);
        if (conversation.Type != ConversationType.SectionGroup)
        {
            return isMember;
        }

        if (role == UserRole.HousingAdmin)
        {
            return true;
        }

        if (conversation.SectionId is not { } sectionId)
        {
            return false;
        }

        return role switch
        {
            UserRole.RD => await CanAccessSectionAsync(userId, role, sectionId, cancellationToken),
            UserRole.Student or UserRole.RA => isMember &&
                await CanAccessSectionAsync(userId, role, sectionId, cancellationToken),
            _ => false
        };
    }

    public async Task<Guid?> GetActiveStudentSectionIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!await HasCurrentIdentityAsync(userId, UserRole.Student, cancellationToken))
            return null;
        var now = DateTimeOffset.UtcNow;
        return await _dbContext.HousingAssignmentsSet
            .Where(a => a.UserId == userId && a.Status == AssignmentStatus.Active &&
                        a.StartsAt <= now && (a.EndsAt == null || a.EndsAt > now))
            .OrderByDescending(a => a.StartsAt)
            .Select(a => (Guid?)a.SectionId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetActiveRaSectionIdsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!await HasCurrentIdentityAsync(userId, UserRole.RA, cancellationToken))
            return [];
        var now = DateTimeOffset.UtcNow;
        return await _dbContext.StaffAssignmentsSet
            .Where(a => a.UserId == userId && a.SectionId != null && a.Status == AssignmentStatus.Active &&
                        a.StartsAt <= now && (a.EndsAt == null || a.EndsAt > now))
            .Select(a => a.SectionId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetActiveRdResidenceHallIdsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!await HasCurrentIdentityAsync(userId, UserRole.RD, cancellationToken))
            return [];
        var now = DateTimeOffset.UtcNow;
        return await _dbContext.StaffAssignmentsSet
            .Where(a => a.UserId == userId && a.Status == AssignmentStatus.Active &&
                        a.StartsAt <= now && (a.EndsAt == null || a.EndsAt > now))
            .Select(a => a.ResidenceHallId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    private Task<bool> HasCurrentIdentityAsync(Guid userId, UserRole role, CancellationToken cancellationToken) =>
        _dbContext.UsersSet.AsNoTracking().AnyAsync(
            u => u.Id == userId && u.IsActive && u.Role == role, cancellationToken);

    private Task<bool> HasRdSectionAccessAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        return _dbContext.SectionsSet
            .Where(s => s.Id == sectionId)
            .Join(
                _dbContext.StaffAssignmentsSet.Where(a =>
                    a.UserId == userId && a.Status == AssignmentStatus.Active &&
                    a.StartsAt <= now && (a.EndsAt == null || a.EndsAt > now)),
                section => section.ResidenceHallId,
                assignment => assignment.ResidenceHallId,
                (_, _) => true)
            .AnyAsync(cancellationToken);
    }

}

public class AuditService : IAuditService
{
    private readonly HousingDbContext _dbContext;

    public AuditService(HousingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task LogAsync(
        Guid? actorUserId,
        string action,
        string resourceType,
        string? resourceId,
        AuditResult result,
        object? metadata = null,
        CancellationToken cancellationToken = default)
    {
        var auditEvent = new AuditEvent
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = action,
            ResourceType = resourceType,
            ResourceId = resourceId,
            Result = result,
            Timestamp = DateTimeOffset.UtcNow,
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata)
        };

        _dbContext.AuditEvents.Add(auditEvent);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
