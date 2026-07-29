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

    public Task<bool> HasActiveStudentAssignmentAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken = default) =>
        _dbContext.HousingAssignmentsSet.AnyAsync(
            a => a.UserId == userId && a.SectionId == sectionId && a.Status == AssignmentStatus.Active && IsCurrentlyActive(a.StartsAt, a.EndsAt),
            cancellationToken);

    public Task<bool> HasActiveRaSectionAssignmentAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken = default) =>
        _dbContext.StaffAssignmentsSet.AnyAsync(
            a => a.UserId == userId && a.SectionId == sectionId && a.Status == AssignmentStatus.Active && IsCurrentlyActive(a.StartsAt, a.EndsAt),
            cancellationToken);

    public Task<bool> HasActiveRdResidenceHallAccessAsync(Guid userId, Guid residenceHallId, CancellationToken cancellationToken = default) =>
        _dbContext.StaffAssignmentsSet.AnyAsync(
            a => a.UserId == userId && a.ResidenceHallId == residenceHallId && a.Status == AssignmentStatus.Active && IsCurrentlyActive(a.StartsAt, a.EndsAt),
            cancellationToken);

    public async Task<bool> CanAccessSectionAsync(Guid userId, UserRole role, Guid sectionId, CancellationToken cancellationToken = default)
    {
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
        if (role == UserRole.HousingAdmin)
        {
            return true;
        }

        var isMember = await _dbContext.ConversationMembersSet.AnyAsync(
            m => m.ConversationId == conversationId && m.UserId == userId && m.LeftAt == null,
            cancellationToken);

        if (isMember)
        {
            return true;
        }

        var conversation = await _dbContext.ConversationsSet
            .AsNoTracking()
            .Select(c => new { c.Id, c.SectionId, c.Type })
            .FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);

        if (conversation?.SectionId is null)
        {
            return false;
        }

        return await CanAccessSectionAsync(userId, role, conversation.SectionId.Value, cancellationToken);
    }

    public Task<Guid?> GetActiveStudentSectionIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        _dbContext.HousingAssignmentsSet
            .Where(a => a.UserId == userId && a.Status == AssignmentStatus.Active && IsCurrentlyActive(a.StartsAt, a.EndsAt))
            .OrderByDescending(a => a.StartsAt)
            .Select(a => (Guid?)a.SectionId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetActiveRaSectionIdsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.StaffAssignmentsSet
            .Where(a => a.UserId == userId && a.SectionId != null && a.Status == AssignmentStatus.Active && IsCurrentlyActive(a.StartsAt, a.EndsAt))
            .Select(a => a.SectionId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetActiveRdResidenceHallIdsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.StaffAssignmentsSet
            .Where(a => a.UserId == userId && a.Status == AssignmentStatus.Active && IsCurrentlyActive(a.StartsAt, a.EndsAt))
            .Select(a => a.ResidenceHallId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    private Task<bool> HasRdSectionAccessAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken)
    {
        return _dbContext.SectionsSet
            .Where(s => s.Id == sectionId)
            .Join(
                _dbContext.StaffAssignmentsSet.Where(a => a.UserId == userId && a.Status == AssignmentStatus.Active && IsCurrentlyActive(a.StartsAt, a.EndsAt)),
                section => section.ResidenceHallId,
                assignment => assignment.ResidenceHallId,
                (_, _) => true)
            .AnyAsync(cancellationToken);
    }

    private static bool IsCurrentlyActive(DateTimeOffset startsAt, DateTimeOffset? endsAt)
    {
        var now = DateTimeOffset.UtcNow;
        return startsAt <= now && (endsAt is null || endsAt > now);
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
