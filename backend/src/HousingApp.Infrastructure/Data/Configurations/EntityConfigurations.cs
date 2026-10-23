using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HousingApp.Infrastructure.Data.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.Email).IsUnique();
        builder.HasIndex(x => x.NormalizedEmail).IsUnique();
        builder.HasIndex(x => x.UniversityUserId).IsUnique();
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        builder.Property(x => x.UniversityUserId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.FirstName).HasMaxLength(100);
        builder.Property(x => x.LastName).HasMaxLength(100);
        builder.Property(x => x.ClassStanding).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.SelfReportedHouseCode).HasMaxLength(64);
        builder.Property(x => x.SelfReportedFloorCode).HasMaxLength(64);
        builder.Property(x => x.SelfReportedRoomCode).HasMaxLength(64);
        builder.Property(x => x.SelfReportedBedLocationCode).HasMaxLength(64);
        builder.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.IsOwner).IsRequired();
        builder.HasIndex(x => x.IsOwner)
            .IsUnique()
            .HasFilter("\"IsOwner\" = TRUE")
            .HasDatabaseName("UX_users_SingleOwner");
    }
}

public class EmailLoginChallengeConfiguration : IEntityTypeConfiguration<EmailLoginChallenge>
{
    public void Configure(EntityTypeBuilder<EmailLoginChallenge> builder)
    {
        builder.ToTable("email_login_challenges");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        builder.Property(x => x.CodeHash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.RequestIpHash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ConsumedAt).IsConcurrencyToken();
        builder.Property(x => x.FailedAttempts).IsConcurrencyToken();
        builder.HasIndex(x => new { x.NormalizedEmail, x.CreatedAt });
        builder.HasIndex(x => new { x.RequestIpHash, x.CreatedAt });
        builder.HasIndex(x => x.NormalizedEmail)
            .IsUnique()
            .HasFilter("\"ConsumedAt\" IS NULL")
            .HasDatabaseName("UX_email_login_challenges_ActiveEmail");
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class ResidenceHallConfiguration : IEntityTypeConfiguration<ResidenceHall>
{
    public void Configure(EntityTypeBuilder<ResidenceHall> builder)
    {
        builder.ToTable("residence_halls");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Campus).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ResidentialCommunity).HasMaxLength(100);
        builder.Property(x => x.CatalogHouseCode).HasMaxLength(64);
        builder.HasIndex(x => x.CatalogHouseCode)
            .IsUnique()
            .HasFilter("\"CatalogHouseCode\" IS NOT NULL")
            .HasDatabaseName("UX_residence_halls_CatalogHouseCode");
    }
}

public class SectionConfiguration : IEntityTypeConfiguration<Section>
{
    public void Configure(EntityTypeBuilder<Section> builder)
    {
        builder.ToTable("sections");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.HasOne(x => x.ResidenceHall).WithMany(x => x.Sections).HasForeignKey(x => x.ResidenceHallId);
    }
}

public class HousingAssignmentConfiguration : IEntityTypeConfiguration<HousingAssignment>
{
    public void Configure(EntityTypeBuilder<HousingAssignment> builder)
    {
        builder.ToTable("housing_assignments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ApprovedHouseCode).HasMaxLength(64);
        builder.Property(x => x.ApprovedFloorCode).HasMaxLength(64);
        builder.Property(x => x.ApprovedRoomCode).HasMaxLength(64);
        builder.Property(x => x.ApprovedBedLocationCode).HasMaxLength(64);
        builder.Property(x => x.ApprovedClassStanding).HasMaxLength(32);
        builder.HasIndex(x => x.UserId).IsUnique()
            .HasFilter("\"Status\" = 'Active'").HasDatabaseName("UX_housing_assignments_ActiveUser");
        builder.HasIndex(x => new { x.UserId, x.Status });
        builder.HasOne(x => x.User).WithMany(x => x.HousingAssignments).HasForeignKey(x => x.UserId);
        builder.HasOne(x => x.Section).WithMany(x => x.HousingAssignments).HasForeignKey(x => x.SectionId);
    }
}

public class StaffAssignmentConfiguration : IEntityTypeConfiguration<StaffAssignment>
{
    public void Configure(EntityTypeBuilder<StaffAssignment> builder)
    {
        builder.ToTable("staff_assignments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(x => new { x.UserId, x.Status });
        builder.HasOne(x => x.User).WithMany(x => x.StaffAssignments).HasForeignKey(x => x.UserId);
        builder.HasOne(x => x.ResidenceHall).WithMany(x => x.StaffAssignments).HasForeignKey(x => x.ResidenceHallId);
        builder.HasOne(x => x.Section).WithMany(x => x.StaffAssignments).HasForeignKey(x => x.SectionId);
    }
}

public class SupplyItemConfiguration : IEntityTypeConfiguration<SupplyItem>
{
    public void Configure(EntityTypeBuilder<SupplyItem> builder)
    {
        builder.ToTable("supply_items");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
    }
}

public class SupplyRequestConfiguration : IEntityTypeConfiguration<SupplyRequest>
{
    public void Configure(EntityTypeBuilder<SupplyRequest> builder)
    {
        builder.ToTable("supply_requests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.Student).WithMany(x => x.SupplyRequests).HasForeignKey(x => x.StudentId);
        builder.HasOne(x => x.Section).WithMany(x => x.SupplyRequests).HasForeignKey(x => x.SectionId);
    }
}

public class SupplyRequestItemConfiguration : IEntityTypeConfiguration<SupplyRequestItem>
{
    public void Configure(EntityTypeBuilder<SupplyRequestItem> builder)
    {
        builder.ToTable("supply_request_items");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.SupplyRequest).WithMany(x => x.Items).HasForeignKey(x => x.SupplyRequestId);
        builder.HasOne(x => x.SupplyItem).WithMany(x => x.SupplyRequestItems).HasForeignKey(x => x.SupplyItemId);
    }
}

public class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable("tasks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(32);
        builder.HasOne(x => x.AssignedToUser).WithMany(x => x.AssignedTasks).HasForeignKey(x => x.AssignedToUserId);
        builder.HasOne(x => x.CreatedByUser).WithMany(x => x.CreatedTasks).HasForeignKey(x => x.CreatedByUserId);
    }
}

public class EquipmentConfiguration : IEntityTypeConfiguration<Equipment>
{
    public void Configure(EntityTypeBuilder<Equipment> builder)
    {
        builder.ToTable("equipment");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.AssetTag).HasMaxLength(64).IsRequired();
        builder.Property(x => x.QRCodeValue).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.AssetTag).IsUnique();
        builder.HasOne(x => x.ResidenceHall).WithMany(x => x.Equipment).HasForeignKey(x => x.ResidenceHallId);
        builder.HasOne(x => x.Section).WithMany(x => x.Equipment).HasForeignKey(x => x.SectionId);
    }
}

public class EquipmentCheckoutConfiguration : IEntityTypeConfiguration<EquipmentCheckout>
{
    public void Configure(EntityTypeBuilder<EquipmentCheckout> builder)
    {
        builder.ToTable("equipment_checkouts");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Equipment).WithMany(x => x.Checkouts).HasForeignKey(x => x.EquipmentId);
        builder.HasOne(x => x.Borrower).WithMany().HasForeignKey(x => x.BorrowerId);
    }
}

public class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> builder)
    {
        builder.ToTable("announcements");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(300).IsRequired();
        builder.Property(x => x.AudienceType).HasConversion<string>().HasMaxLength(32);
        builder.HasOne(x => x.Author).WithMany(x => x.Announcements).HasForeignKey(x => x.AuthorId);
    }
}

public class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("conversations", table => table.HasCheckConstraint(
            "CK_conversations_NormalizedRaDirectPair",
            "\"DirectRaOneId\" IS NULL AND \"DirectRaTwoId\" IS NULL OR " +
            "\"DirectRaOneId\" IS NOT NULL AND \"DirectRaTwoId\" IS NOT NULL AND \"DirectRaOneId\" < \"DirectRaTwoId\""));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Title).HasMaxLength(200);
        builder.HasOne(x => x.Section).WithMany(x => x.Conversations).HasForeignKey(x => x.SectionId);
        builder.HasOne(x => x.ResidenceHall).WithMany().HasForeignKey(x => x.ResidenceHallId);
        builder.HasOne(x => x.CreatedByUser).WithMany(x => x.CreatedConversations).HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.DirectStudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.DirectRaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.DirectStudentId, x.DirectRaId })
            .IsUnique()
            .HasFilter("\"DirectStudentId\" IS NOT NULL AND \"DirectRaId\" IS NOT NULL");
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.DirectRaOneId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.DirectRaTwoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.DirectRaOneId, x.DirectRaTwoId })
            .IsUnique()
            .HasFilter("\"DirectRaOneId\" IS NOT NULL AND \"DirectRaTwoId\" IS NOT NULL");
        builder.HasIndex(x => x.LimitedRaCreatorUserId)
            .IsUnique()
            .HasFilter("\"LimitedRaCreatorUserId\" IS NOT NULL AND \"IsActive\" = TRUE");
    }
}

public class ConversationMemberConfiguration : IEntityTypeConfiguration<ConversationMember>
{
    public void Configure(EntityTypeBuilder<ConversationMember> builder)
    {
        builder.ToTable("conversation_members");
        builder.HasKey(x => new { x.ConversationId, x.UserId });
        builder.HasOne(x => x.Conversation).WithMany(x => x.Members).HasForeignKey(x => x.ConversationId);
        builder.HasOne(x => x.User).WithMany(x => x.ConversationMembers).HasForeignKey(x => x.UserId);
    }
}

public class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("messages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        builder.HasOne(x => x.Conversation).WithMany(x => x.Messages).HasForeignKey(x => x.ConversationId);
        builder.HasOne(x => x.Sender).WithMany(x => x.Messages).HasForeignKey(x => x.SenderId);
    }
}

public class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.ToTable("notification_preferences");
        builder.HasKey(x => x.UserId);
        builder.HasOne(x => x.User).WithOne(x => x.NotificationPreference).HasForeignKey<NotificationPreference>(x => x.UserId);
    }
}

public class InAppNotificationConfiguration : IEntityTypeConfiguration<InAppNotification>
{
    public void Configure(EntityTypeBuilder<InAppNotification> builder)
    {
        builder.ToTable("in_app_notifications");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).HasConversion<string>().HasMaxLength(64);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Body).HasMaxLength(500).IsRequired();
        builder.Property(x => x.DeepLinkPath).HasMaxLength(260).IsRequired();
        builder.Property(x => x.DedupKey).HasMaxLength(160).IsRequired();
        builder.HasIndex(x => x.DedupKey).IsUnique();
        builder.HasIndex(x => new { x.RecipientUserId, x.CreatedAt });
        builder.HasIndex(x => new { x.RecipientUserId, x.IsRead });
        builder.HasOne(x => x.Recipient).WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class NotificationOutboxEntryConfiguration : IEntityTypeConfiguration<NotificationOutboxEntry>
{
    public void Configure(EntityTypeBuilder<NotificationOutboxEntry> builder)
    {
        builder.ToTable("notification_outbox");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.LastError).HasMaxLength(500);
        builder.HasIndex(x => x.NotificationId).IsUnique();
        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });
        builder.HasOne(x => x.Notification)
            .WithOne(x => x.OutboxEntry)
            .HasForeignKey<NotificationOutboxEntry>(x => x.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class DevicePushTokenConfiguration : IEntityTypeConfiguration<DevicePushToken>
{
    public void Configure(EntityTypeBuilder<DevicePushToken> builder)
    {
        builder.ToTable("device_push_tokens");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Platform).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.DeviceId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.TokenCiphertext).HasMaxLength(4096).IsRequired();
        builder.HasIndex(x => new { x.UserId, x.DeviceId }).IsUnique();
        builder.HasIndex(x => x.TokenHash);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("audit_events");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Action).HasMaxLength(128).IsRequired();
        builder.Property(x => x.ResourceType).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Result).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(x => x.Timestamp);
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
    }
}
