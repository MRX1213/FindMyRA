using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using HousingApp.Api.Controllers;
using HousingApp.Application;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using HousingApp.Infrastructure.Migrations;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace HousingApp.Tests.Integration;

public class Phase2IntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public Phase2IntegrationTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> ClientForAsync(Guid userId)
    {
        var client = _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<HousingDbContext>().UsersSet.AsNoTracking().SingleAsync(u => u.Id == userId);
        string token;
        if (user.IsOwner)
        {
            var request = await client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email = user.Email });
            request.EnsureSuccessStatusCode();
            using var challenge = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
            var verified = await client.PostAsJsonAsync("/api/v1/auth/email-code/verify", new
            {
                email = user.Email,
                challengeId = challenge.RootElement.GetProperty("challengeId").GetGuid(),
                code = _factory.LoginCodeEmailSender.CodeFor(user.Email)
            });
            verified.EnsureSuccessStatusCode();
            token = (await verified.Content.ReadFromJsonAsync<HousingApp.Application.DTOs.Auth.TokenResponse>())!.AccessToken;
        }
        else
            token = await TestAuthHelper.LoginAsync(client, userId);
        TestAuthHelper.SetBearerToken(client, token);
        return client;
    }

    private async Task<Guid> CreateRaInNorthAAsync()
    {
        var id = Guid.NewGuid();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var now = DateTimeOffset.UtcNow;
        db.UsersSet.Add(new User
        {
            Id = id,
            UniversityUserId = $"test-{id:N}",
            Email = $"test-{id:N}@example.edu",
            DisplayName = "Test North A RA",
            Role = UserRole.RA,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.StaffAssignmentsSet.Add(new StaffAssignment
        {
            Id = Guid.NewGuid(),
            UserId = id,
            ResidenceHallId = DevelopmentSeedIds.NorthHallId,
            SectionId = DevelopmentSeedIds.NorthSectionAId,
            StartsAt = now.AddDays(-1),
            EndsAt = now.AddDays(1),
            Status = AssignmentStatus.Active
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task<Guid> CreateStudentInSectionAsync(Guid? sectionId = null)
    {
        var id = Guid.NewGuid();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var now = DateTimeOffset.UtcNow;
        db.UsersSet.Add(new User
        {
            Id = id,
            UniversityUserId = $"student-{id:N}",
            Email = $"student-{id:N}@example.edu",
            DisplayName = "Test Student",
            Role = UserRole.Student,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.HousingAssignmentsSet.Add(new HousingAssignment
        {
            Id = Guid.NewGuid(),
            UserId = id,
            SectionId = sectionId ?? DevelopmentSeedIds.NorthSectionAId,
            StartsAt = now.AddDays(-1),
            EndsAt = now.AddDays(1),
            Status = AssignmentStatus.Active
        });
        await db.SaveChangesAsync();
        return id;
    }

    [Fact]
    public async Task Development_seed_exposes_the_Pitt_Bradford_residential_layout_and_staffing()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/v1/auth/dev/users");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var users = document.RootElement.EnumerateArray().ToList();

        Assert.Equal(3, users.Count(user => user.GetProperty("role").GetString() == "RD"));
        Assert.Equal(35, users.Count(user =>
            user.GetProperty("role").GetString() == "RA" &&
            user.GetProperty("displayName").GetString()!.StartsWith("Dev RA ", StringComparison.Ordinal)));
        Assert.Contains(users, user => user.GetProperty("displayName").GetString() == "Dev RA Fesenmyer Floor 1 North");
        Assert.Contains(users, user => user.GetProperty("displayName").GetString() == "Dev RA Stein Town Houses");
        Assert.Contains(users, user => user.GetProperty("displayName").GetString() == "Dev RA Faulkner Floor 2");
        Assert.Contains(users, user => user.GetProperty("displayName").GetString() == "Dev RD North Side");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        Assert.Equal(13, await db.ResidenceHalls.CountAsync(hall => hall.IsActive));
        Assert.Equal(35, await db.SectionsSet.CountAsync(section => section.IsActive));
        Assert.Equal(2, await db.ResidenceHalls.CountAsync(hall =>
            EF.Property<string>(hall, "ResidentialCommunity") == "First Year Quad"));
        Assert.Equal(6, await db.ResidenceHalls.CountAsync(hall =>
            EF.Property<string>(hall, "ResidentialCommunity") == "Central Park"));
        Assert.Equal(5, await db.ResidenceHalls.CountAsync(hall =>
            EF.Property<string>(hall, "ResidentialCommunity") == "The North Side"));
    }

    [Fact]
    public void Development_seed_preserves_legacy_account_ids_when_expanding_fixtures()
    {
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111101"), DevelopmentSeedIds.HousingAdminId);
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111103"), DevelopmentSeedIds.RaNorthAId);
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111108"), DevelopmentSeedIds.RaSouthAId);
        Assert.Equal(Guid.Parse("33333333-3333-3333-3333-333333333301"), DevelopmentSeedIds.NorthHallId);
        Assert.Equal(Guid.Parse("44444444-4444-4444-4444-444444444401"), DevelopmentSeedIds.NorthSectionAId);
    }

    [Fact]
    public async Task Development_seed_repairs_partial_and_expired_staff_fixtures()
    {
        var options = new DbContextOptionsBuilder<HousingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new HousingDbContext(options);
        var now = DateTimeOffset.UtcNow;
        db.UsersSet.Add(new User
        {
            Id = Guid.NewGuid(),
            UniversityUserId = "partial-user",
            Email = "partial@example.edu",
            DisplayName = "Existing partial user",
            Role = UserRole.Student,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        });
        await db.SaveChangesAsync();

        DevelopmentSeedData.Seed(db);

        var raIds = Enumerable.Range(1, 35).Select(DevelopmentSeedIds.RaId).ToArray();
        Assert.Equal(35, await db.UsersSet.CountAsync(user => raIds.Contains(user.Id)));
        Assert.Equal(3, await db.UsersSet.CountAsync(user =>
            user.Id == DevelopmentSeedIds.RdId ||
            user.Id == DevelopmentSeedIds.RdNorthHallId ||
            user.Id == DevelopmentSeedIds.RdSouthHallId));
        Assert.Equal(13, await db.ResidenceHalls.CountAsync());
        Assert.Equal(35, await db.SectionsSet.CountAsync());

        var ra = await db.UsersSet.FindAsync(DevelopmentSeedIds.RaNorthBId);
        Assert.NotNull(ra);
        ra.Role = UserRole.Student;
        ra.IsActive = false;
        var preference = await db.NotificationPreferences.FindAsync(DevelopmentSeedIds.RaNorthBId);
        Assert.NotNull(preference);
        db.NotificationPreferences.Remove(preference);
        var assignment = await db.StaffAssignmentsSet.SingleAsync(item =>
            item.UserId == DevelopmentSeedIds.RaNorthBId);
        assignment.EndsAt = now.AddMinutes(-1);
        var legacyNorthB = await db.UsersSet.FindAsync(DevelopmentSeedIds.RaNorthBId);
        var legacySouthA = await db.UsersSet.FindAsync(DevelopmentSeedIds.RaSouthAId);
        var legacySouthB = await db.UsersSet.FindAsync(DevelopmentSeedIds.RaSouthBId);
        Assert.NotNull(legacyNorthB);
        Assert.NotNull(legacySouthA);
        Assert.NotNull(legacySouthB);
        legacyNorthB.UniversityUserId = "ra003";
        legacyNorthB.Email = "dev.ra.northb@example.edu";
        legacySouthA.UniversityUserId = "ra004";
        legacySouthA.Email = "dev.ra.southa@example.edu";
        legacySouthB.UniversityUserId = "ra002";
        legacySouthB.Email = "dev.ra.southb@example.edu";
        var toiletPaper = await db.SupplyItems.FindAsync(DevelopmentSeedIds.ToiletPaperId);
        Assert.NotNull(toiletPaper);
        toiletPaper.DefaultMaximumQuantity = 2;
        await db.SaveChangesAsync();

        DevelopmentSeedData.Seed(db);
        await db.Entry(ra).ReloadAsync();
        Assert.Equal(UserRole.RA, ra.Role);
        Assert.True(ra.IsActive);
        Assert.NotNull(await db.NotificationPreferences.FindAsync(DevelopmentSeedIds.RaNorthBId));
        Assert.Equal("ra002", legacyNorthB.UniversityUserId);
        Assert.Equal("ra003", legacySouthA.UniversityUserId);
        Assert.Equal("ra004", legacySouthB.UniversityUserId);
        await db.Entry(toiletPaper).ReloadAsync();
        Assert.Equal(10, toiletPaper.DefaultMaximumQuantity);
        Assert.True(await db.StaffAssignmentsSet.AnyAsync(item =>
            item.UserId == DevelopmentSeedIds.RaNorthBId &&
            item.Status == AssignmentStatus.Active &&
            item.StartsAt <= DateTimeOffset.UtcNow &&
            (item.EndsAt == null || item.EndsAt > DateTimeOffset.UtcNow)));
    }

    [Fact]
    public async Task Student_can_list_catalog_and_create_supply_request_for_active_section()
    {
        var studentId = await CreateStudentInSectionAsync();
        using var client = await ClientForAsync(studentId);
        var catalogResponse = await client.GetAsync("/api/v1/supply-items");
        Assert.Equal(HttpStatusCode.OK, catalogResponse.StatusCode);
        using var catalogDocument = JsonDocument.Parse(await catalogResponse.Content.ReadAsStringAsync());
        var catalog = catalogDocument.RootElement;
        Assert.Equal(3, catalog.GetArrayLength());
        var toiletPaper = Assert.Single(catalog.EnumerateArray(), item =>
            item.GetProperty("name").GetString() == "Toilet Paper");
        Assert.Equal(10, toiletPaper.GetProperty("defaultMaximumQuantity").GetInt32());
        Assert.Contains(catalog.EnumerateArray(), item => item.GetProperty("name").GetString() == "Small Trash Bags");
        Assert.Contains(catalog.EnumerateArray(), item => item.GetProperty("name").GetString() == "Large Trash Bags");

        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[] { new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 10 } },
            notes = "  Please leave at the desk.  "
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal(studentId.ToString(), root.GetProperty("studentId").GetString());
        Assert.Equal(DevelopmentSeedIds.NorthSectionAId.ToString(), root.GetProperty("sectionId").GetString());
        Assert.Equal("Submitted", root.GetProperty("status").GetString());
        Assert.Equal("Please leave at the desk.", root.GetProperty("notes").GetString());
        Assert.Equal("Toilet Paper", root.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal(10, root.GetProperty("items")[0].GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Student_can_create_request_with_multiple_catalog_items()
    {
        var studentId = await CreateStudentInSectionAsync();
        using var client = await ClientForAsync(studentId);
        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 },
                new { supplyItemId = DevelopmentSeedIds.SmallTrashBagsId, quantity = 2 }
            },
            notes = "Two products"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, document.RootElement.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Supply_request_rejects_non_positive_or_over_maximum_quantity(int quantity)
    {
        var studentId = await CreateStudentInSectionAsync();
        using var client = await ClientForAsync(studentId);
        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[] { new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity } },
            notes = (string?)null
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("INVALID_SUPPLY_ITEMS", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Supply_request_rejects_unknown_catalog_item()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[] { new { supplyItemId = Guid.NewGuid(), quantity = 1 } },
            notes = (string?)null
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("INVALID_SUPPLY_ITEMS", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Supply_request_rejects_excessive_items_and_notes_before_database_work()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var tooManyItemsResponse = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = Enumerable.Range(0, 21)
                .Select(_ => new { supplyItemId = Guid.NewGuid(), quantity = 1 })
                .ToArray(),
            notes = (string?)null
        });
        Assert.Equal(HttpStatusCode.BadRequest, tooManyItemsResponse.StatusCode);
        Assert.Contains("SUPPLY_REQUEST_TOO_LARGE", await tooManyItemsResponse.Content.ReadAsStringAsync());

        var longNotesResponse = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[] { new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 } },
            notes = new string('x', 501)
        });
        Assert.Equal(HttpStatusCode.BadRequest, longNotesResponse.StatusCode);
        Assert.Contains("SUPPLY_NOTES_TOO_LONG", await longNotesResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Supply_request_rejects_database_unsafe_control_characters_in_notes()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[] { new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 } },
            notes = "Front desk\u0000'); DROP TABLE supply_items; --"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("SUPPLY_NOTES_INVALID_CHARACTERS", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("' OR '1'='1' --")]
    [InlineData("' UNION SELECT NULL --")]
    [InlineData("admin'/**/OR/**/1=1--")]
    [InlineData("'); DROP TABLE supply_items; --")]
    [InlineData("'; SELECT pg_sleep(10); --")]
    [InlineData("1; UPDATE supply_items SET \"IsActive\" = false; --")]
    public async Task Supply_request_treats_sql_injection_patterns_as_literal_notes(string payload)
    {
        var studentId = await CreateStudentInSectionAsync();
        using var client = await ClientForAsync(studentId);
        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[] { new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 } },
            notes = payload
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(payload, document.RootElement.GetProperty("notes").GetString());

        var catalogResponse = await client.GetAsync("/api/v1/supply-items");
        Assert.Equal(HttpStatusCode.OK, catalogResponse.StatusCode);
        using var catalogDocument = JsonDocument.Parse(await catalogResponse.Content.ReadAsStringAsync());
        Assert.Equal(3, catalogDocument.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task Supply_request_daily_limit_allows_one_request_per_student_account()
    {
        var studentId = await CreateStudentInSectionAsync();
        using var client = await ClientForAsync(studentId);
        var payload = new
        {
            items = new[] { new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 } },
            notes = (string?)null
        };

        var first = await client.PostAsJsonAsync("/api/v1/supply-requests", payload);
        var second = await client.PostAsJsonAsync("/api/v1/supply-requests", payload);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Contains("SUPPLY_REQUEST_DAILY_LIMIT_REACHED", await second.Content.ReadAsStringAsync());
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        Assert.Equal(1, await db.SupplyRequestsSet.CountAsync(request => request.StudentId == studentId));
    }

    [Fact]
    public async Task Supply_request_weekly_limit_counts_all_requests_for_the_student_account()
    {
        var studentId = await CreateStudentInSectionAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            db.SupplyRequestsSet.AddRange(
                CreateHistoricalRequest(studentId, new DateTimeOffset(2026, 7, 29, 12, 0, 0, TimeSpan.Zero)),
                CreateHistoricalRequest(studentId, new DateTimeOffset(2026, 7, 30, 12, 0, 0, TimeSpan.Zero)));
            await db.SaveChangesAsync();
        }

        using var client = await ClientForAsync(studentId);
        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[] { new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 } },
            notes = (string?)null
        });

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Contains("SUPPLY_REQUEST_WEEKLY_LIMIT_REACHED", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Supply_request_limits_are_isolated_between_student_accounts()
    {
        var firstStudentId = await CreateStudentInSectionAsync();
        var secondStudentId = await CreateStudentInSectionAsync();
        using var firstClient = await ClientForAsync(firstStudentId);
        using var secondClient = await ClientForAsync(secondStudentId);
        var payload = new
        {
            items = new[] { new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 } },
            notes = (string?)null
        };

        var first = await firstClient.PostAsJsonAsync("/api/v1/supply-requests", payload);
        var second = await secondClient.PostAsJsonAsync("/api/v1/supply-requests", payload);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    [Fact]
    public async Task Supply_request_retry_after_uses_the_later_weekly_reset_when_both_limits_are_reached()
    {
        var studentId = await CreateStudentInSectionAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            db.SupplyRequestsSet.Add(CreateHistoricalRequest(
                studentId,
                new DateTimeOffset(2026, 7, 30, 12, 0, 0, TimeSpan.Zero)));
            await db.SaveChangesAsync();
        }

        using var client = await ClientForAsync(studentId);
        var body = new
        {
            Notes = "Second request this ISO week",
            Items = new[] { new { SupplyItemId = DevelopmentSeedIds.ToiletPaperId, Quantity = 1 } }
        };
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/supply-requests", body)).StatusCode);

        var rejected = await client.PostAsJsonAsync("/api/v1/supply-requests", body);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        using var document = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
        Assert.Equal("SUPPLY_REQUEST_WEEKLY_LIMIT_REACHED", document.RootElement.GetProperty("code").GetString());
        Assert.Equal(
            new DateTimeOffset(2026, 8, 3, 0, 0, 0, TimeSpan.Zero),
            rejected.Headers.RetryAfter?.Date);
    }

    [Fact]
    public void Supply_request_body_has_a_small_endpoint_specific_size_limit()
    {
        var method = typeof(SupplyRequestsController).GetMethod(nameof(SupplyRequestsController.Create));
        var limit = Assert.Single(method!.GetCustomAttributes(typeof(RequestSizeLimitAttribute), inherit: true))
            as RequestSizeLimitAttribute;

        Assert.NotNull(limit);
        Assert.Equal(16_384, ((IRequestSizeLimitMetadata)limit).MaxRequestBodySize);
    }

    [Fact]
    public void Supply_request_rate_windows_use_UTC_calendar_days_and_ISO_Monday_weeks()
    {
        var instant = new DateTimeOffset(2026, 1, 1, 0, 30, 0, TimeSpan.FromHours(2));

        var windows = SupplyRequestRateLimitPolicy.GetWindows(instant);

        Assert.Equal(new DateTimeOffset(2025, 12, 31, 0, 0, 0, TimeSpan.Zero), windows.DayStartUtc);
        Assert.Equal(new DateTimeOffset(2025, 12, 29, 0, 0, 0, TimeSpan.Zero), windows.WeekStartUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), windows.DayEndUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.Zero), windows.WeekEndUtc);
    }

    [Fact]
    public void Supply_request_rate_windows_reset_exactly_at_UTC_midnight_and_ISO_week_boundary()
    {
        var beforeMonday = SupplyRequestRateLimitPolicy.GetWindows(
            new DateTimeOffset(2026, 8, 2, 23, 59, 59, TimeSpan.Zero));
        var monday = SupplyRequestRateLimitPolicy.GetWindows(
            new DateTimeOffset(2026, 8, 3, 0, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2026, 7, 27, 0, 0, 0, TimeSpan.Zero), beforeMonday.WeekStartUtc);
        Assert.Equal(new DateTimeOffset(2026, 8, 3, 0, 0, 0, TimeSpan.Zero), monday.DayStartUtc);
        Assert.Equal(monday.DayStartUtc, monday.WeekStartUtc);
    }

    [Fact]
    public void Supply_request_ISO_week_resets_at_Monday_UTC_midnight()
    {
        var sunday = SupplyRequestRateLimitPolicy.GetWindows(
            new DateTimeOffset(2026, 7, 26, 23, 59, 59, TimeSpan.Zero));
        var monday = SupplyRequestRateLimitPolicy.GetWindows(
            new DateTimeOffset(2026, 7, 27, 0, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2026, 7, 20, 0, 0, 0, TimeSpan.Zero), sunday.WeekStartUtc);
        Assert.Equal(new DateTimeOffset(2026, 7, 27, 0, 0, 0, TimeSpan.Zero), monday.WeekStartUtc);
        Assert.Equal(monday.DayStartUtc, monday.WeekStartUtc);
    }

    [Fact]
    public void Supply_request_notes_have_a_database_length_constraint()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var property = db.Model.FindEntityType(typeof(SupplyRequest))!
            .FindProperty(nameof(SupplyRequest.Notes));

        Assert.NotNull(property);
        Assert.Equal(500, property.GetMaxLength());
    }

    [Fact]
    public void Supply_notes_migration_preflights_legacy_oversized_values()
    {
        var migration = new HardenSupplyRequestText();
        var builder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");
        var up = typeof(HardenSupplyRequestText).GetMethod(
            "Up",
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(up);
        up.Invoke(migration, [builder]);
        var guard = Assert.IsType<SqlOperation>(builder.Operations[0]);
        Assert.Contains("char_length(\"Notes\") > 500", guard.Sql);
        Assert.Contains("RAISE EXCEPTION", guard.Sql);
    }

    [Fact]
    public void RA_group_limit_migration_backfills_and_enforces_a_partial_unique_index()
    {
        var migration = new EnforceRaGroupLimit();
        var builder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");
        var up = typeof(EnforceRaGroupLimit).GetMethod(
            "Up",
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(up);
        up.Invoke(migration, [builder]);
        var backfill = Assert.IsType<SqlOperation>(builder.Operations[1]);
        Assert.Contains("u.\"Role\" = 'RA'", backfill.Sql);
        Assert.Contains("HAVING COUNT(*) > 1", backfill.Sql);
        Assert.Contains("RAISE EXCEPTION", backfill.Sql);
        var index = Assert.IsType<CreateIndexOperation>(builder.Operations[2]);
        Assert.True(index.IsUnique);
        Assert.Contains("\"LimitedRaCreatorUserId\" IS NOT NULL", index.Filter);
        Assert.Contains("\"IsActive\" = TRUE", index.Filter);
    }

    [Fact]
    public async Task Supply_request_creation_is_student_only_with_clear_forbidden_response()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[] { new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 } },
            notes = (string?)null
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("SUPPLY_REQUEST_STUDENT_ONLY", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Assigned_RA_can_open_and_fulfill_a_visible_supply_request()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);

        var detailResponse = await client.GetAsync(
            $"/api/v1/supply-requests/{DevelopmentSeedIds.SampleRequest1Id}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        using var detailDocument = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        Assert.Equal("Submitted", detailDocument.RootElement.GetProperty("status").GetString());
        Assert.Equal(2, detailDocument.RootElement.GetProperty("items").GetArrayLength());

        var fulfillResponse = await client.PutAsync(
            $"/api/v1/supply-requests/{DevelopmentSeedIds.SampleRequest1Id}/fulfillment",
            content: null);

        Assert.Equal(HttpStatusCode.OK, fulfillResponse.StatusCode);
        using var fulfilledDocument = JsonDocument.Parse(await fulfillResponse.Content.ReadAsStringAsync());
        Assert.Equal("Completed", fulfilledDocument.RootElement.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.String, fulfilledDocument.RootElement.GetProperty("completedAt").ValueKind);
    }

    [Fact]
    public async Task Assigned_RA_can_list_and_complete_an_RD_task()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);

        var listResponse = await client.GetAsync("/api/v1/tasks");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using var listDocument = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        var task = Assert.Single(listDocument.RootElement.EnumerateArray(), item =>
            item.GetProperty("title").GetString() == "Inspect North A common area");
        Assert.Equal("Open", task.GetProperty("status").GetString());
        var taskId = task.GetProperty("id").GetGuid();

        var completeResponse = await client.PutAsync(
            $"/api/v1/tasks/{taskId}/completion",
            content: null);
        Assert.Equal(HttpStatusCode.OK, completeResponse.StatusCode);
        using var completedDocument = JsonDocument.Parse(await completeResponse.Content.ReadAsStringAsync());
        Assert.Equal("Completed", completedDocument.RootElement.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.String, completedDocument.RootElement.GetProperty("completedAt").ValueKind);
    }

    [Fact]
    public async Task Conversation_member_lists_and_sends_messages_in_seeded_direct_chat()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var conversationsResponse = await client.GetAsync("/api/v1/conversations");
        Assert.Equal(HttpStatusCode.OK, conversationsResponse.StatusCode);
        using var conversationsDocument = JsonDocument.Parse(await conversationsResponse.Content.ReadAsStringAsync());
        var directConversation = Assert.Single(conversationsDocument.RootElement.EnumerateArray(), conversation =>
            conversation.GetProperty("id").GetString() == DevelopmentSeedIds.DirectConversationId.ToString());
        Assert.Equal(
            "Hi RA, I have a question about supplies.",
            directConversation.GetProperty("lastMessage").GetProperty("body").GetString());

        var postResponse = await client.PostAsJsonAsync(
            $"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages",
            new { body = "  Can I pick these up today?  " });
        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);
        using var postDocument = JsonDocument.Parse(await postResponse.Content.ReadAsStringAsync());
        Assert.Equal("Can I pick these up today?", postDocument.RootElement.GetProperty("body").GetString());

        var listResponse = await client.GetAsync($"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using var listDocument = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        Assert.Contains(listDocument.RootElement.EnumerateArray(), message =>
            message.GetProperty("body").GetString() == "Can I pick these up today?");

        var invalidPageResponse = await client.GetAsync(
            $"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages?pageSize=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageResponse.StatusCode);
    }

    [Fact]
    public async Task Creating_a_student_account_with_a_housing_assignment_creates_a_direct_chat_with_the_assigned_RA()
    {
        var studentId = await CreateStudentInSectionAsync();
        Guid provisionedConversationId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var provisionedConversation = await db.ConversationsSet
                .Include(conversation => conversation.Members)
                .SingleAsync(conversation =>
                    conversation.DirectStudentId == studentId &&
                    conversation.DirectRaId == DevelopmentSeedIds.RaNorthAId);
            provisionedConversationId = provisionedConversation.Id;
            Assert.True(provisionedConversation.IsActive);
            Assert.Equal(DevelopmentSeedIds.NorthSectionAId, provisionedConversation.SectionId);
            Assert.Equal(
                new[] { DevelopmentSeedIds.RaNorthAId, studentId }.Order().ToArray(),
                provisionedConversation.Members
                    .Where(member => member.LeftAt == null)
                    .Select(member => member.UserId)
                    .Order()
                    .ToArray());

            db.EnsureStudentRaConversations();
            Assert.Equal(1, await db.ConversationsSet.CountAsync(conversation =>
                conversation.DirectStudentId == studentId &&
                conversation.DirectRaId == DevelopmentSeedIds.RaNorthAId));
        }

        using var studentClient = await ClientForAsync(studentId);

        var studentListResponse = await studentClient.GetAsync("/api/v1/conversations");
        studentListResponse.EnsureSuccessStatusCode();
        using var studentList = JsonDocument.Parse(await studentListResponse.Content.ReadAsStringAsync());
        var directChat = Assert.Single(studentList.RootElement.EnumerateArray(), conversation =>
            conversation.GetProperty("type").GetString() == "Direct" &&
            conversation.GetProperty("title").GetString() == "Dev RA Fesenmyer Floor 1 North");
        Assert.Equal(
            "Dev RA Fesenmyer Floor 1 North",
            directChat.GetProperty("title").GetString());
        var conversationId = directChat.GetProperty("id").GetGuid();
        Assert.Equal(provisionedConversationId, conversationId);

        using var raClient = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        var raListResponse = await raClient.GetAsync("/api/v1/conversations");
        raListResponse.EnsureSuccessStatusCode();
        using var raList = JsonDocument.Parse(await raListResponse.Content.ReadAsStringAsync());
        var raChat = Assert.Single(raList.RootElement.EnumerateArray(), conversation =>
            conversation.GetProperty("id").GetGuid() == conversationId);
        Assert.Equal("Test Student", raChat.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Student_conversation_list_removes_a_direct_chat_when_the_RA_assignment_ends()
    {
        var raId = await CreateRaInNorthAAsync();
        var studentId = await CreateStudentInSectionAsync();
        Guid conversationId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            conversationId = await db.ConversationsSet
                .Where(conversation => conversation.Type == ConversationType.Direct && conversation.IsActive)
                .Where(conversation => conversation.Members.Any(member =>
                    member.UserId == studentId && member.LeftAt == null))
                .Where(conversation => conversation.Members.Any(member =>
                    member.UserId == raId && member.LeftAt == null))
                .Select(conversation => conversation.Id)
                .SingleAsync();

            using (db.SuppressStudentRaConversationProvisioning())
            {
                var assignment = await db.StaffAssignmentsSet.SingleAsync(item =>
                    item.UserId == raId && item.SectionId == DevelopmentSeedIds.NorthSectionAId &&
                    item.Status == AssignmentStatus.Active);
                assignment.Status = AssignmentStatus.Ended;
                assignment.EndsAt = DateTimeOffset.UtcNow.AddMinutes(-1);
                await db.SaveChangesAsync();
            }
        }

        using var studentClient = await ClientForAsync(studentId);
        var sendResponse = await studentClient.PostAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/messages",
            new { body = "Can the former RA still see this?" });
        Assert.Equal(HttpStatusCode.NotFound, sendResponse.StatusCode);

        var response = await studentClient.GetAsync("/api/v1/conversations");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(document.RootElement.EnumerateArray(), conversation =>
            conversation.GetProperty("id").GetGuid() == conversationId);
    }

    [Fact]
    public async Task Conversation_non_member_cannot_list_or_send_messages()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.Student4Id);
        var listResponse = await client.GetAsync($"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages");
        Assert.Equal(HttpStatusCode.Forbidden, listResponse.StatusCode);
        var sendResponse = await client.PostAsJsonAsync(
            $"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages",
            new { body = "Not a member" });
        Assert.Equal(HttpStatusCode.Forbidden, sendResponse.StatusCode);
    }

    [Fact]
    public async Task Student_cannot_create_section_group()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var response = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "Student-created group"
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RA_group_options_expose_only_assigned_sections_and_group_limit_state()
    {
        var raId = await CreateRaInNorthAAsync();
        using var client = await ClientForAsync(raId);

        var initialResponse = await client.GetAsync("/api/v1/conversations/section-group-options");
        Assert.Equal(HttpStatusCode.OK, initialResponse.StatusCode);
        using var initialDocument = JsonDocument.Parse(await initialResponse.Content.ReadAsStringAsync());
        Assert.True(initialDocument.RootElement.GetProperty("canCreateGroup").GetBoolean());
        var section = Assert.Single(initialDocument.RootElement.GetProperty("sections").EnumerateArray());
        Assert.Equal(DevelopmentSeedIds.NorthSectionAId, section.GetProperty("id").GetGuid());

        var createResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "North A floor group"
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var limitedResponse = await client.GetAsync("/api/v1/conversations/section-group-options");
        limitedResponse.EnsureSuccessStatusCode();
        using var limitedDocument = JsonDocument.Parse(await limitedResponse.Content.ReadAsStringAsync());
        Assert.False(limitedDocument.RootElement.GetProperty("canCreateGroup").GetBoolean());
        Assert.Equal(1, limitedDocument.RootElement.GetProperty("activeGroupCount").GetInt32());
        Assert.Equal(1, limitedDocument.RootElement.GetProperty("groupLimit").GetInt32());
    }

    [Fact]
    public async Task RA_can_create_only_one_active_section_group()
    {
        var raId = await CreateRaInNorthAAsync();
        using var client = await ClientForAsync(raId);

        var wrongSectionResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionBId,
            title = "Wrong section group"
        });
        Assert.Equal(HttpStatusCode.Forbidden, wrongSectionResponse.StatusCode);

        var firstResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "My North A group"
        });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var secondResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "Second North A group"
        });
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
        Assert.Contains("RA_GROUP_LIMIT_REACHED", await secondResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RD_can_create_multiple_groups_only_in_assigned_halls()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.RdNorthHallId);

        var optionsResponse = await client.GetAsync("/api/v1/conversations/section-group-options");
        optionsResponse.EnsureSuccessStatusCode();
        using var optionsDocument = JsonDocument.Parse(await optionsResponse.Content.ReadAsStringAsync());
        Assert.True(optionsDocument.RootElement.GetProperty("canCreateGroup").GetBoolean());
        Assert.Equal(10, optionsDocument.RootElement.GetProperty("sections").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, optionsDocument.RootElement.GetProperty("groupLimit").ValueKind);

        var firstResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.SectionId(13),
            title = "Hemingway announcements"
        });
        var secondResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.SectionId(17),
            title = "Rice events"
        });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);

        var outOfHallResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "Out of scope"
        });
        Assert.Equal(HttpStatusCode.Forbidden, outOfHallResponse.StatusCode);
    }

    [Fact]
    public async Task First_Year_Quad_RD_group_includes_all_assigned_students_on_creation()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.RdId);
        var createResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.SouthSectionAId,
            title = "South A welcome group"
        });
        createResponse.EnsureSuccessStatusCode();
        using var createDocument = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var conversationId = createDocument.RootElement.GetProperty("id").GetGuid();

        var rosterResponse = await client.GetAsync($"/api/v1/conversations/{conversationId}/members");
        Assert.Equal(HttpStatusCode.OK, rosterResponse.StatusCode);
        using var rosterDocument = JsonDocument.Parse(await rosterResponse.Content.ReadAsStringAsync());
        Assert.Contains(rosterDocument.RootElement.GetProperty("members").EnumerateArray(), member =>
            member.GetProperty("id").GetGuid() == DevelopmentSeedIds.Student4Id);
        Assert.DoesNotContain(rosterDocument.RootElement.GetProperty("eligibleStudents").EnumerateArray(), student =>
            student.GetProperty("id").GetGuid() == DevelopmentSeedIds.Student4Id);
    }

    [Fact]
    public async Task Group_manager_can_list_current_members_and_newly_eligible_students()
    {
        var raId = await CreateRaInNorthAAsync();
        using var client = await ClientForAsync(raId);
        var createResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "Roster test"
        });
        createResponse.EnsureSuccessStatusCode();
        using var createDocument = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var conversationId = createDocument.RootElement.GetProperty("id").GetGuid();

        var rosterResponse = await client.GetAsync($"/api/v1/conversations/{conversationId}/members");
        Assert.Equal(HttpStatusCode.OK, rosterResponse.StatusCode);
        using var rosterDocument = JsonDocument.Parse(await rosterResponse.Content.ReadAsStringAsync());
        Assert.Contains(rosterDocument.RootElement.GetProperty("members").EnumerateArray(), member =>
            member.GetProperty("id").GetGuid() == raId && member.GetProperty("isModerator").GetBoolean());
        Assert.Contains(rosterDocument.RootElement.GetProperty("members").EnumerateArray(), member =>
            member.GetProperty("id").GetGuid() == DevelopmentSeedIds.Student3Id);
        Assert.DoesNotContain(rosterDocument.RootElement.GetProperty("eligibleStudents").EnumerateArray(), student =>
            student.GetProperty("id").GetGuid() == DevelopmentSeedIds.Student3Id);

        var updatedResponse = await client.GetAsync($"/api/v1/conversations/{conversationId}/members");
        updatedResponse.EnsureSuccessStatusCode();
        using var updatedDocument = JsonDocument.Parse(await updatedResponse.Content.ReadAsStringAsync());
        Assert.Contains(updatedDocument.RootElement.GetProperty("members").EnumerateArray(), member =>
            member.GetProperty("id").GetGuid() == DevelopmentSeedIds.Student3Id);
        Assert.DoesNotContain(updatedDocument.RootElement.GetProperty("eligibleStudents").EnumerateArray(), student =>
            student.GetProperty("id").GetGuid() == DevelopmentSeedIds.Student3Id);
    }

    [Fact]
    public async Task RA_creates_group_and_manages_student_members_in_assigned_section()
    {
        var raId = await CreateRaInNorthAAsync();
        using var raClient = await ClientForAsync(raId);
        var createResponse = await raClient.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "North A Supplies"
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        using var createDocument = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var conversationId = createDocument.RootElement.GetProperty("id").GetGuid();
        Assert.True(createDocument.RootElement.GetProperty("isModerator").GetBoolean());

        var addResponse = await raClient.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/members", new { userId = DevelopmentSeedIds.Student3Id });
        Assert.Equal(HttpStatusCode.NoContent, addResponse.StatusCode);
        using var studentClient = await ClientForAsync(DevelopmentSeedIds.Student3Id);
        var sendResponse = await studentClient.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/messages", new { body = "Joined" });
        Assert.Equal(HttpStatusCode.Created, sendResponse.StatusCode);

        var removeResponse = await raClient.DeleteAsync($"/api/v1/conversations/{conversationId}/members/{DevelopmentSeedIds.Student3Id}");
        Assert.Equal(HttpStatusCode.NoContent, removeResponse.StatusCode);
        var forbiddenAfterRemoval = await studentClient.GetAsync($"/api/v1/conversations/{conversationId}/messages");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAfterRemoval.StatusCode);
    }

    [Fact]
    public async Task Group_members_can_edit_only_messages_they_sent()
    {
        var raId = await CreateRaInNorthAAsync();
        using var raClient = await ClientForAsync(raId);
        var createResponse = await raClient.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "Editable messages"
        });
        createResponse.EnsureSuccessStatusCode();
        using var createDocument = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var conversationId = createDocument.RootElement.GetProperty("id").GetGuid();

        using var studentClient = await ClientForAsync(DevelopmentSeedIds.Student3Id);
        var sendResponse = await studentClient.PostAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/messages",
            new { body = "Original message" });
        Assert.Equal(HttpStatusCode.Created, sendResponse.StatusCode);
        using var sendDocument = JsonDocument.Parse(await sendResponse.Content.ReadAsStringAsync());
        var messageId = sendDocument.RootElement.GetProperty("id").GetGuid();

        var editResponse = await studentClient.PutAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/messages/{messageId}",
            new { body = "Edited message" });
        Assert.Equal(HttpStatusCode.OK, editResponse.StatusCode);
        using var editDocument = JsonDocument.Parse(await editResponse.Content.ReadAsStringAsync());
        Assert.Equal("Edited message", editDocument.RootElement.GetProperty("body").GetString());
        Assert.NotEqual(JsonValueKind.Null, editDocument.RootElement.GetProperty("editedAt").ValueKind);

        var unauthorizedEdit = await raClient.PutAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/messages/{messageId}",
            new { body = "RA changed it" });
        Assert.Equal(HttpStatusCode.Forbidden, unauthorizedEdit.StatusCode);
        Assert.Contains("MESSAGE_EDIT_FORBIDDEN", await unauthorizedEdit.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Different_RA_cannot_manage_group_even_with_same_section_assignment()
    {
        var ownerRaId = await CreateRaInNorthAAsync();
        var otherRaId = await CreateRaInNorthAAsync();
        using var ownerClient = await ClientForAsync(ownerRaId);
        var createResponse = await ownerClient.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "Owner-only management"
        });
        createResponse.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var conversationId = document.RootElement.GetProperty("id").GetGuid();

        using var otherRaClient = await ClientForAsync(otherRaId);
        var response = await otherRaClient.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/members", new { userId = DevelopmentSeedIds.Student2Id });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("GROUP_MANAGEMENT_FORBIDDEN", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RD_manages_any_group_in_assigned_hall()
    {
        var ownerRaId = await CreateRaInNorthAAsync();
        using var raClient = await ClientForAsync(ownerRaId);
        var createResponse = await raClient.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "RD-managed group"
        });
        createResponse.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var conversationId = document.RootElement.GetProperty("id").GetGuid();

        using var rdClient = await ClientForAsync(DevelopmentSeedIds.RdId);
        var listResponse = await rdClient.GetAsync("/api/v1/conversations");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using var listDocument = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        var listedGroup = Assert.Single(listDocument.RootElement.EnumerateArray(), conversation =>
            conversation.GetProperty("id").GetGuid() == conversationId);
        Assert.True(listedGroup.GetProperty("canManageMembers").GetBoolean());

        var rdMessagesResponse = await rdClient.GetAsync($"/api/v1/conversations/{conversationId}/messages");
        Assert.Equal(HttpStatusCode.OK, rdMessagesResponse.StatusCode);
        var rdSendResponse = await rdClient.PostAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/messages",
            new { body = "RD announcement" });
        Assert.Equal(HttpStatusCode.Created, rdSendResponse.StatusCode);

        var addResponse = await rdClient.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/members", new { userId = DevelopmentSeedIds.Student2Id });
        Assert.Equal(HttpStatusCode.NoContent, addResponse.StatusCode);
        var removeResponse = await rdClient.DeleteAsync($"/api/v1/conversations/{conversationId}/members/{DevelopmentSeedIds.Student2Id}");
        Assert.Equal(HttpStatusCode.NoContent, removeResponse.StatusCode);

        var reAddActiveOwner = await rdClient.PostAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/members",
            new { userId = ownerRaId });
        Assert.Equal(HttpStatusCode.NoContent, reAddActiveOwner.StatusCode);
        var removeOwner = await rdClient.DeleteAsync(
            $"/api/v1/conversations/{conversationId}/members/{ownerRaId}");
        Assert.Equal(HttpStatusCode.NoContent, removeOwner.StatusCode);
        var restoreOwner = await rdClient.PostAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/members",
            new { userId = ownerRaId });
        Assert.Equal(HttpStatusCode.NoContent, restoreOwner.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var restoredOwner = await db.ConversationMembersSet.FindAsync(conversationId, ownerRaId);
        Assert.NotNull(restoredOwner);
        Assert.Null(restoredOwner.LeftAt);
        Assert.True(restoredOwner.IsModerator);
    }

    [Fact]
    public async Task Expired_RA_membership_does_not_grant_section_group_message_access()
    {
        var raId = await CreateRaInNorthAAsync();
        using var client = await ClientForAsync(raId);
        var createResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "Expiring RA group"
        });
        createResponse.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var conversationId = document.RootElement.GetProperty("id").GetGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var assignment = await db.StaffAssignmentsSet.SingleAsync(item => item.UserId == raId);
            assignment.EndsAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        var response = await client.GetAsync($"/api/v1/conversations/{conversationId}/messages");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static SupplyRequest CreateHistoricalRequest(Guid studentId, DateTimeOffset createdAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            SectionId = DevelopmentSeedIds.NorthSectionAId,
            Status = SupplyRequestStatus.Submitted,
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };

    [Fact]
    public async Task RA_can_create_building_group_with_only_selected_active_RAs_from_the_same_hall()
    {
        var creatorId = await CreateRaInNorthAAsync();
        var sameHallRaId = DevelopmentSeedIds.RaNorthBId;
        using var client = await ClientForAsync(creatorId);

        var response = await client.PostAsJsonAsync("/api/v1/conversations/building-ra-groups", new
        {
            residenceHallId = DevelopmentSeedIds.NorthHallId,
            title = "North Hall RA Team",
            memberIds = new[] { sameHallRaId }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("BuildingRaGroup", document.RootElement.GetProperty("type").GetString());
        Assert.Equal(DevelopmentSeedIds.NorthHallId, document.RootElement.GetProperty("residenceHallId").GetGuid());
        var conversationId = document.RootElement.GetProperty("id").GetGuid();

        using var peerClient = await ClientForAsync(sameHallRaId);
        var sendResponse = await peerClient.PostAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/messages",
            new { body = "RA team check-in" });
        Assert.Equal(HttpStatusCode.Created, sendResponse.StatusCode);

        var studentResponse = await client.PostAsJsonAsync("/api/v1/conversations/building-ra-groups", new
        {
            residenceHallId = DevelopmentSeedIds.NorthHallId,
            title = "Invalid student group",
            memberIds = new[] { DevelopmentSeedIds.Student3Id }
        });
        Assert.Equal(HttpStatusCode.BadRequest, studentResponse.StatusCode);

        var otherHallResponse = await client.PostAsJsonAsync("/api/v1/conversations/building-ra-groups", new
        {
            residenceHallId = DevelopmentSeedIds.NorthHallId,
            title = "Invalid cross-hall group",
            memberIds = new[] { DevelopmentSeedIds.RaSouthAId }
        });
        Assert.Equal(HttpStatusCode.BadRequest, otherHallResponse.StatusCode);

        var residentGroupResponse = await client.PostAsJsonAsync("/api/v1/conversations/section-groups", new
        {
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            title = "Resident-facing group remains available"
        });
        Assert.Equal(HttpStatusCode.Created, residentGroupResponse.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var creator = await db.UsersSet.FindAsync(creatorId);
            creator!.IsActive = false;
            await db.SaveChangesAsync();
        }
        var inactiveCreatorSend = await client.PostAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/messages", new { body = "stale token" });
        Assert.Equal(HttpStatusCode.Unauthorized, inactiveCreatorSend.StatusCode);
    }

    [Fact]
    public async Task RA_direct_creation_is_idempotent_for_the_unordered_active_RA_pair()
    {
        var firstRaId = await CreateRaInNorthAAsync();
        var secondRaId = DevelopmentSeedIds.RaSouthAId;
        using var firstClient = await ClientForAsync(firstRaId);
        using var secondClient = await ClientForAsync(secondRaId);

        var firstResponse = await firstClient.PostAsJsonAsync(
            "/api/v1/conversations/ra-directs",
            new { targetUserId = secondRaId });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        using var firstDocument = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());
        var conversationId = firstDocument.RootElement.GetProperty("id").GetGuid();

        var reverseResponse = await secondClient.PostAsJsonAsync(
            "/api/v1/conversations/ra-directs",
            new { targetUserId = firstRaId });
        Assert.Equal(HttpStatusCode.OK, reverseResponse.StatusCode);
        using var reverseDocument = JsonDocument.Parse(await reverseResponse.Content.ReadAsStringAsync());
        Assert.Equal(conversationId, reverseDocument.RootElement.GetProperty("id").GetGuid());

        var sendResponse = await secondClient.PostAsJsonAsync(
            $"/api/v1/conversations/{conversationId}/messages",
            new { body = "RA to RA" });
        Assert.Equal(HttpStatusCode.Created, sendResponse.StatusCode);

        using var studentClient = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var forbidden = await studentClient.PostAsJsonAsync(
            "/api/v1/conversations/ra-directs",
            new { targetUserId = secondRaId });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task RA_collaboration_access_ends_when_the_RA_assignment_expires()
    {
        var creatorId = await CreateRaInNorthAAsync();
        var peerId = await CreateRaInNorthAAsync();
        using var creatorClient = await ClientForAsync(creatorId);
        using var peerClient = await ClientForAsync(peerId);

        var groupResponse = await creatorClient.PostAsJsonAsync("/api/v1/conversations/building-ra-groups", new
        {
            residenceHallId = DevelopmentSeedIds.NorthHallId,
            title = "Expiring RA group",
            memberIds = new[] { peerId }
        });
        groupResponse.EnsureSuccessStatusCode();
        using var groupDocument = JsonDocument.Parse(await groupResponse.Content.ReadAsStringAsync());
        var groupId = groupDocument.RootElement.GetProperty("id").GetGuid();

        var directResponse = await creatorClient.PostAsJsonAsync(
            "/api/v1/conversations/ra-directs", new { targetUserId = peerId });
        directResponse.EnsureSuccessStatusCode();
        using var directDocument = JsonDocument.Parse(await directResponse.Content.ReadAsStringAsync());
        var directId = directDocument.RootElement.GetProperty("id").GetGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var assignment = await db.StaffAssignmentsSet.SingleAsync(item => item.UserId == peerId);
            assignment.EndsAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        var listed = await peerClient.GetFromJsonAsync<JsonElement>("/api/v1/conversations");
        Assert.DoesNotContain(listed.EnumerateArray(), item =>
            item.GetProperty("id").GetGuid() == groupId || item.GetProperty("id").GetGuid() == directId);
        var staleGroupSend = await peerClient.PostAsJsonAsync(
            $"/api/v1/conversations/{groupId}/messages", new { body = "stale group" });
        Assert.Contains(staleGroupSend.StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
        var staleDirectSend = await peerClient.PostAsJsonAsync(
            $"/api/v1/conversations/{directId}/messages", new { body = "stale direct" });
        Assert.Contains(staleDirectSend.StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
    }

    [Fact]
    public async Task Production_database_initialization_does_not_install_development_accounts()
    {
        var services = new ServiceCollection();
        var databaseName = Guid.NewGuid().ToString();
        services.AddDbContext<HousingDbContext>(options =>
            options.UseInMemoryDatabase(databaseName));
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment
        {
            EnvironmentName = Environments.Production
        });

        await using var provider = services.BuildServiceProvider();
        await provider.InitializeDatabaseAsync();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        Assert.False(await db.UsersSet.AnyAsync());
    }

    [Fact]
    public async Task Development_role_editor_updates_existing_account_and_demo_picker_role()
    {
        var userId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.UsersSet.Add(new User
            {
                Id = userId,
                UniversityUserId = $"dev-role-{userId:N}",
                Email = $"dev-role-{userId:N}@example.edu",
                DisplayName = "Role Editor Test Account",
                Role = UserRole.Student,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            });
            await db.SaveChangesAsync();
        }

        using var client = _factory.CreateClient();
        var updateResponse = await client.PutAsJsonAsync(
            $"/api/v1/auth/dev/users/{userId}/role",
            new { role = "RA" });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        using var updateDocument = JsonDocument.Parse(await updateResponse.Content.ReadAsStringAsync());
        Assert.Equal("RA", updateDocument.RootElement.GetProperty("role").GetString());

        var devUsersResponse = await client.GetAsync("/api/v1/auth/dev/users");
        devUsersResponse.EnsureSuccessStatusCode();
        using var devUsersDocument = JsonDocument.Parse(await devUsersResponse.Content.ReadAsStringAsync());
        Assert.Contains(devUsersDocument.RootElement.EnumerateArray(), user =>
            user.GetProperty("id").GetGuid() == userId &&
            user.GetProperty("role").GetString() == "RA");
    }

    [Fact]
    public async Task Development_role_editor_rejects_unknown_roles()
    {
        using var client = _factory.CreateClient();
        var response = await client.PutAsJsonAsync(
            $"/api/v1/auth/dev/users/{DevelopmentSeedIds.Student1Id}/role",
            new { role = "ResidentAssistant" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("DEV_ROLE_INVALID", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Owner_can_provision_student_account_with_active_housing_placement()
    {
        await SetSingletonOwnerAsync(DevelopmentSeedIds.HousingAdminId);
        using var client = await ClientForAsync(DevelopmentSeedIds.HousingAdminId);
        var email = $"new.student.{Guid.NewGuid():N}@example.edu";

        var response = await client.PostAsJsonAsync(
            "/api/v1/admin/student-accounts",
            new
            {
                displayName = "New Student Legal Name",
                email,
                sectionId = DevelopmentSeedIds.NorthSectionAId
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var studentId = root.GetProperty("id").GetGuid();
        Assert.Equal("New Student Legal Name", root.GetProperty("displayName").GetString());
        Assert.Equal(email, root.GetProperty("email").GetString());
        Assert.Equal("Student", root.GetProperty("role").GetString());
        Assert.Equal(DevelopmentSeedIds.NorthSectionAId, root.GetProperty("sectionId").GetGuid());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var student = await db.UsersSet.SingleAsync(user => user.Id == studentId);
        Assert.Equal(UserRole.Student, student.Role);
        Assert.Equal($"pending:{email}", student.UniversityUserId);
        Assert.True(await db.HousingAssignmentsSet.AnyAsync(assignment =>
            assignment.UserId == studentId &&
            assignment.SectionId == DevelopmentSeedIds.NorthSectionAId &&
            assignment.Status == AssignmentStatus.Active));

        var devUsersResponse = await client.GetAsync("/api/v1/auth/dev/users");
        devUsersResponse.EnsureSuccessStatusCode();
        using var devUsersDocument = JsonDocument.Parse(await devUsersResponse.Content.ReadAsStringAsync());
        Assert.Contains(devUsersDocument.RootElement.EnumerateArray(), user =>
            user.GetProperty("id").GetGuid() == studentId &&
            user.GetProperty("role").GetString() == "Student" &&
            user.GetProperty("displayName").GetString() == "New Student Legal Name");
    }

    [Fact]
    public async Task Non_housing_admin_cannot_provision_student_account()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        var response = await client.PostAsJsonAsync(
            "/api/v1/admin/student-accounts",
            new
            {
                displayName = "Unauthorized Student",
                email = $"unauthorized.{Guid.NewGuid():N}@example.edu",
                sectionId = DevelopmentSeedIds.NorthSectionAId
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Non_owner_housing_admin_cannot_provision_student_account()
    {
        await ClearOwnersAsync();
        using var client = await ClientForAsync(DevelopmentSeedIds.HousingAdminId);
        var response = await client.PostAsJsonAsync(
            "/api/v1/admin/student-accounts",
            new
            {
                displayName = "Unauthorized Student",
                email = $"unauthorized.admin.{Guid.NewGuid():N}@example.edu",
                sectionId = DevelopmentSeedIds.NorthSectionAId
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task SetSingletonOwnerAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        foreach (var owner in db.UsersSet.Where(user => user.IsOwner))
        {
            owner.IsOwner = false;
        }

        var user = await db.UsersSet.SingleAsync(item => item.Id == userId);
        user.IsOwner = true;
        user.IsActive = true;
        await db.SaveChangesAsync();
    }

    private async Task ClearOwnersAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        foreach (var owner in db.UsersSet.Where(user => user.IsOwner))
        {
            owner.IsOwner = false;
        }

        await db.SaveChangesAsync();
    }
}

internal sealed class TestHostEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } = Environments.Production;
    public string ApplicationName { get; set; } = "HousingApp.Tests";
    public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
