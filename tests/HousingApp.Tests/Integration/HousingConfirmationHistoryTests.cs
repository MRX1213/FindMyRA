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

public class HousingConfirmationHistoryTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    public HousingConfirmationHistoryTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Replay_does_not_duplicate_assignment_or_audit_and_changed_report_is_pending()
    {
        var id = Guid.NewGuid();
        var version = DateTimeOffset.UtcNow;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            db.UsersSet.Add(new User
            {
                Id = id, UniversityUserId = id.ToString(), Email = $"{id:N}@example.edu",
                NormalizedEmail = $"{id:N}@example.edu", DisplayName = "History student",
                Role = UserRole.Student, ClassStanding = ClassStanding.Upperclassman,
                IsActive = true, CreatedAt = version, UpdatedAt = version,
                SelfReportedHouseCode = "dorn", SelfReportedFloorCode = "1",
                SelfReportedRoomCode = "108", SelfReportedBedLocationCode = "C-A"
            });
            await db.SaveChangesAsync();
        }
        using var client = _factory.CreateClient();
        TestAuthHelper.SetBearerToken(client, await TestAuthHelper.LoginAsync(client, DevelopmentSeedIds.RdNorthHallId));
        var url = $"/api/v1/housing-confirmations/{id}/confirm";
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(url, new { expectedUpdatedAt = version })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(url, new { expectedUpdatedAt = version })).StatusCode);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            Assert.Equal(1, await db.HousingAssignmentsSet.CountAsync(a => a.UserId == id));
            Assert.Equal(1, await db.AuditEvents.CountAsync(a => a.ResourceId == id.ToString() && a.Action.StartsWith("housing.confirmation")));
            var student = await db.UsersSet.SingleAsync(u => u.Id == id);
            student.SelfReportedBedLocationCode = "D-A";
            student.UpdatedAt = version.AddMinutes(1);
            await db.SaveChangesAsync();
        }
        using var pending = JsonDocument.Parse(await client.GetStringAsync("/api/v1/housing-confirmations/pending"));
        Assert.Contains(pending.RootElement.GetProperty("items").EnumerateArray(), item => item.GetProperty("userId").GetGuid() == id);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(url, new { expectedUpdatedAt = version.AddMinutes(1) })).StatusCode);
        using var finalScope = _factory.Services.CreateScope();
        var finalDb = finalScope.ServiceProvider.GetRequiredService<HousingDbContext>();
        Assert.Equal(2, await finalDb.HousingAssignmentsSet.CountAsync(a => a.UserId == id));
        Assert.Equal(1, await finalDb.HousingAssignmentsSet.CountAsync(a => a.UserId == id && a.Status == AssignmentStatus.Active));
    }
}
