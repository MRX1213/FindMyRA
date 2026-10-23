using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

/// <summary>
/// Authenticated device registration for OS push. Token values are never returned by the API.
/// </summary>
public class DevicePushToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public PushPlatform Platform { get; set; }
    /// <summary>Client-provided stable device key used to rebind/unlink without echoing the push token.</summary>
    public string DeviceId { get; set; } = string.Empty;
    /// <summary>HMAC of the provider token for uniqueness checks; never exposed.</summary>
    public string TokenHash { get; set; } = string.Empty;
    /// <summary>Provider token ciphertext (or plaintext in development). Never returned by API responses or logs.</summary>
    public string TokenCiphertext { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? LastSeenAt { get; set; }

    public User User { get; set; } = null!;
}
