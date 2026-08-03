using HousingApp.Api.Extensions;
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
    IAssignmentAuthorizationService assignmentAuthorizationService) : ControllerBase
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
                }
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
                CanRemove = member.User.Role == UserRole.Student
            })
            .ToListAsync(cancellationToken);
        var eligibleStudents = await dbContext.UsersSet
            .AsNoTracking()
            .Where(user => user.IsActive && user.Role == UserRole.Student)
            .Where(user => dbContext.HousingAssignmentsSet.Any(assignment =>
                assignment.UserId == user.Id && assignment.SectionId == conversation.SectionId &&
                assignment.Status == AssignmentStatus.Active && assignment.StartsAt <= now &&
                (assignment.EndsAt == null || assignment.EndsAt > now)))
            .Where(user => !dbContext.ConversationMembersSet.Any(member =>
                member.ConversationId == conversationId && member.UserId == user.Id && member.LeftAt == null))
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
            conversation.SectionId,
            conversation.Title,
            Members = members,
            EligibleStudents = eligibleStudents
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
        if (targetUser is null || !targetUser.IsActive ||
            (actorRole == UserRole.RA && targetUser.Role != UserRole.Student) ||
            (actorRole == UserRole.RD && targetUser.Role == UserRole.HousingAdmin) ||
            (actorRole != UserRole.HousingAdmin &&
             !await assignmentAuthorizationService.CanAccessSectionAsync(
                 targetUser.Id, targetUser.Role, conversation.SectionId!.Value, cancellationToken)))
        {
            return ControllerExtensions.BadRequestError(
                "GROUP_MEMBER_ASSIGNMENT_REQUIRED",
                "Target user must be active and eligible for the group's section.",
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
            (actorRole == UserRole.RA && targetRole != UserRole.Student) ||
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
                conversation.Title,
                conversation.CreatedByUserId,
                conversation.CreatedAt,
                IsModerator = conversation.Members.Any(member =>
                    member.UserId == userId && member.LeftAt == null && member.IsModerator),
                CanManageMembers = conversation.Type == ConversationType.SectionGroup &&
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
                              (assignment.EndsAt == null || assignment.EndsAt > now))))),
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
        CancellationToken cancellationToken = default)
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

        var messages = await dbContext.Messages
            .AsNoTracking()
            .Where(message => message.ConversationId == conversationId && message.DeletedAt == null)
            .OrderBy(message => message.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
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
        await dbContext.SaveChangesAsync(cancellationToken);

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
            item.Id == conversationId && item.IsActive && item.Type == ConversationType.SectionGroup,
            cancellationToken);
        if (conversation is null || conversation.SectionId is null)
        {
            return (null, ControllerExtensions.NotFoundError("GROUP_NOT_FOUND", "Active section group was not found.", HttpContext));
        }

        var allowed = role switch
        {
            UserRole.HousingAdmin => true,
            UserRole.RA => conversation.CreatedByUserId == userId &&
                await assignmentAuthorizationService.HasActiveRaSectionAssignmentAsync(userId, conversation.SectionId.Value, cancellationToken),
            UserRole.RD => await assignmentAuthorizationService.CanAccessSectionAsync(userId, role, conversation.SectionId.Value, cancellationToken),
            _ => false
        };
        return allowed
            ? (conversation, null)
            : (null, ControllerExtensions.ForbiddenError("GROUP_MANAGEMENT_FORBIDDEN", "You cannot manage this group's membership.", HttpContext));
    }

    private async Task<IActionResult?> RequireMembership(Guid conversationId, Guid userId, CancellationToken cancellationToken)
    {
        var conversation = await dbContext.ConversationsSet
            .AsNoTracking()
            .Where(item => item.Id == conversationId && item.IsActive)
            .Select(item => new { item.Type, item.SectionId })
            .FirstOrDefaultAsync(cancellationToken);
        if (conversation is null)
        {
            return ControllerExtensions.NotFoundError("CONVERSATION_NOT_FOUND", "Conversation was not found.", HttpContext);
        }

        var isMember = await dbContext.ConversationMembersSet.AnyAsync(member =>
            member.ConversationId == conversationId && member.UserId == userId && member.LeftAt == null,
            cancellationToken);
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
public sealed record ChangeMemberRequest(Guid UserId);
public sealed record SendMessageRequest(string? Body);
