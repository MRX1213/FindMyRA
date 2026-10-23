using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;

namespace HousingApp.Infrastructure.Data.Seed;

/// <summary>
/// Fixed GUIDs for development-only accounts. Do not use in production.
/// </summary>
public static class DevelopmentSeedIds
{
    public static readonly Guid HousingAdminId = FixtureGuid(101);
    public static readonly Guid RdId = FixtureGuid(102);
    public static readonly Guid RaNorthAId = FixtureGuid(103);
    public static readonly Guid RaSouthBId = FixtureGuid(104);
    public static readonly Guid RdNorthHallId = FixtureGuid(105);
    public static readonly Guid RdSouthHallId = FixtureGuid(106);
    public static readonly Guid RaNorthBId = FixtureGuid(107);
    public static readonly Guid RaSouthAId = FixtureGuid(108);

    public static readonly Guid Student1Id = Guid.Parse("22222222-2222-2222-2222-222222222201");
    public static readonly Guid Student2Id = Guid.Parse("22222222-2222-2222-2222-222222222202");
    public static readonly Guid Student3Id = Guid.Parse("22222222-2222-2222-2222-222222222203");
    public static readonly Guid Student4Id = Guid.Parse("22222222-2222-2222-2222-222222222204");
    public static readonly Guid Student5Id = Guid.Parse("22222222-2222-2222-2222-222222222205");
    public static readonly Guid Student6Id = Guid.Parse("22222222-2222-2222-2222-222222222206");
    public static readonly Guid Student7Id = Guid.Parse("22222222-2222-2222-2222-222222222207");
    public static readonly Guid Student8Id = Guid.Parse("22222222-2222-2222-2222-222222222208");
    public static readonly Guid Student9Id = Guid.Parse("22222222-2222-2222-2222-222222222209");

    // Compatibility aliases used throughout the existing development tests and sample data.
    public static readonly Guid NorthHallId = HallId(1); // Fesenmyer
    public static readonly Guid SouthHallId = HallId(2); // Livingston Alexander
    public static readonly Guid NorthSectionAId = SectionId(1); // Fesenmyer Floor 1 North
    public static readonly Guid NorthSectionBId = SectionId(2); // Fesenmyer Floor 1 South
    public static readonly Guid SouthSectionAId = SectionId(3); // Livingston Alexander Floor 1 North
    public static readonly Guid SouthSectionBId = SectionId(4); // Livingston Alexander Floor 1 South

    public static readonly Guid ToiletPaperId = Guid.Parse("55555555-5555-5555-5555-555555555501");
    public static readonly Guid SmallTrashBagsId = Guid.Parse("55555555-5555-5555-5555-555555555502");
    public static readonly Guid LargeTrashBagsId = Guid.Parse("55555555-5555-5555-5555-555555555503");

    public static readonly Guid Vacuum1Id = Guid.Parse("66666666-6666-6666-6666-666666666601");
    public static readonly Guid Vacuum2Id = Guid.Parse("66666666-6666-6666-6666-666666666602");
    public static readonly Guid Vacuum3Id = Guid.Parse("66666666-6666-6666-6666-666666666603");

    public static readonly Guid SampleRequest1Id = Guid.Parse("77777777-7777-7777-7777-777777777701");
    public static readonly Guid SampleAnnouncement1Id = Guid.Parse("88888888-8888-8888-8888-888888888801");
    public static readonly Guid SectionGroupConversationId = Guid.Parse("99999999-9999-9999-9999-999999999901");
    public static readonly Guid DirectConversationId = Guid.Parse("99999999-9999-9999-9999-999999999902");
    public static readonly Guid RdTaskNorthAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01");
    public static readonly Guid RdTaskSouthBId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa02");

    public static Guid RaId(int fixtureNumber) => fixtureNumber switch
    {
        1 => RaNorthAId,
        2 => RaNorthBId,
        3 => RaSouthAId,
        4 => RaSouthBId,
        >= 5 and <= 35 => FixtureGuid(104 + fixtureNumber),
        _ => throw new ArgumentOutOfRangeException(nameof(fixtureNumber))
    };

    public static Guid HallId(int fixtureNumber) => fixtureNumber switch
    {
        1 => Guid.Parse("33333333-3333-3333-3333-333333333301"),
        2 => Guid.Parse("33333333-3333-3333-3333-333333333302"),
        >= 3 and <= 13 => Guid.Parse($"33333333-3333-3333-3333-{300 + fixtureNumber:D12}"),
        _ => throw new ArgumentOutOfRangeException(nameof(fixtureNumber))
    };

    public static Guid SectionId(int fixtureNumber) => fixtureNumber switch
    {
        1 => Guid.Parse("44444444-4444-4444-4444-444444444401"),
        2 => Guid.Parse("44444444-4444-4444-4444-444444444402"),
        3 => Guid.Parse("44444444-4444-4444-4444-444444444403"),
        4 => Guid.Parse("44444444-4444-4444-4444-444444444404"),
        >= 5 and <= 35 => Guid.Parse($"44444444-4444-4444-4444-{400 + fixtureNumber:D12}"),
        _ => throw new ArgumentOutOfRangeException(nameof(fixtureNumber))
    };

    private static Guid FixtureGuid(int suffix) =>
        Guid.Parse($"11111111-1111-1111-1111-111111111{suffix:D3}");
}

public static class DevelopmentSeedData
{
    private const string CampusName = "Pitt-Bradford";

    public static void Seed(HousingDbContext context)
    {
        using (context.SuppressStudentRaConversationProvisioning())
        {
            var now = DateTimeOffset.UtcNow;
            var semesterStart = now.AddMonths(-1);
            var semesterEnd = now.AddMonths(4);

            EnsureHousingFixtures(context);
            EnsureDevelopmentStudentFixtures(context, now, semesterStart, semesterEnd);
            EnsureDevelopmentStaffFixtures(context, now, semesterStart, semesterEnd);
            EnsureSupplyCatalog(context);
            EnsureSampleOperationalData(context, now);
            EnsureDevelopmentTaskFixtures(context, now);
        }

        context.EnsureStudentRaConversations();
    }

    private static void EnsureHousingFixtures(HousingDbContext context)
    {
        foreach (var fixture in HallFixtures())
        {
            var hall = context.ResidenceHalls.Find(fixture.Id);
            if (hall is null)
            {
                hall = new ResidenceHall { Id = fixture.Id };
                context.ResidenceHalls.Add(hall);
            }

            hall.Name = fixture.Name;
            hall.Campus = CampusName;
            hall.ResidentialCommunity = fixture.Community;
            hall.CatalogHouseCode = fixture.CatalogHouseCode;
            hall.IsActive = true;
        }

        context.SaveChanges();

        foreach (var fixture in SectionFixtures())
        {
            var section = context.SectionsSet.Find(fixture.Id);
            if (section is null)
            {
                section = new Section { Id = fixture.Id };
                context.SectionsSet.Add(section);
            }

            section.ResidenceHallId = fixture.HallId;
            section.Name = fixture.Name;
            section.Floor = fixture.Floor;
            section.IsActive = true;
        }

        context.SaveChanges();
    }

    private static void EnsureDevelopmentStaffFixtures(
        HousingDbContext context,
        DateTimeOffset now,
        DateTimeOffset semesterStart,
        DateTimeOffset semesterEnd)
    {
        var staff = new List<StaffFixture>
        {
            new(DevelopmentSeedIds.HousingAdminId, "admin001", "dev.admin@example.edu", "Dev Housing Admin", UserRole.HousingAdmin, []),
            new(DevelopmentSeedIds.RdId, "rd001", "dev.rd@example.edu", "Dev RD First Year Quad", UserRole.RD,
                HallFixtures().Where(hall => hall.Community == "First Year Quad").Select(hall => new AssignmentFixture(hall.Id, null)).ToArray()),
            new(DevelopmentSeedIds.RdNorthHallId, "rd002", "dev.rd.north@example.edu", "Dev RD Central Park", UserRole.RD,
                HallFixtures().Where(hall => hall.Community == "Central Park").Select(hall => new AssignmentFixture(hall.Id, null)).ToArray()),
            new(DevelopmentSeedIds.RdSouthHallId, "rd003", "dev.rd.south@example.edu", "Dev RD North Side", UserRole.RD,
                HallFixtures().Where(hall => hall.Community == "The North Side").Select(hall => new AssignmentFixture(hall.Id, null)).ToArray())
        };

        var sections = SectionFixtures();
        for (var index = 0; index < sections.Count; index++)
        {
            var section = sections[index];
            var number = index + 1;
            staff.Add(new StaffFixture(
                DevelopmentSeedIds.RaId(number),
                $"ra{number:D3}",
                $"dev.ra.{number:D3}@example.edu",
                $"Dev RA {section.RaLabel}",
                UserRole.RA,
                [new AssignmentFixture(section.HallId, section.Id)]));
        }

        var staffIds = staff.Select(fixture => fixture.Id).ToArray();
        var existingStaff = context.UsersSet.Where(user => staffIds.Contains(user.Id)).ToList();
        var staffById = staff.ToDictionary(fixture => fixture.Id);
        var identifiersStaged = false;
        foreach (var user in existingStaff)
        {
            var fixture = staffById[user.Id];
            if (user.UniversityUserId == fixture.UniversityUserId && user.Email == fixture.Email)
            {
                continue;
            }

            user.UniversityUserId = $"dev-seed-transition-{user.Id:N}";
            user.Email = $"dev-seed-transition-{user.Id:N}@example.invalid";
            user.UpdatedAt = now;
            identifiersStaged = true;
        }

        if (identifiersStaged)
        {
            context.SaveChanges();
        }

        foreach (var fixture in staff)
        {
            UpsertUser(context, fixture.Id, fixture.UniversityUserId, fixture.Email, fixture.DisplayName, fixture.Role, now);
            EnsureNotificationPreference(context, fixture.Id);
        }

        context.SaveChanges();

        foreach (var fixture in staff)
        {
            EndUnexpectedAssignments(context, fixture.Id, fixture.Assignments, now);
            foreach (var assignment in fixture.Assignments)
            {
                EnsureActiveStaffAssignment(
                    context,
                    fixture.Id,
                    assignment.HallId,
                    assignment.SectionId,
                    now,
                    semesterStart,
                    semesterEnd);
            }
        }

        context.SaveChanges();
    }

    private static void EnsureDevelopmentStudentFixtures(
        HousingDbContext context,
        DateTimeOffset now,
        DateTimeOffset semesterStart,
        DateTimeOffset semesterEnd)
    {
        var fixtures = new[]
        {
            new StudentFixture(DevelopmentSeedIds.Student1Id, "stu001", "dev.student1@example.edu", "Dev Student One", DevelopmentSeedIds.SectionId(1)),
            new StudentFixture(DevelopmentSeedIds.Student2Id, "stu002", "dev.student2@example.edu", "Dev Student Two", DevelopmentSeedIds.SectionId(1)),
            new StudentFixture(DevelopmentSeedIds.Student3Id, "stu003", "dev.student3@example.edu", "Dev Student Three", DevelopmentSeedIds.SectionId(1)),
            new StudentFixture(DevelopmentSeedIds.Student4Id, "stu004", "dev.student4@example.edu", "Dev Student Four", DevelopmentSeedIds.SectionId(3)),
            new StudentFixture(DevelopmentSeedIds.Student5Id, "stu005", "dev.student5@example.edu", "Dev Student Five", DevelopmentSeedIds.SectionId(17)),
            new StudentFixture(DevelopmentSeedIds.Student6Id, "stu006", "dev.student6@example.edu", "Dev Student Six", DevelopmentSeedIds.SectionId(23)),
            new StudentFixture(DevelopmentSeedIds.Student7Id, "dorn-c-310", "dorn.c310@example.edu", "Dorn 3rd Floor · Section C · Room 310", DevelopmentSeedIds.SectionId(22)),
            new StudentFixture(DevelopmentSeedIds.Student8Id, "dorn-c-311", "dorn.c311@example.edu", "Dorn 3rd Floor · Section C · Room 311", DevelopmentSeedIds.SectionId(22)),
            new StudentFixture(DevelopmentSeedIds.Student9Id, "dorn-c-315", "dorn.c315@example.edu", "Dorn 3rd Floor · Section C · Room 315", DevelopmentSeedIds.SectionId(22))
        };

        foreach (var fixture in fixtures)
        {
            UpsertUser(context, fixture.Id, fixture.UniversityUserId, fixture.Email, fixture.DisplayName, UserRole.Student, now);
            EnsureNotificationPreference(context, fixture.Id);
        }

        context.SaveChanges();

        foreach (var fixture in fixtures)
        {
            var active = context.HousingAssignmentsSet.FirstOrDefault(assignment =>
                assignment.UserId == fixture.Id && assignment.Status == AssignmentStatus.Active &&
                assignment.StartsAt <= now && (assignment.EndsAt == null || assignment.EndsAt > now));
            if (active is null)
            {
                context.HousingAssignmentsSet.Add(CreateHousingAssignment(
                    fixture.Id,
                    fixture.SectionId,
                    semesterStart,
                    semesterEnd));
            }
            else
            {
                active.SectionId = fixture.SectionId;
                active.StartsAt = semesterStart;
                active.EndsAt = semesterEnd;
            }
        }

        context.SaveChanges();
    }

    private static void EnsureDevelopmentTaskFixtures(HousingDbContext context, DateTimeOffset now)
    {
        var fixtures = new[]
        {
            new
            {
                Id = DevelopmentSeedIds.RdTaskNorthAId,
                Title = "Inspect North A common area",
                Description = "Complete the scheduled common-area walkthrough.",
                AssignedToUserId = DevelopmentSeedIds.RaNorthAId,
                CreatedByUserId = DevelopmentSeedIds.RdNorthHallId,
                DueInDays = 2
            },
            new
            {
                Id = DevelopmentSeedIds.RdTaskSouthBId,
                Title = "Check South B supply closet",
                Description = "Verify the shared supply closet is organized.",
                AssignedToUserId = DevelopmentSeedIds.RaSouthBId,
                CreatedByUserId = DevelopmentSeedIds.RdSouthHallId,
                DueInDays = 3
            }
        };

        foreach (var fixture in fixtures)
        {
            if (context.Tasks.Find(fixture.Id) is not null)
            {
                continue;
            }

            context.Tasks.Add(new TaskItem
            {
                Id = fixture.Id,
                Title = fixture.Title,
                Description = fixture.Description,
                AssignedToUserId = fixture.AssignedToUserId,
                CreatedByUserId = fixture.CreatedByUserId,
                Status = WorkTaskStatus.Open,
                Priority = WorkTaskPriority.Normal,
                DueAt = now.AddDays(fixture.DueInDays),
                CreatedAt = now
            });
        }

        context.SaveChanges();
    }

    private static void EnsureSupplyCatalog(HousingDbContext context)
    {
        var fixtures = new[]
        {
            new SupplyItem { Id = DevelopmentSeedIds.ToiletPaperId, Name = "Toilet Paper", Description = "Residential supply rolls", DefaultMaximumQuantity = 10, IsActive = true },
            new SupplyItem { Id = DevelopmentSeedIds.SmallTrashBagsId, Name = "Small Trash Bags", Description = "Small wastebasket trash bags", DefaultMaximumQuantity = 2, IsActive = true },
            new SupplyItem { Id = DevelopmentSeedIds.LargeTrashBagsId, Name = "Large Trash Bags", Description = "Large kitchen trash bags", DefaultMaximumQuantity = 1, IsActive = true }
        };

        foreach (var fixture in fixtures)
        {
            var item = context.SupplyItems.Find(fixture.Id);
            if (item is null)
            {
                context.SupplyItems.Add(fixture);
            }
            else
            {
                item.Name = fixture.Name;
                item.Description = fixture.Description;
                item.DefaultMaximumQuantity = fixture.DefaultMaximumQuantity;
                item.IsActive = true;
            }
        }

        context.SaveChanges();
    }

    private static void EnsureSampleOperationalData(HousingDbContext context, DateTimeOffset now)
    {
        EnsureEquipment(context, DevelopmentSeedIds.Vacuum1Id, DevelopmentSeedIds.HallId(1), DevelopmentSeedIds.SectionId(1), "VAC-FES-1N-001");
        EnsureEquipment(context, DevelopmentSeedIds.Vacuum2Id, DevelopmentSeedIds.HallId(1), DevelopmentSeedIds.SectionId(2), "VAC-FES-1S-001");
        EnsureEquipment(context, DevelopmentSeedIds.Vacuum3Id, DevelopmentSeedIds.HallId(2), DevelopmentSeedIds.SectionId(3), "VAC-LA-1N-001");

        if (context.SupplyRequestsSet.Find(DevelopmentSeedIds.SampleRequest1Id) is null)
        {
            context.SupplyRequestsSet.Add(new SupplyRequest
            {
                Id = DevelopmentSeedIds.SampleRequest1Id,
                StudentId = DevelopmentSeedIds.Student1Id,
                SectionId = DevelopmentSeedIds.SectionId(1),
                Status = SupplyRequestStatus.Submitted,
                Notes = "Running low on supplies",
                CreatedAt = now.AddDays(-1),
                UpdatedAt = now.AddDays(-1),
                Items =
                [
                    new SupplyRequestItem { Id = Guid.NewGuid(), SupplyItemId = DevelopmentSeedIds.ToiletPaperId, Quantity = 1 },
                    new SupplyRequestItem { Id = Guid.NewGuid(), SupplyItemId = DevelopmentSeedIds.SmallTrashBagsId, Quantity = 1 }
                ]
            });
        }

        var announcement = context.Announcements.Find(DevelopmentSeedIds.SampleAnnouncement1Id);
        if (announcement is null)
        {
            context.Announcements.Add(new Announcement
            {
                Id = DevelopmentSeedIds.SampleAnnouncement1Id,
                AuthorId = DevelopmentSeedIds.RaId(1),
                Title = "Welcome to Fesenmyer Floor 1 North",
                Body = "Office hours are Monday and Wednesday 6-8 PM.",
                AudienceType = AnnouncementAudienceType.Section,
                ResidenceHallId = DevelopmentSeedIds.HallId(1),
                SectionId = DevelopmentSeedIds.SectionId(1),
                CreatedAt = now.AddDays(-2),
                IsActive = true
            });
        }

        EnsureConversationFixtures(context, now);
        context.SaveChanges();
    }

    private static void EnsureConversationFixtures(HousingDbContext context, DateTimeOffset now)
    {
        var sectionConversation = context.ConversationsSet.Find(DevelopmentSeedIds.SectionGroupConversationId);
        if (sectionConversation is null)
        {
            sectionConversation = new Conversation { Id = DevelopmentSeedIds.SectionGroupConversationId };
            context.ConversationsSet.Add(sectionConversation);
        }

        sectionConversation.Type = ConversationType.SectionGroup;
        sectionConversation.SectionId = DevelopmentSeedIds.SectionId(1);
        sectionConversation.Title = "Fesenmyer Floor 1 North Community";
        sectionConversation.CreatedByUserId = DevelopmentSeedIds.RaId(1);
        sectionConversation.LimitedRaCreatorUserId = DevelopmentSeedIds.RaId(1);
        sectionConversation.CreatedAt = now.AddDays(-3);
        sectionConversation.IsActive = true;

        var directConversation = context.ConversationsSet.Find(DevelopmentSeedIds.DirectConversationId);
        if (directConversation is null)
        {
            directConversation = new Conversation { Id = DevelopmentSeedIds.DirectConversationId };
            context.ConversationsSet.Add(directConversation);
        }

        directConversation.Type = ConversationType.Direct;
        directConversation.SectionId = DevelopmentSeedIds.SectionId(1);
        directConversation.Title = "Student One and Fesenmyer RA";
        directConversation.CreatedByUserId = DevelopmentSeedIds.RaId(1);
        directConversation.CreatedAt = now.AddDays(-2);
        directConversation.IsActive = true;

        context.SaveChanges();

        EnsureConversationMember(context, DevelopmentSeedIds.SectionGroupConversationId, DevelopmentSeedIds.RaId(1), now.AddDays(-3), true);
        EnsureConversationMember(context, DevelopmentSeedIds.SectionGroupConversationId, DevelopmentSeedIds.Student1Id, now.AddDays(-3), false);
        EnsureConversationMember(context, DevelopmentSeedIds.SectionGroupConversationId, DevelopmentSeedIds.Student2Id, now.AddDays(-3), false);
        EnsureConversationMember(context, DevelopmentSeedIds.DirectConversationId, DevelopmentSeedIds.RaId(1), now.AddDays(-2), true);
        EnsureConversationMember(context, DevelopmentSeedIds.DirectConversationId, DevelopmentSeedIds.Student1Id, now.AddDays(-2), false);

        if (!context.Messages.Any(message => message.ConversationId == DevelopmentSeedIds.SectionGroupConversationId))
        {
            context.Messages.Add(new Message
            {
                Id = Guid.NewGuid(),
                ConversationId = DevelopmentSeedIds.SectionGroupConversationId,
                SenderId = DevelopmentSeedIds.RaId(1),
                Body = "Welcome to the Fesenmyer Floor 1 North group chat.",
                CreatedAt = now.AddDays(-3)
            });
        }

        if (!context.Messages.Any(message => message.ConversationId == DevelopmentSeedIds.DirectConversationId))
        {
            context.Messages.Add(new Message
            {
                Id = Guid.NewGuid(),
                ConversationId = DevelopmentSeedIds.DirectConversationId,
                SenderId = DevelopmentSeedIds.Student1Id,
                Body = "Hi RA, I have a question about supplies.",
                CreatedAt = now.AddDays(-2)
            });
        }
    }

    private static void UpsertUser(
        HousingDbContext context,
        Guid id,
        string universityUserId,
        string email,
        string displayName,
        UserRole role,
        DateTimeOffset now)
    {
        var user = context.UsersSet.Find(id);
        if (user is null)
        {
            context.UsersSet.Add(CreateUser(id, universityUserId, email, displayName, role, now));
            return;
        }

        user.UniversityUserId = universityUserId;
        user.Email = email;
        user.NormalizedEmail = email.Trim().ToLowerInvariant();
        user.DisplayName = displayName;
        user.Role = role;
        user.IsActive = true;
        user.OnboardingCompletedAt ??= now;
        user.UpdatedAt = now;
    }

    private static void EnsureNotificationPreference(HousingDbContext context, Guid userId)
    {
        if (context.NotificationPreferences.Find(userId) is not null)
        {
            return;
        }

        context.NotificationPreferences.Add(new NotificationPreference
        {
            UserId = userId,
            PushEnabled = true,
            AnnouncementNotificationsEnabled = true,
            MessageNotificationsEnabled = true,
            RequestUpdateNotificationsEnabled = true,
            ShowMessagePreview = false
        });
    }

    private static void EndUnexpectedAssignments(
        HousingDbContext context,
        Guid userId,
        IReadOnlyCollection<AssignmentFixture> expected,
        DateTimeOffset now)
    {
        var activeAssignments = context.StaffAssignmentsSet.Where(assignment =>
            assignment.UserId == userId && assignment.Status == AssignmentStatus.Active &&
            assignment.StartsAt <= now && (assignment.EndsAt == null || assignment.EndsAt > now));

        foreach (var assignment in activeAssignments)
        {
            if (expected.Any(item =>
                    item.HallId == assignment.ResidenceHallId && item.SectionId == assignment.SectionId))
            {
                continue;
            }

            assignment.Status = AssignmentStatus.Ended;
            assignment.EndsAt = now;
        }
    }

    private static void EnsureActiveStaffAssignment(
        HousingDbContext context,
        Guid userId,
        Guid hallId,
        Guid? sectionId,
        DateTimeOffset now,
        DateTimeOffset semesterStart,
        DateTimeOffset semesterEnd)
    {
        if (context.StaffAssignmentsSet.Any(assignment =>
                assignment.UserId == userId && assignment.ResidenceHallId == hallId &&
                assignment.SectionId == sectionId && assignment.Status == AssignmentStatus.Active &&
                assignment.StartsAt <= now && (assignment.EndsAt == null || assignment.EndsAt > now)))
        {
            return;
        }

        context.StaffAssignmentsSet.Add(CreateStaffAssignment(
            userId,
            hallId,
            sectionId,
            semesterStart,
            semesterEnd));
    }

    private static void EnsureEquipment(HousingDbContext context, Guid id, Guid hallId, Guid sectionId, string assetTag)
    {
        var equipment = context.Equipment.Find(id);
        if (equipment is null)
        {
            equipment = new Equipment { Id = id };
            context.Equipment.Add(equipment);
        }

        equipment.ResidenceHallId = hallId;
        equipment.SectionId = sectionId;
        equipment.Name = "Vacuum Cleaner";
        equipment.AssetTag = assetTag;
        equipment.QRCodeValue = assetTag;
        equipment.Status = EquipmentStatus.Available;
        equipment.IsActive = true;
    }

    private static void EnsureConversationMember(
        HousingDbContext context,
        Guid conversationId,
        Guid userId,
        DateTimeOffset joinedAt,
        bool isModerator)
    {
        var member = context.ConversationMembersSet.Find(conversationId, userId);
        if (member is null)
        {
            context.ConversationMembersSet.Add(new ConversationMember
            {
                ConversationId = conversationId,
                UserId = userId,
                JoinedAt = joinedAt,
                IsModerator = isModerator
            });
            return;
        }

        member.LeftAt = null;
        member.IsModerator = isModerator;
    }

    private static User CreateUser(
        Guid id,
        string universityUserId,
        string email,
        string displayName,
        UserRole role,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            UniversityUserId = universityUserId,
            Email = email,
            NormalizedEmail = email.Trim().ToLowerInvariant(),
            DisplayName = displayName,
            Role = role,
            IsActive = true,
            OnboardingCompletedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };

    private static HousingAssignment CreateHousingAssignment(
        Guid userId,
        Guid sectionId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SectionId = sectionId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Status = AssignmentStatus.Active
        };

    private static StaffAssignment CreateStaffAssignment(
        Guid userId,
        Guid hallId,
        Guid? sectionId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt) =>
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

    private static IReadOnlyList<HallFixture> HallFixtures() =>
    [
        new(DevelopmentSeedIds.HallId(1), "Howard L. Fesenmyer House", "First Year Quad", "fesermayer"),
        new(DevelopmentSeedIds.HallId(2), "Livingston Alexander House", "First Year Quad", "livingston-alexander"),
        new(DevelopmentSeedIds.HallId(3), "Ernest Hemingway House", "Central Park", "hemingway"),
        new(DevelopmentSeedIds.HallId(4), "Herman Melville House", "Central Park", "melville"),
        new(DevelopmentSeedIds.HallId(5), "T.S. Eliot House", "Central Park", "elliot"),
        new(DevelopmentSeedIds.HallId(6), "Gertrude Stein House", "Central Park", "stein"),
        new(DevelopmentSeedIds.HallId(7), "Lester and Barbara Rice House", "Central Park", "rice"),
        new(DevelopmentSeedIds.HallId(8), "Sarah B. Dorn House", "Central Park", "dorn"),
        new(DevelopmentSeedIds.HallId(9), "Reed-Coit House", "The North Side", "reed-coit"),
        new(DevelopmentSeedIds.HallId(10), "F. Scott Fitzgerald House", "The North Side", "fitz"),
        new(DevelopmentSeedIds.HallId(11), "Willa Cather House", "The North Side", "cather"),
        new(DevelopmentSeedIds.HallId(12), "James Baldwin House", "The North Side", "baldwin"),
        new(DevelopmentSeedIds.HallId(13), "William Faulkner House", "The North Side", "faulkner")
    ];

    private static IReadOnlyList<SectionFixture> SectionFixtures() =>
    [
        new(DevelopmentSeedIds.SectionId(1), DevelopmentSeedIds.HallId(1), "Floor 1 North", 1, "Fesenmyer Floor 1 North"),
        new(DevelopmentSeedIds.SectionId(2), DevelopmentSeedIds.HallId(1), "Floor 1 South", 1, "Fesenmyer Floor 1 South"),
        new(DevelopmentSeedIds.SectionId(3), DevelopmentSeedIds.HallId(2), "Floor 1 North", 1, "Livingston Alexander Floor 1 North"),
        new(DevelopmentSeedIds.SectionId(4), DevelopmentSeedIds.HallId(2), "Floor 1 South", 1, "Livingston Alexander Floor 1 South"),
        new(DevelopmentSeedIds.SectionId(5), DevelopmentSeedIds.HallId(1), "Floor 2 North", 2, "Fesenmyer Floor 2 North"),
        new(DevelopmentSeedIds.SectionId(6), DevelopmentSeedIds.HallId(1), "Floor 2 South", 2, "Fesenmyer Floor 2 South"),
        new(DevelopmentSeedIds.SectionId(7), DevelopmentSeedIds.HallId(1), "Floor 3 North", 3, "Fesenmyer Floor 3 North"),
        new(DevelopmentSeedIds.SectionId(8), DevelopmentSeedIds.HallId(1), "Floor 3 South", 3, "Fesenmyer Floor 3 South"),
        new(DevelopmentSeedIds.SectionId(9), DevelopmentSeedIds.HallId(2), "Floor 2 North", 2, "Livingston Alexander Floor 2 North"),
        new(DevelopmentSeedIds.SectionId(10), DevelopmentSeedIds.HallId(2), "Floor 2 South", 2, "Livingston Alexander Floor 2 South"),
        new(DevelopmentSeedIds.SectionId(11), DevelopmentSeedIds.HallId(2), "Floor 3 North", 3, "Livingston Alexander Floor 3 North"),
        new(DevelopmentSeedIds.SectionId(12), DevelopmentSeedIds.HallId(2), "Floor 3 South", 3, "Livingston Alexander Floor 3 South"),
        new(DevelopmentSeedIds.SectionId(13), DevelopmentSeedIds.HallId(3), "Hemingway Town Houses", null, "Hemingway Town Houses"),
        new(DevelopmentSeedIds.SectionId(14), DevelopmentSeedIds.HallId(4), "Melville Town Houses", null, "Melville Town Houses"),
        new(DevelopmentSeedIds.SectionId(15), DevelopmentSeedIds.HallId(5), "Eliot Town Houses", null, "Eliot Town Houses"),
        new(DevelopmentSeedIds.SectionId(16), DevelopmentSeedIds.HallId(6), "Stein Town Houses", null, "Stein Town Houses"),
        new(DevelopmentSeedIds.SectionId(17), DevelopmentSeedIds.HallId(7), "Floor 1", 1, "Rice Floor 1"),
        new(DevelopmentSeedIds.SectionId(18), DevelopmentSeedIds.HallId(7), "Floor 2", 2, "Rice Floor 2"),
        new(DevelopmentSeedIds.SectionId(19), DevelopmentSeedIds.HallId(7), "Floor 3", 3, "Rice Floor 3"),
        new(DevelopmentSeedIds.SectionId(20), DevelopmentSeedIds.HallId(8), "Floor 1", 1, "Dorn Floor 1"),
        new(DevelopmentSeedIds.SectionId(21), DevelopmentSeedIds.HallId(8), "Floor 2", 2, "Dorn Floor 2"),
        new(DevelopmentSeedIds.SectionId(22), DevelopmentSeedIds.HallId(8), "Floor 3", 3, "Dorn Floor 3"),
        new(DevelopmentSeedIds.SectionId(23), DevelopmentSeedIds.HallId(9), "Floor 1", 1, "Reed-Coit Floor 1"),
        new(DevelopmentSeedIds.SectionId(24), DevelopmentSeedIds.HallId(9), "Floor 2", 2, "Reed-Coit Floor 2"),
        new(DevelopmentSeedIds.SectionId(25), DevelopmentSeedIds.HallId(9), "Floor 3", 3, "Reed-Coit Floor 3"),
        new(DevelopmentSeedIds.SectionId(26), DevelopmentSeedIds.HallId(10), "Floor 1", 1, "Fitzgerald Floor 1"),
        new(DevelopmentSeedIds.SectionId(27), DevelopmentSeedIds.HallId(10), "Floor 2", 2, "Fitzgerald Floor 2"),
        new(DevelopmentSeedIds.SectionId(28), DevelopmentSeedIds.HallId(10), "Floor 3", 3, "Fitzgerald Floor 3"),
        new(DevelopmentSeedIds.SectionId(29), DevelopmentSeedIds.HallId(11), "Floor 1", 1, "Cather Floor 1"),
        new(DevelopmentSeedIds.SectionId(30), DevelopmentSeedIds.HallId(11), "Floor 2", 2, "Cather Floor 2"),
        new(DevelopmentSeedIds.SectionId(31), DevelopmentSeedIds.HallId(11), "Floor 3", 3, "Cather Floor 3"),
        new(DevelopmentSeedIds.SectionId(32), DevelopmentSeedIds.HallId(12), "Floor 1", 1, "Baldwin Floor 1"),
        new(DevelopmentSeedIds.SectionId(33), DevelopmentSeedIds.HallId(12), "Floor 2", 2, "Baldwin Floor 2"),
        new(DevelopmentSeedIds.SectionId(34), DevelopmentSeedIds.HallId(13), "Floor 1", 1, "Faulkner Floor 1"),
        new(DevelopmentSeedIds.SectionId(35), DevelopmentSeedIds.HallId(13), "Floor 2", 2, "Faulkner Floor 2")
    ];

    private sealed record HallFixture(Guid Id, string Name, string Community, string CatalogHouseCode);
    private sealed record SectionFixture(Guid Id, Guid HallId, string Name, int? Floor, string RaLabel);
    private sealed record AssignmentFixture(Guid HallId, Guid? SectionId);
    private sealed record StaffFixture(
        Guid Id,
        string UniversityUserId,
        string Email,
        string DisplayName,
        UserRole Role,
        IReadOnlyCollection<AssignmentFixture> Assignments);
    private sealed record StudentFixture(
        Guid Id,
        string UniversityUserId,
        string Email,
        string DisplayName,
        Guid SectionId);
}
