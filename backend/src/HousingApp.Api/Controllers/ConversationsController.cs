using HousingApp.Api.Extensions;
using HousingApp.Api.Messaging;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/conversations")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public class ConversationsController(
    HousingDbContext dbContext,
    ICurrentUserService currentUserService,
    IAssignmentAuthorizationService assignmentAuthorizationService,
    INotificationDispatchService notificationDispatchService,
    IChatChangePublisher chatChangePublisher) : ControllerBase
{
    [HttpGet("section-group-options")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    public async Task<IActionResult> GetSectionGroupOptions(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId || currentUserService.Role is not { } role)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var now = DateTimeOffset.UtcNow;
        var sectionsQuery = dbContext.SectionsSet
            .AsNoTracking()
            .Where(section => section.IsActive);
        sectionsQuery = role switch
        {
            UserRole.HousingAdmin => sectionsQuery,
            UserRole.RA => sectionsQuery.Where(section => dbContext.StaffAssignmentsSet.Any(assignment =>
                assignment.UserId == userId && assignment.SectionId == section.Id &&
                assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                (assignment.EndsAt == null || assignment.EndsAt > now))),
            UserRole.RD => sectionsQuery.Where(section => dbContext.StaffAssignmentsSet.Any(assignment =>
                assignment.UserId == userId && assignment.ResidenceHallId == section.ResidenceHallId &&
                assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                (assignment.EndsAt == null || assignment.EndsAt > now))),
            _ => sectionsQuery.Where(_ => false)
        };

        var sections = await sectionsQuery
            .OrderBy(section => section.ResidenceHall.Name)
            .ThenBy(section => section.Name)
            .Select(section => new
            {
                section.Id,
                section.Name,
                section.ResidenceHallId,
                ResidenceHallName = section.ResidenceHall.Name
            })
            .ToListAsync(cancellationToken);
        var activeGroupCount = await dbContext.ConversationsSet.CountAsync(conversation =>
            conversation.IsActive && conversation.Type == ConversationType.SectionGroup &&
            conversation.CreatedByUserId == userId,
            cancellationToken);
        var groupLimit = role == UserRole.RA ? 1 : (int?)null;

        return Ok(new
        {
            CanCreateGroup = sections.Count > 0 && (groupLimit is null || activeGroupCount < groupLimit),
            ActiveGroupCount = activeGroupCount,
            GroupLimit = groupLimit,
            Sections = sections
        });
    }

    [HttpPost("section-groups")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    public async Task<IActionResult> CreateSectionGroup(CreateSectionGroupRequest request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId || currentUserService.Role is not { } role)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var sectionExists = await dbContext.SectionsSet.AnyAsync(
            section => section.Id == request.SectionId && section.IsActive,
            cancellationToken);
        if (!sectionExists)
        {
            return ControllerExtensions.NotFoundError("SECTION_NOT_FOUND", "Active section was not found.", HttpContext);
        }

        if (!await CanCreateGroup(userId, role, request.SectionId, cancellationToken))
        {
            return ControllerExtensions.ForbiddenError("GROUP_MANAGEMENT_FORBIDDEN", "You cannot create a group in this section.", HttpContext);
        }

        if (role == UserRole.RA && await dbContext.ConversationsSet.AnyAsync(
                conversation => conversation.IsActive &&
                    conversation.Type == ConversationType.SectionGroup &&
                    conversation.CreatedByUserId == userId,
                cancellationToken))
        {
            return ControllerExtensions.ConflictError(
                "RA_GROUP_LIMIT_REACHED",
                "RAs may create only one active section group.",
                HttpContext);
        }

        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > 200)
        {
            return ControllerExtensions.BadRequestError("INVALID_GROUP_TITLE", "Group title must contain 1 to 200 characters.", HttpContext);
        }

        var now = DateTimeOffset.UtcNow;
        var assignedStudentIds = await dbContext.UsersSet
            .Where(user => user.IsActive && user.Role == UserRole.Student)
            .Where(user => dbContext.HousingAssignmentsSet.Any(assignment =>
                assignment.UserId == user.Id && assignment.SectionId == request.SectionId &&
                assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                (assignment.EndsAt == null || assignment.EndsAt > now)))
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);
        var conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            Type = ConversationType.SectionGroup,
            SectionId = request.SectionId,
            Title = title,
            CreatedByUserId = userId,
            LimitedRaCreatorUserId = role == UserRole.RA ? userId : null,
            CreatedAt = now,
            IsActive = true,
            Members =
            [
                new ConversationMember
                {
                    UserId = userId,
                    JoinedAt = now,
                    IsModerator = true
                },
                ..assignedStudentIds.Select(studentId => new ConversationMember
                {
                    UserId = studentId,
                    JoinedAt = now,
                    IsModerator = false
                })
            ]
        };
        dbContext.ConversationsSet.Add(conversation);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            role == UserRole.RA &&
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_conversations_LimitedRaCreatorUserId"
            })
        {
            return ControllerExtensions.ConflictError(
                "RA_GROUP_LIMIT_REACHED",
                "RAs may create only one active section group.",
                HttpContext);
        }

        return Created($"/api/v1/conversations/{conversation.Id}", new
        {
            conversation.Id,
            Type = conversation.Type.ToString(),
            conversation.SectionId,
            conversation.Title,
            conversation.CreatedByUserId,
            conversation.CreatedAt,
            CanManageMembers = true,
            IsModerator = true
        });
    }

    [HttpGet("ra-collaboration-options")]
    [Authorize(Roles = nameof(UserRole.RA))]
    public async Task<IActionResult> GetRaCollaborationOptions(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId || currentUserService.Role != UserRole.RA)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var now = DateTimeOffset.UtcNow;
        var halls = await dbContext.ResidenceHalls
            .AsNoTracking()
            .Where(hall => hall.IsActive && dbContext.StaffAssignmentsSet.Any(assignment =>
                assignment.UserId == userId && assignment.ResidenceHallId == hall.Id && assignment.SectionId != null &&
                assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                (assignment.EndsAt == null || assignment.EndsAt > now)))
            .OrderBy(hall => hall.Name)
            .Select(hall => new
            {
                hall.Id,
                hall.Name,
                EligibleRas = dbContext.UsersSet
                    .Where(user => user.Id != userId && user.IsActive && user.Role == UserRole.RA &&
                        dbContext.StaffAssignmentsSet.Any(assignment => assignment.UserId == user.Id &&
                            assignment.ResidenceHallId == hall.Id && assignment.SectionId != null &&
                            assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                            (assignment.EndsAt == null || assignment.EndsAt > now)))
                    .OrderBy(user => user.DisplayName)
                    .Select(user => new { user.Id, user.DisplayName })
                    .ToList()
            })
            .ToListAsync(cancellationToken);
        var directTargets = await dbContext.UsersSet
            .AsNoTracking()
            .Where(user => user.Id != userId && user.IsActive && user.Role == UserRole.RA &&
                dbContext.StaffAssignmentsSet.Any(assignment => assignment.UserId == user.Id &&
                    assignment.SectionId != null && assignment.Status == AssignmentStatus.Active &&
                    assignment.StartsAt <= now && (assignment.EndsAt == null || assignment.EndsAt > now)))
            .OrderBy(user => user.DisplayName)
            .Select(user => new { user.Id, user.DisplayName })
            .ToListAsync(cancellationToken);

        return Ok(new { Halls = halls, DirectTargets = directTargets });
    }

    [HttpPost("building-ra-groups")]
    [Authorize(Roles = nameof(UserRole.RA))]
    public async Task<IActionResult> CreateBuildingRaGroup(
        CreateBuildingRaGroupRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId || currentUserService.Role != UserRole.RA)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var now = DateTimeOffset.UtcNow;
        var creatorIsAssigned = await HasActiveRaHallAssignment(userId, request.ResidenceHallId, now, cancellationToken);
        if (!creatorIsAssigned)
        {
            return ControllerExtensions.ForbiddenError(
                "BUILDING_RA_GROUP_FORBIDDEN",
                "You may create an RA group only for your actively assigned building.",
                HttpContext);
        }

        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > 200)
        {
            return ControllerExtensions.BadRequestError("INVALID_GROUP_TITLE", "Group title must contain 1 to 200 characters.", HttpContext);
        }

        var memberIds = request.MemberIds.Distinct().Where(id => id != userId).ToArray();
        var eligibleMemberCount = await dbContext.UsersSet.CountAsync(user =>
            memberIds.Contains(user.Id) && user.IsActive && user.Role == UserRole.RA &&
            dbContext.StaffAssignmentsSet.Any(assignment =>
                assignment.UserId == user.Id && assignment.ResidenceHallId == request.ResidenceHallId &&
                assignment.SectionId != null && assignment.Status == AssignmentStatus.Active &&
                assignment.StartsAt <= now && (assignment.EndsAt == null || assignment.EndsAt > now)),
            cancellationToken);
        if (eligibleMemberCount != memberIds.Length)
        {
            return ControllerExtensions.BadRequestError(
                "BUILDING_RA_MEMBER_INELIGIBLE",
                "Every selected member must be an active RA assigned to this building.",
                HttpContext);
        }

        var conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            Type = ConversationType.BuildingRaGroup,
            ResidenceHallId = request.ResidenceHallId,
            Title = title,
            CreatedByUserId = userId,
            CreatedAt = now,
            IsActive = true,
            Members =
            [
                new ConversationMember { UserId = userId, JoinedAt = now, IsModerator = true },
                ..memberIds.Select(memberId => new ConversationMember
                {
                    UserId = memberId,
                    JoinedAt = now,
                    IsModerator = false
                })
            ]
        };
        dbContext.ConversationsSet.Add(conversation);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Created($"/api/v1/conversations/{conversation.Id}", new
        {
            conversation.Id,
            Type = conversation.Type.ToString(),
            conversation.ResidenceHallId,
            conversation.Title,
            conversation.CreatedByUserId,
            conversation.CreatedAt,
            CanManageMembers = true,
            IsModerator = true
        });
    }

    [HttpPost("ra-directs")]
    [Authorize(Roles = nameof(UserRole.RA))]
    public async Task<IActionResult> CreateRaDirect(CreateRaDirectRequest request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId || currentUserService.Role != UserRole.RA)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        if (request.TargetUserId == userId)
        {
            return ControllerExtensions.BadRequestError("INVALID_RA_DIRECT_TARGET", "Choose another active RA.", HttpContext);
        }

        var now = DateTimeOffset.UtcNow;
        if (!await HasAnyActiveRaAssignment(userId, now, cancellationToken) ||
            !await HasAnyActiveRaAssignment(request.TargetUserId, now, cancellationToken))
        {
            return ControllerExtensions.BadRequestError(
                "RA_DIRECT_TARGET_INELIGIBLE",
                "Both participants must be active RAs with current assignments.",
                HttpContext);
        }

        var firstId = userId.CompareTo(request.TargetUserId) < 0 ? userId : request.TargetUserId;
        var secondId = userId.CompareTo(request.TargetUserId) < 0 ? request.TargetUserId : userId;
        var targetName = await dbContext.UsersSet.Where(user => user.Id == request.TargetUserId)
            .Select(user => user.DisplayName).SingleAsync(cancellationToken);
        var existing = await dbContext.ConversationsSet
            .Include(conversation => conversation.Members)
            .FirstOrDefaultAsync(conversation =>
                conversation.DirectRaOneId == firstId && conversation.DirectRaTwoId == secondId,
                cancellationToken);
        if (existing is not null)
        {
            existing.IsActive = true;
            foreach (var member in existing.Members)
            {
                member.LeftAt = null;
            }
            await dbContext.SaveChangesAsync(cancellationToken);
            return Ok(RaDirectResponse(existing, targetName));
        }

        var conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            Type = ConversationType.RaDirect,
            DirectRaOneId = firstId,
            DirectRaTwoId = secondId,
            CreatedByUserId = userId,
            CreatedAt = now,
            IsActive = true,
            Members =
            [
                new ConversationMember { UserId = firstId, JoinedAt = now },
                new ConversationMember { UserId = secondId, JoinedAt = now }
            ]
        };
        dbContext.ConversationsSet.Add(conversation);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Created($"/api/v1/conversations/{conversation.Id}", RaDirectResponse(conversation, targetName));
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
               {
                   SqlState: PostgresErrorCodes.UniqueViolation,
                   ConstraintName: "IX_conversations_DirectRaOneId_DirectRaTwoId"
               })
        {
            dbContext.ChangeTracker.Clear();
            var concurrent = await dbContext.ConversationsSet.SingleAsync(item =>
                item.DirectRaOneId == firstId && item.DirectRaTwoId == secondId,
                cancellationToken);
            return Ok(RaDirectResponse(concurrent, targetName));
        }
    }

    [HttpGet("{conversationId:guid}/members")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    public async Task<IActionResult> ListMembers(Guid conversationId, CancellationToken cancellationToken)
    {
        var context = await GetManagementContext(conversationId, cancellationToken);
        if (context.Error is not null)
        {
            return context.Error;
        }

        var conversation = context.Conversation!;
        var now = DateTimeOffset.UtcNow;
        var members = await dbContext.ConversationMembersSet
            .AsNoTracking()
            .Where(member => member.ConversationId == conversationId && member.LeftAt == null)
            .OrderByDescending(member => member.IsModerator)
            .ThenBy(member => member.User.DisplayName)
            .Select(member => new
            {
                Id = member.UserId,
                member.User.DisplayName,
                Role = member.User.Role.ToString(),
                member.IsModerator,
                CanRemove = conversation.Type == ConversationType.BuildingRaGroup
                    ? member.UserId != conversation.CreatedByUserId && member.User.Role == UserRole.RA
                    : member.User.Role == UserRole.Student
            })
            .ToListAsync(cancellationToken);
        var eligibleUsersQuery = dbContext.UsersSet
            .AsNoTracking()
            .Where(user => user.IsActive)
            .Where(user => !dbContext.ConversationMembersSet.Any(member =>
                member.ConversationId == conversationId && member.UserId == user.Id && member.LeftAt == null));
        eligibleUsersQuery = conversation.Type == ConversationType.BuildingRaGroup
            ? eligibleUsersQuery.Where(user => user.Role == UserRole.RA &&
                dbContext.StaffAssignmentsSet.Any(assignment => assignment.UserId == user.Id &&
                    assignment.ResidenceHallId == conversation.ResidenceHallId && assignment.SectionId != null &&
                    assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                    (assignment.EndsAt == null || assignment.EndsAt > now)))
            : eligibleUsersQuery.Where(user => user.Role == UserRole.Student &&
                dbContext.HousingAssignmentsSet.Any(assignment =>
                    assignment.UserId == user.Id && assignment.SectionId == conversation.SectionId &&
                    assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                    (assignment.EndsAt == null || assignment.EndsAt > now)));
        var eligibleUsers = await eligibleUsersQuery
            .OrderBy(user => user.DisplayName)
            .Select(user => new
            {
                user.Id,
                user.DisplayName,
                Role = user.Role.ToString()
            })
            .ToListAsync(cancellationToken);

        return Ok(new
        {
            conversation.Id,
            Type = conversation.Type.ToString(),
            conversation.SectionId,
            conversation.ResidenceHallId,
            conversation.Title,
            Members = members,
            EligibleStudents = eligibleUsers
        });
    }

    [HttpPost("{conversationId:guid}/members")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    public async Task<IActionResult> AddMember(Guid conversationId, ChangeMemberRequest request, CancellationToken cancellationToken)
    {
        var context = await GetManagementContext(conversationId, cancellationToken);
        if (context.Error is not null)
        {
            return context.Error;
        }

        var conversation = context.Conversation!;
        var targetUser = await dbContext.UsersSet
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == request.UserId, cancellationToken);
        var actorRole = currentUserService.Role!.Value;
        var targetIsEligible = conversation.Type == ConversationType.BuildingRaGroup
            ? targetUser is { IsActive: true, Role: UserRole.RA } &&
              await HasActiveRaHallAssignment(targetUser.Id, conversation.ResidenceHallId!.Value, DateTimeOffset.UtcNow, cancellationToken)
            : targetUser is not null && targetUser.IsActive &&
              (actorRole != UserRole.RA || targetUser.Role == UserRole.Student) &&
              (actorRole != UserRole.RD || targetUser.Role != UserRole.HousingAdmin) &&
              (actorRole == UserRole.HousingAdmin ||
               await assignmentAuthorizationService.CanAccessSectionAsync(
                   targetUser.Id, targetUser.Role, conversation.SectionId!.Value, cancellationToken));
        if (!targetIsEligible)
        {
            return ControllerExtensions.BadRequestError(
                "GROUP_MEMBER_ASSIGNMENT_REQUIRED",
                "Target user must be active and eligible for the group's scope.",
                HttpContext);
        }

        var membership = await dbContext.ConversationMembersSet.FindAsync(
            [conversationId, request.UserId], cancellationToken);
        if (membership is null)
        {
            dbContext.ConversationMembersSet.Add(new ConversationMember
            {
                ConversationId = conversationId,
                UserId = request.UserId,
                JoinedAt = DateTimeOffset.UtcNow,
                IsModerator = false
            });
        }
        else if (membership.LeftAt is not null)
        {
            membership.JoinedAt = DateTimeOffset.UtcNow;
            membership.LeftAt = null;
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "PK_conversation_members"
            })
        {
            // Concurrent adds of the same member are idempotent.
        }

        return NoContent();
    }

    [HttpDelete("{conversationId:guid}/members/{userId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    public async Task<IActionResult> RemoveMember(Guid conversationId, Guid userId, CancellationToken cancellationToken)
    {
        var context = await GetManagementContext(conversationId, cancellationToken);
        if (context.Error is not null)
        {
            return context.Error;
        }

        var conversation = context.Conversation!;
        var membership = await dbContext.ConversationMembersSet.FirstOrDefaultAsync(member =>
            member.ConversationId == conversationId && member.UserId == userId && member.LeftAt == null,
            cancellationToken);
        if (membership is null)
        {
            return ControllerExtensions.NotFoundError("MEMBERSHIP_NOT_FOUND", "Active membership was not found.", HttpContext);
        }

        var targetRole = await dbContext.UsersSet
            .Where(user => user.Id == userId)
            .Select(user => (UserRole?)user.Role)
            .FirstOrDefaultAsync(cancellationToken);
        var actorRole = currentUserService.Role!.Value;
        if (targetRole is null ||
            (conversation.Type == ConversationType.BuildingRaGroup && userId == conversation.CreatedByUserId) ||
            (conversation.Type == ConversationType.BuildingRaGroup && targetRole != UserRole.RA) ||
            (conversation.Type == ConversationType.SectionGroup && actorRole == UserRole.RA && targetRole != UserRole.Student) ||
            (actorRole == UserRole.RD && targetRole == UserRole.HousingAdmin))
        {
            return ControllerExtensions.BadRequestError(
                "GROUP_MEMBER_ROLE_FORBIDDEN",
                "You cannot manage this user's group membership.",
                HttpContext);
        }

        membership.LeftAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId || currentUserService.Role is not { } role)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var now = DateTimeOffset.UtcNow;
        var conversations = await dbContext.ConversationsSet
            .AsNoTracking()
            .Where(conversation => conversation.IsActive)
            .Where(conversation =>
                conversation.Type != ConversationType.Direct ||
                (conversation.SectionId != null &&
                 conversation.Members.Count(member => member.LeftAt == null) == 2 &&
                 conversation.Members.Any(member =>
                     member.LeftAt == null && member.User.IsActive && member.User.Role == UserRole.Student &&
                     dbContext.HousingAssignmentsSet.Any(assignment =>
                         assignment.UserId == member.UserId && assignment.SectionId == conversation.SectionId &&
                         assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                         (assignment.EndsAt == null || assignment.EndsAt > now))) &&
                 conversation.Members.Any(member =>
                     member.LeftAt == null && member.User.IsActive && member.User.Role == UserRole.RA &&
                     dbContext.StaffAssignmentsSet.Any(assignment =>
                         assignment.UserId == member.UserId && assignment.SectionId == conversation.SectionId &&
                         assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                         (assignment.EndsAt == null || assignment.EndsAt > now)))))
            .Where(conversation => conversation.Type != ConversationType.RaDirect ||
                (conversation.Members.Count(member => member.LeftAt == null) == 2 &&
                 conversation.Members.All(member => member.LeftAt != null ||
                    (member.User.IsActive && member.User.Role == UserRole.RA &&
                     dbContext.StaffAssignmentsSet.Any(assignment => assignment.UserId == member.UserId &&
                        assignment.SectionId != null && assignment.Status == AssignmentStatus.Active &&
                        assignment.StartsAt <= now && (assignment.EndsAt == null || assignment.EndsAt > now))))))
            .Where(conversation => conversation.Type != ConversationType.BuildingRaGroup ||
                (conversation.ResidenceHallId != null && conversation.Members.Any(member =>
                    member.UserId == userId && member.LeftAt == null && member.User.IsActive &&
                    member.User.Role == UserRole.RA && dbContext.StaffAssignmentsSet.Any(assignment =>
                        assignment.UserId == userId && assignment.ResidenceHallId == conversation.ResidenceHallId &&
                        assignment.SectionId != null && assignment.Status == AssignmentStatus.Active &&
                        assignment.StartsAt <= now && (assignment.EndsAt == null || assignment.EndsAt > now)))))
            .Where(conversation =>
                (conversation.Type != ConversationType.SectionGroup &&
                 conversation.Members.Any(member => member.UserId == userId && member.LeftAt == null)) ||
                (conversation.Type == ConversationType.SectionGroup && conversation.SectionId != null &&
                 (role == UserRole.HousingAdmin ||
                  (role == UserRole.Student &&
                   conversation.Members.Any(member => member.UserId == userId && member.LeftAt == null) &&
                   dbContext.HousingAssignmentsSet.Any(assignment =>
                       assignment.UserId == userId && assignment.SectionId == conversation.SectionId &&
                       assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                       (assignment.EndsAt == null || assignment.EndsAt > now))) ||
                  (role == UserRole.RA &&
                   conversation.Members.Any(member => member.UserId == userId && member.LeftAt == null) &&
                   dbContext.StaffAssignmentsSet.Any(assignment =>
                       assignment.UserId == userId && assignment.SectionId == conversation.SectionId &&
                       assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                       (assignment.EndsAt == null || assignment.EndsAt > now))) ||
                  (role == UserRole.RD && dbContext.SectionsSet.Any(section =>
                      section.Id == conversation.SectionId &&
                      dbContext.StaffAssignmentsSet.Any(assignment =>
                          assignment.UserId == userId &&
                          assignment.ResidenceHallId == section.ResidenceHallId &&
                          assignment.Status == AssignmentStatus.Active &&
                          assignment.StartsAt <= now &&
                          (assignment.EndsAt == null || assignment.EndsAt > now)))))))
            .OrderByDescending(conversation => conversation.CreatedAt)
            .Select(conversation => new
            {
                conversation.Id,
                Type = conversation.Type.ToString(),
                conversation.SectionId,
                conversation.ResidenceHallId,
                Title = conversation.Type == ConversationType.Direct || conversation.Type == ConversationType.RaDirect
                    ? conversation.Members
                        .Where(member => member.UserId != userId && member.LeftAt == null)
                        .Select(member => member.User.DisplayName)
                        .FirstOrDefault() ?? conversation.Title
                    : conversation.Title,
                conversation.CreatedByUserId,
                conversation.CreatedAt,
                IsModerator = conversation.Members.Any(member =>
                    member.UserId == userId && member.LeftAt == null && member.IsModerator),
                CanManageMembers = (conversation.Type == ConversationType.BuildingRaGroup &&
                    role == UserRole.RA && conversation.CreatedByUserId == userId &&
                    dbContext.StaffAssignmentsSet.Any(assignment =>
                        assignment.UserId == userId && assignment.ResidenceHallId == conversation.ResidenceHallId &&
                        assignment.SectionId != null && assignment.Status == AssignmentStatus.Active &&
                        assignment.StartsAt <= now && (assignment.EndsAt == null || assignment.EndsAt > now))) ||
                    (conversation.Type == ConversationType.SectionGroup &&
                    (role == UserRole.HousingAdmin ||
                     (role == UserRole.RA && conversation.CreatedByUserId == userId &&
                      dbContext.StaffAssignmentsSet.Any(assignment =>
                          assignment.UserId == userId && assignment.SectionId == conversation.SectionId &&
                          assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                          (assignment.EndsAt == null || assignment.EndsAt > now))) ||
                     (role == UserRole.RD && conversation.SectionId != null &&
                      dbContext.SectionsSet.Any(section =>
                          section.Id == conversation.SectionId &&
                          dbContext.StaffAssignmentsSet.Any(assignment =>
                              assignment.UserId == userId && assignment.ResidenceHallId == section.ResidenceHallId &&
                              assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                              (assignment.EndsAt == null || assignment.EndsAt > now)))))),
                LastMessage = conversation.Messages
                    .Where(message => message.DeletedAt == null)
                    .OrderByDescending(message => message.CreatedAt)
                    .Select(message => new
                    {
                        message.Id,
                        message.SenderId,
                        SenderDisplayName = message.Sender.DisplayName,
                        message.Body,
                        message.CreatedAt
                    })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return Ok(conversations);
    }

    [HttpGet("{conversationId:guid}/messages")]
    public async Task<IActionResult> ListMessages(
        Guid conversationId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default,
        [FromQuery] bool latest = false,
        [FromQuery] DateTimeOffset? before = null,
        [FromQuery] Guid? beforeId = null)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var membershipResult = await RequireMembership(conversationId, userId, cancellationToken);
        if (membershipResult is not null)
        {
            return membershipResult;
        }

        if (page < 1 || pageSize is < 1 or > 100)
        {
            return ControllerExtensions.BadRequestError(
                "INVALID_PAGINATION",
                "Page must be at least 1 and pageSize must be between 1 and 100.",
                HttpContext);
        }

        if ((beforeId.HasValue && !before.HasValue) || ((before.HasValue || beforeId.HasValue) && !latest))
            return ControllerExtensions.BadRequestError("INVALID_CURSOR", "History cursors require latest=true and beforeId requires before.", HttpContext);

        var query = dbContext.Messages.AsNoTracking()
            .Where(message => message.ConversationId == conversationId && message.DeletedAt == null);
        if (before is { } timestamp)
            query = query.Where(message => message.CreatedAt < timestamp ||
                (beforeId.HasValue && message.CreatedAt == timestamp && message.Id.CompareTo(beforeId.Value) < 0));
        var window = latest
            ? query.OrderByDescending(message => message.CreatedAt).ThenByDescending(message => message.Id)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .OrderBy(message => message.CreatedAt).ThenBy(message => message.Id)
            : query.OrderBy(message => message.CreatedAt).ThenBy(message => message.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).OrderBy(message => message.CreatedAt).ThenBy(message => message.Id);
        var messages = await window
            .Select(message => new
            {
                message.Id,
                message.ConversationId,
                message.SenderId,
                SenderDisplayName = message.Sender.DisplayName,
                message.Body,
                message.CreatedAt,
                message.EditedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(messages);
    }

    [HttpPost("{conversationId:guid}/messages")]
    public async Task<IActionResult> SendMessage(Guid conversationId, SendMessageRequest request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var membershipResult = await RequireMembership(conversationId, userId, cancellationToken);
        if (membershipResult is not null)
        {
            return membershipResult;
        }

        var body = request.Body?.Trim();
        if (string.IsNullOrEmpty(body) || body.Length > 4000)
        {
            return ControllerExtensions.BadRequestError("INVALID_MESSAGE_BODY", "Message body must contain 1 to 4000 characters.", HttpContext);
        }

        var message = new Message
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            SenderId = userId,
            Body = body,
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.Messages.Add(message);
        await notificationDispatchService.DispatchChatMessageAsync(
            message.Id,
            conversationId,
            userId,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await PublishChatChangedBestEffortAsync(
            new ChatChanged(conversationId, message.Id, "created", message.CreatedAt),
            cancellationToken);

        var senderName = await dbContext.UsersSet.Where(user => user.Id == userId)
            .Select(user => user.DisplayName).SingleAsync(cancellationToken);
        return Created($"/api/v1/conversations/{conversationId}/messages/{message.Id}", new
        {
            message.Id,
            message.ConversationId,
            message.SenderId,
            SenderDisplayName = senderName,
            message.Body,
            message.CreatedAt,
            message.EditedAt
        });
    }

    [HttpPut("{conversationId:guid}/messages/{messageId:guid}")]
    public async Task<IActionResult> EditMessage(
        Guid conversationId,
        Guid messageId,
        EditMessageRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext);
        }

        var membershipResult = await RequireMembership(conversationId, userId, cancellationToken);
        if (membershipResult is not null)
        {
            return membershipResult;
        }

        var body = request.Body?.Trim();
        if (string.IsNullOrEmpty(body) || body.Length > 4000)
        {
            return ControllerExtensions.BadRequestError("INVALID_MESSAGE_BODY", "Message body must contain 1 to 4000 characters.", HttpContext);
        }

        var message = await dbContext.Messages.FirstOrDefaultAsync(item =>
            item.Id == messageId && item.ConversationId == conversationId && item.DeletedAt == null,
            cancellationToken);
        if (message is null)
        {
            return ControllerExtensions.NotFoundError("MESSAGE_NOT_FOUND", "Message was not found.", HttpContext);
        }

        if (message.SenderId != userId)
        {
            return ControllerExtensions.ForbiddenError(
                "MESSAGE_EDIT_FORBIDDEN",
                "You can edit only messages you sent.",
                HttpContext);
        }

        message.Body = body;
        message.EditedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        await PublishChatChangedBestEffortAsync(
            new ChatChanged(conversationId, message.Id, "edited", message.EditedAt.Value),
            cancellationToken);

        var senderName = await dbContext.UsersSet
            .Where(user => user.Id == userId)
            .Select(user => user.DisplayName)
            .SingleAsync(cancellationToken);
        return Ok(new
        {
            message.Id,
            message.ConversationId,
            message.SenderId,
            SenderDisplayName = senderName,
            message.Body,
            message.CreatedAt,
            message.EditedAt
        });
    }

    private async Task PublishChatChangedBestEffortAsync(ChatChanged change, CancellationToken cancellationToken)
    {
        try
        {
            await chatChangePublisher.PublishAsync(change, cancellationToken);
        }
        catch
        {
            // Best-effort hint after commit: never fail REST or duplicate push/outbox work.
        }
    }

    private Task<bool> HasAnyActiveRaAssignment(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.UsersSet.AnyAsync(user => user.Id == userId && user.IsActive && user.Role == UserRole.RA &&
            dbContext.StaffAssignmentsSet.Any(assignment => assignment.UserId == userId && assignment.SectionId != null &&
                assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                (assignment.EndsAt == null || assignment.EndsAt > now)), cancellationToken);

    private Task<bool> HasActiveRaHallAssignment(
        Guid userId,
        Guid residenceHallId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        dbContext.UsersSet.AnyAsync(user =>
            user.Id == userId && user.IsActive && user.Role == UserRole.RA &&
            dbContext.StaffAssignmentsSet.Any(assignment =>
                assignment.UserId == userId && assignment.ResidenceHallId == residenceHallId && assignment.SectionId != null &&
                assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                (assignment.EndsAt == null || assignment.EndsAt > now)), cancellationToken);

    private static object RaDirectResponse(Conversation conversation, string title) => new
    {
        conversation.Id,
        Type = conversation.Type.ToString(),
        Title = title,
        conversation.CreatedByUserId,
        conversation.CreatedAt,
        CanManageMembers = false,
        IsModerator = false
    };

    private async Task<bool> CanCreateGroup(Guid userId, UserRole role, Guid sectionId, CancellationToken cancellationToken) => role switch
    {
        UserRole.HousingAdmin => true,
        UserRole.RA => await assignmentAuthorizationService.HasActiveRaSectionAssignmentAsync(userId, sectionId, cancellationToken),
        UserRole.RD => await assignmentAuthorizationService.CanAccessSectionAsync(userId, role, sectionId, cancellationToken),
        _ => false
    };

    private async Task<(Conversation? Conversation, IActionResult? Error)> GetManagementContext(Guid conversationId, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId || currentUserService.Role is not { } role)
        {
            return (null, ControllerExtensions.UnauthorizedError("AUTH_REQUIRED", "Authentication is required.", HttpContext));
        }

        var conversation = await dbContext.ConversationsSet.FirstOrDefaultAsync(item =>
            item.Id == conversationId && item.IsActive &&
            (item.Type == ConversationType.SectionGroup || item.Type == ConversationType.BuildingRaGroup),
            cancellationToken);
        if (conversation is null ||
            (conversation.Type == ConversationType.SectionGroup && conversation.SectionId is null) ||
            (conversation.Type == ConversationType.BuildingRaGroup && conversation.ResidenceHallId is null))
        {
            return (null, ControllerExtensions.NotFoundError("GROUP_NOT_FOUND", "Active group was not found.", HttpContext));
        }

        var allowed = conversation.Type == ConversationType.BuildingRaGroup
            ? role == UserRole.RA && conversation.CreatedByUserId == userId &&
              await HasActiveRaHallAssignment(userId, conversation.ResidenceHallId!.Value, DateTimeOffset.UtcNow, cancellationToken)
            : role switch
            {
                UserRole.HousingAdmin => true,
                UserRole.RA => conversation.CreatedByUserId == userId &&
                    await assignmentAuthorizationService.HasActiveRaSectionAssignmentAsync(userId, conversation.SectionId!.Value, cancellationToken),
                UserRole.RD => await assignmentAuthorizationService.CanAccessSectionAsync(userId, role, conversation.SectionId!.Value, cancellationToken),
                _ => false
            };
        return allowed
            ? (conversation, null)
            : (null, ControllerExtensions.ForbiddenError("GROUP_MANAGEMENT_FORBIDDEN", "You cannot manage this group's membership.", HttpContext));
    }

    private async Task<IActionResult?> RequireMembership(Guid conversationId, Guid userId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var conversation = await dbContext.ConversationsSet
            .AsNoTracking()
            .Where(item => item.Id == conversationId && item.IsActive)
            .Select(item => new { item.Type, item.SectionId, item.ResidenceHallId })
            .FirstOrDefaultAsync(cancellationToken);
        if (conversation is null)
        {
            return ControllerExtensions.NotFoundError("CONVERSATION_NOT_FOUND", "Conversation was not found.", HttpContext);
        }

        var isMember = await dbContext.ConversationMembersSet.AnyAsync(member =>
            member.ConversationId == conversationId && member.UserId == userId && member.LeftAt == null,
            cancellationToken);
        if (isMember && conversation.Type == ConversationType.Direct && conversation.SectionId is { } directSectionId)
        {
            var hasCurrentStudentRaRelationship = await dbContext.ConversationsSet
                .AsNoTracking()
                .Where(item => item.Id == conversationId)
                .AnyAsync(item =>
                    item.Members.Count(member => member.LeftAt == null) == 2 &&
                    item.Members.Any(member =>
                        member.LeftAt == null && member.User.IsActive && member.User.Role == UserRole.Student &&
                        dbContext.HousingAssignmentsSet.Any(assignment =>
                            assignment.UserId == member.UserId && assignment.SectionId == directSectionId &&
                            assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                            (assignment.EndsAt == null || assignment.EndsAt > now))) &&
                    item.Members.Any(member =>
                        member.LeftAt == null && member.User.IsActive && member.User.Role == UserRole.RA &&
                        dbContext.StaffAssignmentsSet.Any(assignment =>
                            assignment.UserId == member.UserId && assignment.SectionId == directSectionId &&
                            assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                            (assignment.EndsAt == null || assignment.EndsAt > now))),
                    cancellationToken);
            return hasCurrentStudentRaRelationship
                ? null
                : ControllerExtensions.NotFoundError(
                    "CONVERSATION_NOT_FOUND",
                    "Conversation was not found.",
                    HttpContext);
        }

        if (isMember && conversation.Type == ConversationType.RaDirect)
        {
            var valid = currentUserService.Role == UserRole.RA &&
                await HasAnyActiveRaAssignment(userId, now, cancellationToken) &&
                await dbContext.ConversationsSet.AnyAsync(item => item.Id == conversationId &&
                    item.Members.Count(member => member.LeftAt == null) == 2 &&
                    item.Members.All(member => member.LeftAt != null ||
                        (member.User.IsActive && member.User.Role == UserRole.RA &&
                         dbContext.StaffAssignmentsSet.Any(assignment => assignment.UserId == member.UserId &&
                            assignment.SectionId != null && assignment.Status == AssignmentStatus.Active &&
                            assignment.StartsAt <= now && (assignment.EndsAt == null || assignment.EndsAt > now)))),
                    cancellationToken);
            return valid ? null : ControllerExtensions.NotFoundError(
                "CONVERSATION_NOT_FOUND", "Conversation was not found.", HttpContext);
        }

        if (isMember && conversation.Type == ConversationType.BuildingRaGroup &&
            conversation.ResidenceHallId is { } residenceHallId)
        {
            var valid = currentUserService.Role == UserRole.RA &&
                await HasActiveRaHallAssignment(userId, residenceHallId, now, cancellationToken);
            return valid ? null : ControllerExtensions.ForbiddenError(
                "CONVERSATION_ACCESS_REQUIRED", "A current RA assignment in this building is required.", HttpContext);
        }

        if (isMember && conversation.Type != ConversationType.SectionGroup)
        {
            return null;
        }

        if (conversation.Type == ConversationType.SectionGroup && currentUserService.Role is { } role)
        {
            if (role == UserRole.HousingAdmin)
            {
                return null;
            }

            if ((role == UserRole.RD || isMember) && conversation.SectionId is { } sectionId &&
                await assignmentAuthorizationService.CanAccessSectionAsync(
                    userId, role, sectionId, cancellationToken))
            {
                return null;
            }
        }

        return ControllerExtensions.ForbiddenError(
            "CONVERSATION_ACCESS_REQUIRED",
            "Active membership or authorized group oversight is required.",
            HttpContext);
    }
}

public sealed record CreateSectionGroupRequest(Guid SectionId, string? Title);
public sealed record CreateBuildingRaGroupRequest(Guid ResidenceHallId, string? Title, IReadOnlyCollection<Guid> MemberIds);
public sealed record CreateRaDirectRequest(Guid TargetUserId);
public sealed record ChangeMemberRequest(Guid UserId);
public sealed record SendMessageRequest(string? Body);
public sealed record EditMessageRequest(string? Body);
