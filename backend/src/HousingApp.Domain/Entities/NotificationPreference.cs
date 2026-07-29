namespace HousingApp.Domain.Entities;

public class NotificationPreference
{
    public Guid UserId { get; set; }
    public bool PushEnabled { get; set; } = true;
    public bool AnnouncementNotificationsEnabled { get; set; } = true;
    public bool MessageNotificationsEnabled { get; set; } = true;
    public bool RequestUpdateNotificationsEnabled { get; set; } = true;
    public bool ShowMessagePreview { get; set; }

    public User User { get; set; } = null!;
}
