using HousingApp.Domain.Entities;

namespace HousingApp.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    IQueryable<User> Users { get; }
    IQueryable<HousingAssignment> HousingAssignments { get; }
    IQueryable<StaffAssignment> StaffAssignments { get; }
    IQueryable<SupplyRequest> SupplyRequests { get; }
    IQueryable<Conversation> Conversations { get; }
    IQueryable<ConversationMember> ConversationMembers { get; }
    IQueryable<Section> Sections { get; }
    IQueryable<ResidenceHall> ResidenceHalls { get; }
    IQueryable<RefreshToken> RefreshTokens { get; }
    IQueryable<EmailLoginChallenge> EmailLoginChallenges { get; }
    IQueryable<InAppNotification> InAppNotifications { get; }
    IQueryable<NotificationOutboxEntry> NotificationOutboxEntries { get; }
    IQueryable<DevicePushToken> DevicePushTokens { get; }

    void AddUser(User user);
    void AddRefreshToken(RefreshToken token);
    void AddEmailLoginChallenge(EmailLoginChallenge challenge);
    void AddHousingAssignment(HousingAssignment assignment);
    void AddStaffAssignment(StaffAssignment assignment);
    void AddInAppNotification(InAppNotification notification);
    void AddNotificationOutboxEntry(NotificationOutboxEntry entry);
    void AddDevicePushToken(DevicePushToken token);
    // Relational providers execute the entire callback in a serializable transaction.
    // Nonrelational test providers offer no rollback or concurrency guarantee.
    Task<T> ExecuteSerializableAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken = default);
    void ClearTrackedChanges();
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
