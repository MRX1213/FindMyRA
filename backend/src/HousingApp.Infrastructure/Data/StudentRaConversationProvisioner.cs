using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Infrastructure.Data;

internal static class StudentRaConversationProvisioner
{
    public static bool Stage(HousingDbContext context, DateTimeOffset now)
    {
        var assignments = DesiredAssignmentsQuery(context, now).ToList();
        var conversations = DirectConversationsQuery(context).ToList();
        return Reconcile(context, assignments, conversations, now);
    }

    public static async Task<bool> StageAsync(
        HousingDbContext context,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var assignments = await DesiredAssignmentsQuery(context, now).ToListAsync(cancellationToken);
        var conversations = await DirectConversationsQuery(context).ToListAsync(cancellationToken);
        return Reconcile(context, assignments, conversations, now);
    }

    private static IQueryable<StudentRaAssignment> DesiredAssignmentsQuery(
        HousingDbContext context,
        DateTimeOffset now) =>
        from housing in context.HousingAssignmentsSet.AsNoTracking()
        join student in context.UsersSet.AsNoTracking() on housing.UserId equals student.Id
        join staff in context.StaffAssignmentsSet.AsNoTracking() on housing.SectionId equals staff.SectionId
        join ra in context.UsersSet.AsNoTracking() on staff.UserId equals ra.Id
        where student.IsActive && student.Role == UserRole.Student &&
              ra.IsActive && ra.Role == UserRole.RA &&
              housing.Status == AssignmentStatus.Active && housing.StartsAt <= now &&
              (housing.EndsAt == null || housing.EndsAt > now) &&
              staff.Status == AssignmentStatus.Active && staff.StartsAt <= now &&
              (staff.EndsAt == null || staff.EndsAt > now)
        select new StudentRaAssignment(
            student.Id,
            ra.Id,
            housing.SectionId,
            housing.StartsAt,
            staff.StartsAt);

    private static IQueryable<Conversation> DirectConversationsQuery(HousingDbContext context) =>
        context.ConversationsSet
            .Include(conversation => conversation.Members)
            .ThenInclude(member => member.User)
            .Where(conversation => conversation.Type == ConversationType.Direct);

    private static bool Reconcile(
        HousingDbContext context,
        IReadOnlyCollection<StudentRaAssignment> assignments,
        IReadOnlyCollection<Conversation> conversations,
        DateTimeOffset now)
    {
        var desiredAssignments = assignments
            .GroupBy(assignment => assignment.StudentId)
            .SelectMany(group =>
            {
                var currentHousing = group
                    .OrderByDescending(assignment => assignment.StudentAssignmentStartsAt)
                    .ThenBy(assignment => assignment.SectionId)
                    .First();
                return group
                    .Where(assignment =>
                        assignment.SectionId == currentHousing.SectionId &&
                        assignment.StudentAssignmentStartsAt == currentHousing.StudentAssignmentStartsAt)
                    .GroupBy(assignment => assignment.RaId)
                    .Select(raGroup => raGroup
                        .OrderByDescending(assignment => assignment.RaAssignmentStartsAt)
                        .First());
            })
            .ToList();
        var desiredPairs = desiredAssignments.ToDictionary(
            assignment => (assignment.StudentId, assignment.RaId));
        var changed = false;

        foreach (var conversation in conversations)
        {
            var pair = DirectPair(conversation);
            if (pair is null)
            {
                continue;
            }

            if (conversation.DirectStudentId != pair.Value.StudentId || conversation.DirectRaId != pair.Value.RaId)
            {
                conversation.DirectStudentId = pair.Value.StudentId;
                conversation.DirectRaId = pair.Value.RaId;
                changed = true;
            }

            var shouldBeActive = desiredPairs.TryGetValue(
                (pair.Value.StudentId, pair.Value.RaId),
                out var desired);
            if (conversation.IsActive != shouldBeActive)
            {
                conversation.IsActive = shouldBeActive;
                changed = true;
            }

            if (shouldBeActive && conversation.SectionId != desired!.SectionId)
            {
                conversation.SectionId = desired.SectionId;
                changed = true;
            }
        }

        foreach (var desired in desiredAssignments)
        {
            var conversation = conversations.FirstOrDefault(item =>
            {
                var pair = DirectPair(item);
                return pair is not null && pair.Value.StudentId == desired.StudentId &&
                       pair.Value.RaId == desired.RaId;
            });

            if (conversation is null)
            {
                context.ConversationsSet.Add(new Conversation
                {
                    Id = Guid.NewGuid(),
                    Type = ConversationType.Direct,
                    SectionId = desired.SectionId,
                    DirectStudentId = desired.StudentId,
                    DirectRaId = desired.RaId,
                    Title = null,
                    CreatedByUserId = null,
                    CreatedAt = now,
                    IsActive = true,
                    Members =
                    [
                        new ConversationMember
                        {
                            UserId = desired.StudentId,
                            JoinedAt = now,
                            IsModerator = false
                        },
                        new ConversationMember
                        {
                            UserId = desired.RaId,
                            JoinedAt = now,
                            IsModerator = true
                        }
                    ]
                });
                changed = true;
                continue;
            }

            if (!conversation.IsActive)
            {
                conversation.IsActive = true;
                changed = true;
            }

            foreach (var member in conversation.Members.Where(member =>
                         member.UserId == desired.StudentId || member.UserId == desired.RaId))
            {
                if (member.LeftAt is null)
                {
                    continue;
                }

                member.LeftAt = null;
                member.JoinedAt = now;
                changed = true;
            }
        }

        return changed;
    }

    private static (Guid StudentId, Guid RaId)? DirectPair(Conversation conversation)
    {
        if (conversation.DirectStudentId is { } managedStudentId && conversation.DirectRaId is { } managedRaId)
        {
            return (managedStudentId, managedRaId);
        }

        var activeMembers = conversation.Members.Where(member => member.LeftAt is null).ToList();
        if (activeMembers.Count != 2)
        {
            return null;
        }

        var student = activeMembers.SingleOrDefault(member => member.User.Role == UserRole.Student);
        var ra = activeMembers.SingleOrDefault(member => member.User.Role == UserRole.RA);
        return student is null || ra is null ? null : (student.UserId, ra.UserId);
    }

    private sealed record StudentRaAssignment(
        Guid StudentId,
        Guid RaId,
        Guid SectionId,
        DateTimeOffset StudentAssignmentStartsAt,
        DateTimeOffset RaAssignmentStartsAt);
}
