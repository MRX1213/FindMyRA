using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class Announcement
{
    public Guid Id { get; set; }
    public Guid AuthorId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public AnnouncementAudienceType AudienceType { get; set; }
    public Guid ResidenceHallId { get; set; }
    public Guid? SectionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;

    public User Author { get; set; } = null!;
    public ResidenceHall ResidenceHall { get; set; } = null!;
    public Section? Section { get; set; }
}
