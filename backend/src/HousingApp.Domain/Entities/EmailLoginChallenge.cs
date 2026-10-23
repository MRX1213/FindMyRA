using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class EmailLoginChallenge
{
    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public string NormalizedEmail { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public string RequestIpHash { get; set; } = string.Empty;
    public EmailAuthPurpose Purpose { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public int FailedAttempts { get; set; }

    public User? User { get; set; }
}
