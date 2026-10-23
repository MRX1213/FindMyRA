using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Infrastructure.Authorization;

/// <summary>
/// Owner admin gate. Revalidates active singleton owner from the database on each check
/// (JWT role/display-name alone is insufficient).
/// </summary>
public sealed class OwnerRequirement : IAuthorizationRequirement;

public sealed class OwnerAuthorizationHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUserService) : AuthorizationHandler<OwnerRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OwnerRequirement requirement)
    {
        if (currentUserService.UserId is not { } userId)
        {
            return;
        }

        var isOwner = await dbContext.Users.AsNoTracking().AnyAsync(
            user => user.Id == userId && user.IsOwner && user.IsActive);

        if (isOwner)
        {
            context.Succeed(requirement);
        }
    }
}

public static class OwnerAuthorizationExtensions
{
    public static void AddOwnerAuthorization(this AuthorizationOptions options)
    {
        options.AddPolicy(AuthorizationPolicies.Owner, policy =>
            policy.Requirements.Add(new OwnerRequirement()));
    }
}
