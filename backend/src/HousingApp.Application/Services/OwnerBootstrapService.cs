using System.ComponentModel.DataAnnotations;
using System.Globalization;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

public sealed class OwnerBootstrapResult
{
    public bool Succeeded { get; init; }
    public string Message { get; init; } = string.Empty;
    public Guid? UserId { get; init; }
    public string? Email { get; init; }
    public bool AlreadyExisted { get; init; }
}

/// <summary>
/// One-time local operator bootstrap for the singleton owner. Not a public HTTP route.
/// </summary>
public sealed class OwnerBootstrapService(
    IApplicationDbContext dbContext,
    IAuditService auditService,
    TimeProvider timeProvider)
{
    public async Task<OwnerBootstrapResult> BootstrapAsync(
        string email,
        bool confirmed,
        CancellationToken cancellationToken = default)
    {
        if (!confirmed)
        {
            return new OwnerBootstrapResult
            {
                Succeeded = false,
                Message = "Refusing bootstrap without explicit confirmation (--confirm / --i-understand)."
            };
        }

        var normalized = NormalizeEmail(email);
        if (normalized.Length is 0 or > 256 || !new EmailAddressAttribute().IsValid(normalized))
        {
            return new OwnerBootstrapResult
            {
                Succeeded = false,
                Message = "A valid email address is required."
            };
        }

        var existingOwner = await dbContext.Users
            .FirstOrDefaultAsync(user => user.IsOwner, cancellationToken);
        if (existingOwner is not null)
        {
            if (existingOwner.NormalizedEmail == normalized && existingOwner.IsActive)
            {
                return new OwnerBootstrapResult
                {
                    Succeeded = true,
                    AlreadyExisted = true,
                    UserId = existingOwner.Id,
                    Email = existingOwner.Email,
                    Message = "Owner already provisioned for this email."
                };
            }

            return new OwnerBootstrapResult
            {
                Succeeded = false,
                Message = "An owner already exists. Additional owners are not allowed."
            };
        }

        var existingUser = await dbContext.Users
            .FirstOrDefaultAsync(user => user.NormalizedEmail == normalized, cancellationToken);

        var now = timeProvider.GetUtcNow();
        if (existingUser is not null)
        {
            if (!existingUser.IsActive)
            {
                return new OwnerBootstrapResult
                {
                    Succeeded = false,
                    Message = "Cannot promote an inactive account to owner."
                };
            }

            existingUser.IsOwner = true;
            existingUser.Role = UserRole.HousingAdmin;
            existingUser.OnboardingCompletedAt ??= now;
            existingUser.UpdatedAt = now;
            await dbContext.SaveChangesAsync(cancellationToken);

            await auditService.LogAsync(
                existingUser.Id,
                "owner.bootstrap_promoted",
                "User",
                existingUser.Id.ToString(),
                AuditResult.Success,
                new { existingUser.Email },
                cancellationToken);

            return new OwnerBootstrapResult
            {
                Succeeded = true,
                UserId = existingUser.Id,
                Email = existingUser.Email,
                Message = "Existing account promoted to singleton owner."
            };
        }

        var owner = new User
        {
            Id = Guid.NewGuid(),
            UniversityUserId = $"owner:{normalized}",
            Email = normalized,
            NormalizedEmail = normalized,
            DisplayName = "Platform Owner",
            Role = UserRole.HousingAdmin,
            IsOwner = true,
            IsActive = true,
            OnboardingCompletedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };

        dbContext.AddUser(owner);
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditService.LogAsync(
            owner.Id,
            "owner.bootstrap_created",
            "User",
            owner.Id.ToString(),
            AuditResult.Success,
            new { owner.Email },
            cancellationToken);

        return new OwnerBootstrapResult
        {
            Succeeded = true,
            UserId = owner.Id,
            Email = owner.Email,
            Message = "Owner account created. Email OTP is still required to sign in."
        };
    }

    public static string NormalizeEmail(string email) =>
        email.Trim().ToLower(CultureInfo.InvariantCulture);
}
