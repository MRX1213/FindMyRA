using System.ComponentModel.DataAnnotations;
using HousingApp.Api.Extensions;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Users;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Api.Controllers;

[ApiController]
[Route("api/v1/admin/student-accounts")]
[Authorize(Policy = AuthorizationPolicies.Owner)]
public sealed class StudentAccountsController(
    HousingDbContext dbContext,
    ICurrentUserService currentUserService,
    IAuditService auditService) : ControllerBase
{
    [HttpGet("placement-options")]
    [ProducesResponseType(typeof(IReadOnlyList<StudentAccountPlacementOption>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentAccountPlacementOption>>> GetPlacementOptions(
        CancellationToken cancellationToken)
    {
        var options = await dbContext.SectionsSet
            .AsNoTracking()
            .Where(section => section.IsActive && section.ResidenceHall.IsActive)
            .OrderBy(section => section.ResidenceHall.Name)
            .ThenBy(section => section.Floor)
            .ThenBy(section => section.Name)
            .Select(section => new StudentAccountPlacementOption(
                section.Id,
                section.Name,
                section.Floor,
                section.ResidenceHallId,
                section.ResidenceHall.Name,
                section.ResidenceHall.Campus))
            .ToListAsync(cancellationToken);

        return Ok(options);
    }

    [HttpPost]
    [ProducesResponseType(typeof(StudentAccountProvisioningResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StudentAccountProvisioningResponse>> Create(
        StudentAccountProvisioningRequest request,
        CancellationToken cancellationToken)
    {
        var displayName = request.DisplayName.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        if (displayName.Length is < 2 or > 200)
        {
            return ControllerExtensions.BadRequestError(
                "STUDENT_NAME_INVALID",
                "Legal name must be between 2 and 200 characters.",
                HttpContext);
        }

        if (email.Length > 256 || !new EmailAddressAttribute().IsValid(email))
        {
            return ControllerExtensions.BadRequestError(
                "STUDENT_EMAIL_INVALID",
                "A valid university email address is required.",
                HttpContext);
        }

        var section = await dbContext.SectionsSet
            .Include(item => item.ResidenceHall)
            .FirstOrDefaultAsync(item =>
                item.Id == request.SectionId &&
                item.IsActive &&
                item.ResidenceHall.IsActive,
                cancellationToken);
        if (section is null)
        {
            return ControllerExtensions.BadRequestError(
                "PLACEMENT_INVALID",
                "The selected housing placement is not active.",
                HttpContext);
        }

        if (await dbContext.UsersSet.AnyAsync(user => user.Email == email, cancellationToken))
        {
            return ControllerExtensions.ConflictError(
                "STUDENT_ACCOUNT_EXISTS",
                "A user account already exists for that university email.",
                HttpContext);
        }

        var now = DateTimeOffset.UtcNow;
        var student = new User
        {
            Id = Guid.NewGuid(),
            UniversityUserId = $"pending:{email}",
            Email = email,
            NormalizedEmail = email,
            DisplayName = displayName,
            Role = UserRole.Student,
            IsActive = true,
            OnboardingCompletedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var assignment = new HousingAssignment
        {
            Id = Guid.NewGuid(),
            UserId = student.Id,
            SectionId = section.Id,
            StartsAt = now,
            Status = AssignmentStatus.Active
        };

        dbContext.UsersSet.Add(student);
        dbContext.HousingAssignmentsSet.Add(assignment);
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditService.LogAsync(
            currentUserService.UserId,
            "admin.student_account_provisioned",
            "User",
            student.Id.ToString(),
            AuditResult.Success,
            new
            {
                student.Email,
                student.DisplayName,
                section.Id,
                ResidenceHallId = section.ResidenceHallId
            },
            cancellationToken);

        var response = new StudentAccountProvisioningResponse(
            student.Id,
            student.UniversityUserId,
            student.Email,
            student.DisplayName,
            student.Role.ToString(),
            section.Id,
            section.Name,
            section.ResidenceHallId,
            section.ResidenceHall.Name,
            assignment.StartsAt,
            assignment.Status.ToString());

        return Created($"/api/v1/users/{student.Id}", response);
    }
}
