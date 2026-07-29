using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;

namespace HousingApp.Infrastructure.Data.Seed;

/// <summary>
/// Fixed GUIDs for development-only accounts. Do not use in production.
/// </summary>
public static class DevelopmentSeedIds
{
    public static readonly Guid HousingAdminId = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid RdId = Guid.Parse("11111111-1111-1111-1111-111111111102");
    public static readonly Guid RaNorthAId = Guid.Parse("11111111-1111-1111-1111-111111111103");
    public static readonly Guid RaSouthBId = Guid.Parse("11111111-1111-1111-1111-111111111104");

    public static readonly Guid Student1Id = Guid.Parse("22222222-2222-2222-2222-222222222201");
    public static readonly Guid Student2Id = Guid.Parse("22222222-2222-2222-2222-222222222202");
    public static readonly Guid Student3Id = Guid.Parse("22222222-2222-2222-2222-222222222203");
    public static readonly Guid Student4Id = Guid.Parse("22222222-2222-2222-2222-222222222204");
    public static readonly Guid Student5Id = Guid.Parse("22222222-2222-2222-2222-222222222205");
    public static readonly Guid Student6Id = Guid.Parse("22222222-2222-2222-2222-222222222206");

    public static readonly Guid NorthHallId = Guid.Parse("33333333-3333-3333-3333-333333333301");
    public static readonly Guid SouthHallId = Guid.Parse("33333333-3333-3333-3333-333333333302");

    public static readonly Guid NorthSectionAId = Guid.Parse("44444444-4444-4444-4444-444444444401");
    public static readonly Guid NorthSectionBId = Guid.Parse("44444444-4444-4444-4444-444444444402");
    public static readonly Guid SouthSectionAId = Guid.Parse("44444444-4444-4444-4444-444444444403");
    public static readonly Guid SouthSectionBId = Guid.Parse("44444444-4444-4444-4444-444444444404");

    public static readonly Guid ToiletPaperId = Guid.Parse("55555555-5555-5555-5555-555555555501");
    public static readonly Guid TrashBagsId = Guid.Parse("55555555-5555-5555-5555-555555555502");

    public static readonly Guid Vacuum1Id = Guid.Parse("66666666-6666-6666-6666-666666666601");
    public static readonly Guid Vacuum2Id = Guid.Parse("66666666-6666-6666-6666-666666666602");
    public static readonly Guid Vacuum3Id = Guid.Parse("66666666-6666-6666-6666-666666666603");

    public static readonly Guid SampleRequest1Id = Guid.Parse("77777777-7777-7777-7777-777777777701");
    public static readonly Guid SampleAnnouncement1Id = Guid.Parse("88888888-8888-8888-8888-888888888801");
    public static readonly Guid SectionGroupConversationId = Guid.Parse("99999999-9999-9999-9999-999999999901");
    public static readonly Guid DirectConversationId = Guid.Parse("99999999-9999-9999-9999-999999999902");
}

public static class DevelopmentSeedData
{
    public static void Seed(HousingDbContext context)
    {
        if (context.UsersSet.Any())
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var semesterStart = now.AddMonths(-1);
        var semesterEnd = now.AddMonths(4);

        var users = new List<User>
        {
            CreateUser(DevelopmentSeedIds.HousingAdminId, "admin001", "dev.admin@example.edu", "Dev Housing Admin", UserRole.HousingAdmin, now),
            CreateUser(DevelopmentSeedIds.RdId, "rd001", "dev.rd@example.edu", "Dev Resident Director", UserRole.RD, now),
            CreateUser(DevelopmentSeedIds.RaNorthAId, "ra001", "dev.ra.northa@example.edu", "Dev RA North A", UserRole.RA, now),
            CreateUser(DevelopmentSeedIds.RaSouthBId, "ra002", "dev.ra.southb@example.edu", "Dev RA South B", UserRole.RA, now),
            CreateUser(DevelopmentSeedIds.Student1Id, "stu001", "dev.student1@example.edu", "Dev Student One", UserRole.Student, now),
            CreateUser(DevelopmentSeedIds.Student2Id, "stu002", "dev.student2@example.edu", "Dev Student Two", UserRole.Student, now),
            CreateUser(DevelopmentSeedIds.Student3Id, "stu003", "dev.student3@example.edu", "Dev Student Three", UserRole.Student, now),
            CreateUser(DevelopmentSeedIds.Student4Id, "stu004", "dev.student4@example.edu", "Dev Student Four", UserRole.Student, now),
            CreateUser(DevelopmentSeedIds.Student5Id, "stu005", "dev.student5@example.edu", "Dev Student Five", UserRole.Student, now),
            CreateUser(DevelopmentSeedIds.Student6Id, "stu006", "dev.student6@example.edu", "Dev Student Six", UserRole.Student, now),
        };

        var halls = new[]
        {
            new ResidenceHall { Id = DevelopmentSeedIds.NorthHallId, Name = "North Residence Hall", Campus = "Main Campus", IsActive = true },
            new ResidenceHall { Id = DevelopmentSeedIds.SouthHallId, Name = "South Residence Hall", Campus = "Main Campus", IsActive = true }
        };

        var sections = new[]
        {
            new Section { Id = DevelopmentSeedIds.NorthSectionAId, ResidenceHallId = DevelopmentSeedIds.NorthHallId, Name = "North A", Floor = 2, IsActive = true },
            new Section { Id = DevelopmentSeedIds.NorthSectionBId, ResidenceHallId = DevelopmentSeedIds.NorthHallId, Name = "North B", Floor = 3, IsActive = true },
            new Section { Id = DevelopmentSeedIds.SouthSectionAId, ResidenceHallId = DevelopmentSeedIds.SouthHallId, Name = "South A", Floor = 1, IsActive = true },
            new Section { Id = DevelopmentSeedIds.SouthSectionBId, ResidenceHallId = DevelopmentSeedIds.SouthHallId, Name = "South B", Floor = 2, IsActive = true }
        };

        var housingAssignments = new[]
        {
            CreateHousingAssignment(DevelopmentSeedIds.Student1Id, DevelopmentSeedIds.NorthSectionAId, semesterStart, semesterEnd),
            CreateHousingAssignment(DevelopmentSeedIds.Student2Id, DevelopmentSeedIds.NorthSectionAId, semesterStart, semesterEnd),
            CreateHousingAssignment(DevelopmentSeedIds.Student3Id, DevelopmentSeedIds.NorthSectionAId, semesterStart, semesterEnd),
            CreateHousingAssignment(DevelopmentSeedIds.Student4Id, DevelopmentSeedIds.SouthSectionBId, semesterStart, semesterEnd),
            CreateHousingAssignment(DevelopmentSeedIds.Student5Id, DevelopmentSeedIds.SouthSectionBId, semesterStart, semesterEnd),
            CreateHousingAssignment(DevelopmentSeedIds.Student6Id, DevelopmentSeedIds.SouthSectionBId, semesterStart, semesterEnd),
        };

        var staffAssignments = new[]
        {
            CreateStaffAssignment(DevelopmentSeedIds.RdId, DevelopmentSeedIds.NorthHallId, null, semesterStart, semesterEnd),
            CreateStaffAssignment(DevelopmentSeedIds.RdId, DevelopmentSeedIds.SouthHallId, null, semesterStart, semesterEnd),
            CreateStaffAssignment(DevelopmentSeedIds.RaNorthAId, DevelopmentSeedIds.NorthHallId, DevelopmentSeedIds.NorthSectionAId, semesterStart, semesterEnd),
            CreateStaffAssignment(DevelopmentSeedIds.RaSouthBId, DevelopmentSeedIds.SouthHallId, DevelopmentSeedIds.SouthSectionBId, semesterStart, semesterEnd),
        };

        var supplyItems = new[]
        {
            new SupplyItem { Id = DevelopmentSeedIds.ToiletPaperId, Name = "Toilet Paper", Description = "Residential supply roll pack", DefaultMaximumQuantity = 2, IsActive = true },
            new SupplyItem { Id = DevelopmentSeedIds.TrashBagsId, Name = "Trash Bags", Description = "Standard kitchen trash bags", DefaultMaximumQuantity = 1, IsActive = true }
        };

        var equipment = new[]
        {
            new Equipment { Id = DevelopmentSeedIds.Vacuum1Id, ResidenceHallId = DevelopmentSeedIds.NorthHallId, SectionId = DevelopmentSeedIds.NorthSectionAId, Name = "Vacuum Cleaner", AssetTag = "VAC-N-A-001", QRCodeValue = "VAC-N-A-001", Status = EquipmentStatus.Available, IsActive = true },
            new Equipment { Id = DevelopmentSeedIds.Vacuum2Id, ResidenceHallId = DevelopmentSeedIds.NorthHallId, SectionId = DevelopmentSeedIds.NorthSectionBId, Name = "Vacuum Cleaner", AssetTag = "VAC-N-B-001", QRCodeValue = "VAC-N-B-001", Status = EquipmentStatus.Available, IsActive = true },
            new Equipment { Id = DevelopmentSeedIds.Vacuum3Id, ResidenceHallId = DevelopmentSeedIds.SouthHallId, SectionId = DevelopmentSeedIds.SouthSectionBId, Name = "Vacuum Cleaner", AssetTag = "VAC-S-B-001", QRCodeValue = "VAC-S-B-001", Status = EquipmentStatus.Available, IsActive = true }
        };

        var sampleRequest = new SupplyRequest
        {
            Id = DevelopmentSeedIds.SampleRequest1Id,
            StudentId = DevelopmentSeedIds.Student1Id,
            SectionId = DevelopmentSeedIds.NorthSectionAId,
            Status = SupplyRequestStatus.Submitted,
            Notes = "Running low on supplies",
            CreatedAt = now.AddDays(-1),
            UpdatedAt = now.AddDays(-1)
        };

        var sampleRequestItems = new[]
        {
            new SupplyRequestItem { Id = Guid.NewGuid(), SupplyRequestId = DevelopmentSeedIds.SampleRequest1Id, SupplyItemId = DevelopmentSeedIds.ToiletPaperId, Quantity = 1 },
            new SupplyRequestItem { Id = Guid.NewGuid(), SupplyRequestId = DevelopmentSeedIds.SampleRequest1Id, SupplyItemId = DevelopmentSeedIds.TrashBagsId, Quantity = 1 }
        };

        var announcement = new Announcement
        {
            Id = DevelopmentSeedIds.SampleAnnouncement1Id,
            AuthorId = DevelopmentSeedIds.RaNorthAId,
            Title = "Welcome to North A",
            Body = "Office hours are Monday and Wednesday 6-8 PM.",
            AudienceType = AnnouncementAudienceType.Section,
            ResidenceHallId = DevelopmentSeedIds.NorthHallId,
            SectionId = DevelopmentSeedIds.NorthSectionAId,
            CreatedAt = now.AddDays(-2),
            IsActive = true
        };

        var sectionConversation = new Conversation
        {
            Id = DevelopmentSeedIds.SectionGroupConversationId,
            Type = ConversationType.SectionGroup,
            SectionId = DevelopmentSeedIds.NorthSectionAId,
            CreatedAt = now.AddDays(-3),
            IsActive = true
        };

        var directConversation = new Conversation
        {
            Id = DevelopmentSeedIds.DirectConversationId,
            Type = ConversationType.Direct,
            SectionId = DevelopmentSeedIds.NorthSectionAId,
            CreatedAt = now.AddDays(-2),
            IsActive = true
        };

        var conversationMembers = new List<ConversationMember>
        {
            new() { ConversationId = DevelopmentSeedIds.SectionGroupConversationId, UserId = DevelopmentSeedIds.RaNorthAId, JoinedAt = now.AddDays(-3), IsModerator = true },
            new() { ConversationId = DevelopmentSeedIds.SectionGroupConversationId, UserId = DevelopmentSeedIds.Student1Id, JoinedAt = now.AddDays(-3), IsModerator = false },
            new() { ConversationId = DevelopmentSeedIds.SectionGroupConversationId, UserId = DevelopmentSeedIds.Student2Id, JoinedAt = now.AddDays(-3), IsModerator = false },
            new() { ConversationId = DevelopmentSeedIds.DirectConversationId, UserId = DevelopmentSeedIds.RaNorthAId, JoinedAt = now.AddDays(-2), IsModerator = true },
            new() { ConversationId = DevelopmentSeedIds.DirectConversationId, UserId = DevelopmentSeedIds.Student1Id, JoinedAt = now.AddDays(-2), IsModerator = false },
        };

        var messages = new[]
        {
            new Message { Id = Guid.NewGuid(), ConversationId = DevelopmentSeedIds.SectionGroupConversationId, SenderId = DevelopmentSeedIds.RaNorthAId, Body = "Welcome to the North A group chat.", CreatedAt = now.AddDays(-3) },
            new Message { Id = Guid.NewGuid(), ConversationId = DevelopmentSeedIds.DirectConversationId, SenderId = DevelopmentSeedIds.Student1Id, Body = "Hi RA, I have a question about supplies.", CreatedAt = now.AddDays(-2) }
        };

        var notificationPreferences = users.Select(u => new NotificationPreference
        {
            UserId = u.Id,
            PushEnabled = true,
            AnnouncementNotificationsEnabled = true,
            MessageNotificationsEnabled = true,
            RequestUpdateNotificationsEnabled = true,
            ShowMessagePreview = false
        }).ToList();

        context.UsersSet.AddRange(users);
        context.ResidenceHalls.AddRange(halls);
        context.SectionsSet.AddRange(sections);
        context.HousingAssignmentsSet.AddRange(housingAssignments);
        context.StaffAssignmentsSet.AddRange(staffAssignments);
        context.SupplyItems.AddRange(supplyItems);
        context.Equipment.AddRange(equipment);
        context.SupplyRequestsSet.Add(sampleRequest);
        context.SupplyRequestItems.AddRange(sampleRequestItems);
        context.Announcements.Add(announcement);
        context.ConversationsSet.AddRange(sectionConversation, directConversation);
        context.ConversationMembersSet.AddRange(conversationMembers);
        context.Messages.AddRange(messages);
        context.NotificationPreferences.AddRange(notificationPreferences);
        context.SaveChanges();
    }

    private static User CreateUser(Guid id, string universityUserId, string email, string displayName, UserRole role, DateTimeOffset now) =>
        new()
        {
            Id = id,
            UniversityUserId = universityUserId,
            Email = email,
            DisplayName = displayName,
            Role = role,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

    private static HousingAssignment CreateHousingAssignment(Guid userId, Guid sectionId, DateTimeOffset startsAt, DateTimeOffset endsAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SectionId = sectionId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Status = AssignmentStatus.Active
        };

    private static StaffAssignment CreateStaffAssignment(Guid userId, Guid hallId, Guid? sectionId, DateTimeOffset startsAt, DateTimeOffset endsAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ResidenceHallId = hallId,
            SectionId = sectionId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Status = AssignmentStatus.Active
        };
}
