using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Tests.Integration;

/// <summary>
/// Livingston-Alexander (stable code livingston-alexander) residents cannot order toilet paper.
/// Trusted active assignment is authoritative; self-report is restrictive-only when no assignment.
/// </summary>
public class LivingstonAlexanderSupplyRestrictionTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public LivingstonAlexanderSupplyRestrictionTests(CustomWebApplicationFactory factory) =>
        _factory = factory;

    private async Task<HttpClient> ClientForAsync(Guid userId)
    {
        var client = _factory.CreateClient();
        var token = await TestAuthHelper.LoginAsync(client, userId);
        TestAuthHelper.SetBearerToken(client, token);
        return client;
    }

    private async Task<Guid> CreateStudentAsync(
        Guid? sectionId = null,
        string? selfReportedHouseCode = null)
    {
        var id = Guid.NewGuid();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var now = DateTimeOffset.UtcNow;
        db.UsersSet.Add(new User
        {
            Id = id,
            UniversityUserId = $"la-supply-{id:N}",
            Email = $"la-supply-{id:N}@example.edu",
            NormalizedEmail = $"la-supply-{id:N}@example.edu",
            DisplayName = "LA Supply Test Student",
            Role = UserRole.Student,
            IsActive = true,
            SelfReportedHouseCode = selfReportedHouseCode,
            CreatedAt = now,
            UpdatedAt = now
        });

        if (sectionId is { } assignedSectionId)
        {
            db.HousingAssignmentsSet.Add(new HousingAssignment
            {
                Id = Guid.NewGuid(),
                UserId = id,
                SectionId = assignedSectionId,
                StartsAt = now.AddDays(-1),
                EndsAt = now.AddDays(1),
                Status = AssignmentStatus.Active
            });
        }

        await db.SaveChangesAsync();
        return id;
    }

    [Fact]
    public async Task LA_assignment_omits_toilet_paper_from_supply_catalog_but_keeps_trash_bags()
    {
        var studentId = await CreateStudentAsync(DevelopmentSeedIds.SouthSectionAId);
        using var client = await ClientForAsync(studentId);

        var response = await client.GetAsync("/api/v1/supply-items");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = document.RootElement.EnumerateArray().ToList();

        Assert.DoesNotContain(items, item =>
            item.GetProperty("id").GetGuid() == DevelopmentSeedIds.ToiletPaperId);
        Assert.DoesNotContain(items, item =>
            string.Equals(item.GetProperty("name").GetString(), "Toilet Paper", StringComparison.Ordinal));
        Assert.Contains(items, item =>
            item.GetProperty("id").GetGuid() == DevelopmentSeedIds.SmallTrashBagsId);
        Assert.Contains(items, item =>
            item.GetProperty("id").GetGuid() == DevelopmentSeedIds.LargeTrashBagsId);
    }

    [Fact]
    public async Task Non_LA_assignment_still_includes_toilet_paper_in_catalog()
    {
        var studentId = await CreateStudentAsync(DevelopmentSeedIds.NorthSectionAId);
        using var client = await ClientForAsync(studentId);

        var response = await client.GetAsync("/api/v1/supply-items");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = document.RootElement.EnumerateArray().ToList();

        Assert.Contains(items, item =>
            item.GetProperty("id").GetGuid() == DevelopmentSeedIds.ToiletPaperId);
    }

    [Fact]
    public async Task LA_assignment_rejects_tampered_toilet_paper_submission_with_clear_error()
    {
        var studentId = await CreateStudentAsync(DevelopmentSeedIds.SouthSectionAId);
        using var client = await ClientForAsync(studentId);

        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 }
            }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("SUPPLY_ITEM_NOT_AVAILABLE_FOR_HOUSING", body);
        Assert.Contains("toilet paper", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LA_assignment_allows_trash_bags_without_toilet_paper()
    {
        var studentId = await CreateStudentAsync(DevelopmentSeedIds.SouthSectionAId);
        using var client = await ClientForAsync(studentId);

        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.SmallTrashBagsId, quantity = 1 },
                new { supplyItemId = DevelopmentSeedIds.LargeTrashBagsId, quantity = 1 }
            }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var lineIds = document.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("supplyItemId").GetGuid())
            .ToArray();
        Assert.Equal(2, lineIds.Length);
        Assert.Contains(DevelopmentSeedIds.SmallTrashBagsId, lineIds);
        Assert.Contains(DevelopmentSeedIds.LargeTrashBagsId, lineIds);
        Assert.DoesNotContain(DevelopmentSeedIds.ToiletPaperId, lineIds);
    }

    [Fact]
    public async Task Non_LA_assignment_still_allows_toilet_paper_orders()
    {
        var studentId = await CreateStudentAsync(DevelopmentSeedIds.NorthSectionAId);
        using var client = await ClientForAsync(studentId);

        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 }
            }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Self_reported_LA_without_assignment_omits_toilet_paper_from_catalog()
    {
        var studentId = await CreateStudentAsync(
            sectionId: null,
            selfReportedHouseCode: "livingston-alexander");
        using var client = await ClientForAsync(studentId);

        var response = await client.GetAsync("/api/v1/supply-items");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = document.RootElement.EnumerateArray().ToList();

        Assert.DoesNotContain(items, item =>
            item.GetProperty("id").GetGuid() == DevelopmentSeedIds.ToiletPaperId);
        Assert.Contains(items, item =>
            item.GetProperty("id").GetGuid() == DevelopmentSeedIds.SmallTrashBagsId);
    }

    [Fact]
    public async Task Self_reported_LA_without_assignment_still_cannot_create_requests()
    {
        var studentId = await CreateStudentAsync(
            sectionId: null,
            selfReportedHouseCode: "livingston-alexander");
        using var client = await ClientForAsync(studentId);

        var response = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.SmallTrashBagsId, quantity = 1 }
            }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("ACTIVE_ASSIGNMENT_REQUIRED", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Trusted_non_LA_assignment_wins_over_self_reported_LA_and_allows_toilet_paper()
    {
        var studentId = await CreateStudentAsync(
            DevelopmentSeedIds.NorthSectionAId,
            selfReportedHouseCode: "livingston-alexander");
        using var client = await ClientForAsync(studentId);

        var catalogResponse = await client.GetAsync("/api/v1/supply-items");
        catalogResponse.EnsureSuccessStatusCode();
        using var catalog = JsonDocument.Parse(await catalogResponse.Content.ReadAsStringAsync());
        Assert.Contains(catalog.RootElement.EnumerateArray(), item =>
            item.GetProperty("id").GetGuid() == DevelopmentSeedIds.ToiletPaperId);

        var createResponse = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
    }

    [Fact]
    public async Task Trusted_LA_assignment_wins_over_self_reported_other_building_and_blocks_toilet_paper()
    {
        var studentId = await CreateStudentAsync(
            DevelopmentSeedIds.SouthSectionAId,
            selfReportedHouseCode: "fesermayer");
        using var client = await ClientForAsync(studentId);

        var catalogResponse = await client.GetAsync("/api/v1/supply-items");
        catalogResponse.EnsureSuccessStatusCode();
        using var catalog = JsonDocument.Parse(await catalogResponse.Content.ReadAsStringAsync());
        Assert.DoesNotContain(catalog.RootElement.EnumerateArray(), item =>
            item.GetProperty("id").GetGuid() == DevelopmentSeedIds.ToiletPaperId);

        var createResponse = await client.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, createResponse.StatusCode);
        Assert.Contains(
            "SUPPLY_ITEM_NOT_AVAILABLE_FOR_HOUSING",
            await createResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Historical_LA_toilet_paper_orders_remain_visible_and_fulfillable()
    {
        var studentId = await CreateStudentAsync(DevelopmentSeedIds.SouthSectionAId);
        var requestId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.SupplyRequestsSet.Add(new SupplyRequest
            {
                Id = requestId,
                StudentId = studentId,
                SectionId = DevelopmentSeedIds.SouthSectionAId,
                Status = SupplyRequestStatus.Submitted,
                Notes = "Legacy toilet paper order before LA restriction",
                CreatedAt = now.AddDays(-3),
                UpdatedAt = now.AddDays(-3),
                Items =
                [
                    new SupplyRequestItem
                    {
                        Id = Guid.NewGuid(),
                        SupplyItemId = DevelopmentSeedIds.ToiletPaperId,
                        Quantity = 2
                    }
                ]
            });
            await db.SaveChangesAsync();
        }

        using var studentClient = await ClientForAsync(studentId);
        var studentGet = await studentClient.GetAsync($"/api/v1/supply-requests/{requestId}");
        studentGet.EnsureSuccessStatusCode();
        using var studentDoc = JsonDocument.Parse(await studentGet.Content.ReadAsStringAsync());
        Assert.Equal(
            "Toilet Paper",
            studentDoc.RootElement.GetProperty("items")[0].GetProperty("name").GetString());

        using var raClient = await ClientForAsync(DevelopmentSeedIds.RaSouthAId);
        var fulfill = await raClient.PutAsync(
            $"/api/v1/supply-requests/{requestId}/fulfillment",
            null);
        fulfill.EnsureSuccessStatusCode();
        using var fulfillDoc = JsonDocument.Parse(await fulfill.Content.ReadAsStringAsync());
        Assert.Equal("Completed", fulfillDoc.RootElement.GetProperty("status").GetString());
        Assert.Equal(
            "Toilet Paper",
            fulfillDoc.RootElement.GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Seeded_LA_student_four_is_restricted_like_other_LA_assignments()
    {
        using var client = await ClientForAsync(DevelopmentSeedIds.Student4Id);
        var response = await client.GetAsync("/api/v1/supply-items");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(document.RootElement.EnumerateArray(), item =>
            item.GetProperty("id").GetGuid() == DevelopmentSeedIds.ToiletPaperId);
    }
}
