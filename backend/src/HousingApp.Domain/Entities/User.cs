using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class User
{
    public Guid Id { get; set; }
    public string UniversityUserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<HousingAssignment> HousingAssignments { get; set; } = [];
    public ICollection<StaffAssignment> StaffAssignments { get; set; } = [];
    public ICollection<SupplyRequest> SupplyRequests { get; set; } = [];
    public ICollection<TaskItem> AssignedTasks { get; set; } = [];
    public ICollection<TaskItem> CreatedTasks { get; set; } = [];
    public ICollection<Announcement> Announcements { get; set; } = [];
    public ICollection<ConversationMember> ConversationMembers { get; set; } = [];
    public ICollection<Conversation> CreatedConversations { get; set; } = [];
    public ICollection<Message> Messages { get; set; } = [];
    public NotificationPreference? NotificationPreference { get; set; }
    public ICollection<AuditEvent> AuditEvents { get; set; } = [];
}
