namespace HousingApp.Domain.Enums;

public enum NotificationEventType
{
    ChatMessage = 0,
    SupplyRequestSubmitted = 1,
    SupplyRequestFulfilled = 2
}

public enum NotificationOutboxStatus
{
    Pending = 0,
    Sent = 1,
    Failed = 2,
    Skipped = 3
}

public enum PushPlatform
{
    Android = 0,
    iOS = 1
}
