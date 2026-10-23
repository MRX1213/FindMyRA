using System.Security.Claims;
using HousingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Infrastructure.Identity;

/// <summary>Revalidate identity and its persisted session on every bearer-authenticated request.</summary>
public sealed class CurrentUserTokenValidationEvents(HousingDbContext dbContext, TimeProvider timeProvider) : JwtBearerEvents
{
    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (!Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            !Guid.TryParse(principal?.FindFirstValue("sid"), out var sessionId))
        {
            context.Fail("Invalid identity or session.");
            return;
        }

        var user = await dbContext.UsersSet.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.IsActive, u.Role, u.IsOwner })
            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
        if (user is null || !user.IsActive ||
            principal!.FindFirstValue(ClaimTypes.Role) != user.Role.ToString() ||
            (user.IsOwner && !principal.HasClaim("auth_method", "otp")))
        {
            context.Fail("Identity is no longer authorized.");
            return;
        }

        // Session IDs are the persisted refresh-token row IDs. Rotation invalidates
        // the previous access token; revoking all refresh tokens revokes all bearers.
        var now = timeProvider.GetUtcNow();
        if (!await dbContext.RefreshTokensSet.AsNoTracking().AnyAsync(
                t => t.Id == sessionId && t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now,
                context.HttpContext.RequestAborted))
        {
            context.Fail("Session has expired or been revoked.");
        }
    }
}
