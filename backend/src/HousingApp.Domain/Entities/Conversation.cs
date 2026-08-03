using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class Conversation
{
    public Guid Id { get; set; }
    public ConversationType Type { get; set; }
    public Guid? SectionId { get; set; }
    public string? Title { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? LimitedRaCreatorUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsActive { get; set; } = true;

    public Section? Section { get; set; }
    public User? CreatedByUser { get; set; }
    public ICollection<ConversationMember> Members { get; set; } = [];
    public ICollection<Message> Messages { get; set; } = [];
}
