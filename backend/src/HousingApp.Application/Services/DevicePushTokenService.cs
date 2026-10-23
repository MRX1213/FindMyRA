using System.Security.Cryptography;
using System.Text;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Notifications;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

public sealed class DevicePushTokenService(
    IApplicationDbContext dbContext,
    IPushNotificationProvider pushProvider,
    TimeProvider timeProvider) : IDevicePushTokenService
{
    public async Task<RegisterPushTokenResponse> RegisterAsync(
        Guid userId,
        RegisterPushTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!TryParsePlatform(request.Platform, out var platform))
        {
            throw new ArgumentException("Platform must be Android or iOS.", nameof(request));
        }

        var deviceId = request.DeviceId?.Trim() ?? string.Empty;
        var token = request.Token?.Trim() ?? string.Empty;
        if (deviceId.Length is < 1 or > 128 || token.Length is < 8 or > 4096)
        {
            throw new ArgumentException("A valid deviceId and push token are required.", nameof(request));
        }

        var now = timeProvider.GetUtcNow();
        var tokenHash = HashToken(token);

        var existingByToken = await dbContext.DevicePushTokens
            .Where(t => t.TokenHash == tokenHash && t.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var prior in existingByToken.Where(t => t.UserId != userId || t.DeviceId != deviceId))
        {
            prior.IsActive = false;
            prior.UpdatedAt = now;
        }

        var existingByDevice = await dbContext.DevicePushTokens
            .FirstOrDefaultAsync(
                t => t.UserId == userId && t.DeviceId == deviceId,
                cancellationToken);

        if (existingByDevice is null)
        {
            dbContext.AddDevicePushToken(new DevicePushToken
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Platform = platform,
                DeviceId = deviceId,
                TokenHash = tokenHash,
                TokenCiphertext = token,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
                LastSeenAt = now
            });
        }
        else
        {
            existingByDevice.Platform = platform;
            existingByDevice.TokenHash = tokenHash;
            existingByDevice.TokenCiphertext = token;
            existingByDevice.IsActive = true;
            existingByDevice.UpdatedAt = now;
            existingByDevice.LastSeenAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new RegisterPushTokenResponse(
            Registered: true,
            PushDeliveryEnabled: pushProvider.IsDeliveryEnabled,
            SetupStatus: pushProvider.SetupStatus);
    }

    public async Task UnlinkAsync(Guid userId, string deviceId, CancellationToken cancellationToken = default)
    {
        var normalized = deviceId?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var tokens = await dbContext.DevicePushTokens
            .Where(t => t.UserId == userId && t.DeviceId == normalized && t.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var token in tokens)
        {
            token.IsActive = false;
            token.UpdatedAt = now;
        }

        if (tokens.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task UnlinkAllForUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var tokens = await dbContext.DevicePushTokens
            .Where(t => t.UserId == userId && t.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var token in tokens)
        {
            token.IsActive = false;
            token.UpdatedAt = now;
        }

        if (tokens.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task DeactivateTokensAsync(
        Guid userId,
        IReadOnlyCollection<string> tokens,
        CancellationToken cancellationToken = default)
    {
        if (tokens.Count == 0)
        {
            return;
        }

        var set = tokens.ToHashSet(StringComparer.Ordinal);
        var now = timeProvider.GetUtcNow();
        var rows = await dbContext.DevicePushTokens
            .Where(t => t.UserId == userId && t.IsActive && set.Contains(t.TokenCiphertext))
            .ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            row.IsActive = false;
            row.UpdatedAt = now;
        }

        if (rows.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static bool TryParsePlatform(string? platform, out PushPlatform parsed)
    {
        parsed = default;
        if (string.Equals(platform, "Android", StringComparison.OrdinalIgnoreCase))
        {
            parsed = PushPlatform.Android;
            return true;
        }

        if (string.Equals(platform, "iOS", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(platform, "IOS", StringComparison.OrdinalIgnoreCase))
        {
            parsed = PushPlatform.iOS;
            return true;
        }

        return false;
    }

    private static string HashToken(string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(hash);
    }
}
