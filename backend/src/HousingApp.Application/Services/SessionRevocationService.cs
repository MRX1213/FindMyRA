using HousingApp.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

public sealed class SessionRevocationService(IApplicationDbContext dbContext, TimeProvider timeProvider)
{
    public async Task RevokeAllRefreshTokensAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var tokens = await dbContext.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in tokens)
        {
            token.RevokedAt = now;
        }

        if (tokens.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
