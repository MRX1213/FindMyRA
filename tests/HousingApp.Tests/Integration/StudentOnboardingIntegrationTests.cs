using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Tests.Integration;

public class StudentOnboardingIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public StudentOnboardingIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Newly_registered_student_needs_onboarding_and_can_persist_profile_without_housing_assignment()
    {
        const string email = "onboard.me@example.edu";
        var tokens = await RegisterAsync(email);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var meBefore = await _client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.OK, meBefore.StatusCode);
        using (var beforeDoc = JsonDocument.Parse(await meBefore.Content.ReadAsStringAsync()))
        {
            Assert.True(beforeDoc.RootElement.GetProperty("needsOnboarding").GetBoolean());
            Assert.False(beforeDoc.RootElement.GetProperty("isOnboardingComplete").GetBoolean());
        }

        var catalog = await _client.GetAsync("/api/v1/housing-catalog");
        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
        using (var catalogDoc = JsonDocument.Parse(await catalog.Content.ReadAsStringAsync()))
        {
            Assert.True(catalogDoc.RootElement.GetProperty("isAvailable").GetBoolean());
            Assert.Equal("Available", catalogDoc.RootElement.GetProperty("status").GetString());
            Assert.Equal(13, catalogDoc.RootElement.GetProperty("houses").GetArrayLength());
            var houses = catalogDoc.RootElement.GetProperty("houses");
            var fezermayer = Assert.Single(
                houses.EnumerateArray(),
                h => h.GetProperty("code").GetString() == "fesermayer" &&
                     h.GetProperty("name").GetString() == "Fesermayer" &&
                     h.GetProperty("classStanding").GetString() == "Freshman");
            Assert.Equal(3, fezermayer.GetProperty("floors").GetArrayLength());
            Assert.Equal("1", fezermayer.GetProperty("floors")[0].GetProperty("code").GetString());
            Assert.Equal("2", fezermayer.GetProperty("floors")[1].GetProperty("code").GetString());
            Assert.Equal("3", fezermayer.GetProperty("floors")[2].GetProperty("code").GetString());
            Assert.Equal(0, fezermayer.GetProperty("rooms").GetArrayLength());
            var fezFloor3 = fezermayer.GetProperty("floors")[2].GetProperty("rooms");
            var fez309 = Assert.Single(
                fezFloor3.EnumerateArray(),
                r => r.GetProperty("code").GetString() == "309");
            Assert.Equal(
                new[] { "C-A", "C-B", "D-A", "D-B" },
                fez309.GetProperty("bedLocations").EnumerateArray()
                    .Select(b => b.GetProperty("code").GetString())
                    .ToArray());
            var fez310 = Assert.Single(
                fezFloor3.EnumerateArray(),
                r => r.GetProperty("code").GetString() == "310");
            Assert.Equal(
                new[] { "C-A", "C-B", "D-A", "H-A", "H-B" },
                fez310.GetProperty("bedLocations").EnumerateArray()
                    .Select(b => b.GetProperty("code").GetString())
                    .ToArray());

            var livingston = Assert.Single(
                houses.EnumerateArray(),
                h => h.GetProperty("code").GetString() == "livingston-alexander" &&
                     h.GetProperty("name").GetString() == "Livingston Alexander" &&
                     h.GetProperty("classStanding").GetString() == "Freshman");
            Assert.Equal(3, livingston.GetProperty("floors").GetArrayLength());
            Assert.Equal(0, livingston.GetProperty("rooms").GetArrayLength());
            var laFloor1 = livingston.GetProperty("floors")[0].GetProperty("rooms");
            var la121 = Assert.Single(
                laFloor1.EnumerateArray(),
                r => r.GetProperty("code").GetString() == "121");
            Assert.Equal(
                new[] { "A", "B" },
                la121.GetProperty("bedLocations").EnumerateArray()
                    .Select(b => b.GetProperty("code").GetString())
                    .ToArray());
            Assert.Equal(
                "LA121A",
                la121.GetProperty("bedLocations").EnumerateArray()
                    .First(b => b.GetProperty("code").GetString() == "A")
                    .GetProperty("name").GetString());
            var la114 = Assert.Single(
                laFloor1.EnumerateArray(),
                r => r.GetProperty("code").GetString() == "114");
            Assert.Equal(
                new[] { "A" },
                la114.GetProperty("bedLocations").EnumerateArray()
                    .Select(b => b.GetProperty("code").GetString())
                    .ToArray());
            var la154 = Assert.Single(
                laFloor1.EnumerateArray(),
                r => r.GetProperty("code").GetString() == "154");
            Assert.Equal(
                new[] { "A", "B" },
                la154.GetProperty("bedLocations").EnumerateArray()
                    .Select(b => b.GetProperty("code").GetString())
                    .ToArray());

            var dorn = Assert.Single(
                houses.EnumerateArray(),
                h => h.GetProperty("name").GetString() == "Dorn" &&
                     h.GetProperty("classStanding").GetString() == "Upperclassman");
            Assert.Equal(3, dorn.GetProperty("floors").GetArrayLength());
            Assert.Equal(0, dorn.GetProperty("rooms").GetArrayLength());
            var floor1Rooms = dorn.GetProperty("floors")[0].GetProperty("rooms");
            var room108 = Assert.Single(
                floor1Rooms.EnumerateArray(),
                r => r.GetProperty("code").GetString() == "108");
            Assert.Equal(
                new[] { "C-A", "D-A", "D-B" },
                room108.GetProperty("bedLocations").EnumerateArray()
                    .Select(b => b.GetProperty("code").GetString())
                    .ToArray());

            var baldwin = Assert.Single(
                houses.EnumerateArray(),
                h => h.GetProperty("code").GetString() == "baldwin");
            Assert.Equal(0, baldwin.GetProperty("floors").GetArrayLength());
            Assert.True(baldwin.GetProperty("rooms").GetArrayLength() > 0);
            var cather = Assert.Single(
                houses.EnumerateArray(),
                h => h.GetProperty("code").GetString() == "cather");
            Assert.Equal(0, cather.GetProperty("floors").GetArrayLength());
            Assert.True(cather.GetProperty("rooms").GetArrayLength() > 0);
        }

        var savePartial = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Ada",
            lastName = "Lovelace",
            classStanding = "Freshman",
            complete = false
        });
        Assert.Equal(HttpStatusCode.OK, savePartial.StatusCode);

        var mePartial = await _client.GetAsync("/api/v1/users/me");
        using (var partialDoc = JsonDocument.Parse(await mePartial.Content.ReadAsStringAsync()))
        {
            Assert.Equal("Ada", partialDoc.RootElement.GetProperty("firstName").GetString());
            Assert.Equal("Lovelace", partialDoc.RootElement.GetProperty("lastName").GetString());
            Assert.Equal("Freshman", partialDoc.RootElement.GetProperty("classStanding").GetString());
            Assert.True(partialDoc.RootElement.GetProperty("needsOnboarding").GetBoolean());
        }

        var complete = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Ada",
            lastName = "Lovelace",
            classStanding = "Freshman",
            complete = true,
            housing = new
            {
                houseCode = "fesermayer",
                floorCode = "3",
                roomCode = "309",
                bedLocationCode = "C-A"
            }
        });
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        var meAfter = await _client.GetAsync("/api/v1/users/me");
        using (var afterDoc = JsonDocument.Parse(await meAfter.Content.ReadAsStringAsync()))
        {
            Assert.False(afterDoc.RootElement.GetProperty("needsOnboarding").GetBoolean());
            Assert.True(afterDoc.RootElement.GetProperty("isOnboardingComplete").GetBoolean());
            Assert.Equal("Ada Lovelace", afterDoc.RootElement.GetProperty("displayName").GetString());
            Assert.Equal("Freshman", afterDoc.RootElement.GetProperty("classStanding").GetString());
            Assert.Equal(
                "fesermayer",
                afterDoc.RootElement.GetProperty("selfReportedHousing").GetProperty("houseCode").GetString());
            Assert.Equal(
                "3",
                afterDoc.RootElement.GetProperty("selfReportedHousing").GetProperty("floorCode").GetString());
            Assert.Equal(
                "309",
                afterDoc.RootElement.GetProperty("selfReportedHousing").GetProperty("roomCode").GetString());
            Assert.Equal(
                "C-A",
                afterDoc.RootElement.GetProperty("selfReportedHousing").GetProperty("bedLocationCode").GetString());
            Assert.Equal(JsonValueKind.Null, afterDoc.RootElement.GetProperty("currentHousingAssignment").ValueKind);
        }

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var user = await db.UsersSet.SingleAsync(item => item.NormalizedEmail == email);
        Assert.Equal(UserRole.Student, user.Role);
        Assert.NotNull(user.OnboardingCompletedAt);
        Assert.Equal("fesermayer", user.SelfReportedHouseCode);
        Assert.False(await db.HousingAssignmentsSet.AnyAsync(item => item.UserId == user.Id));
    }

    [Fact]
    public async Task Onboarding_rejects_invalid_housing_combinations_and_never_grants_trusted_assignment()
    {
        const string email = "onboard.housing@example.edu";
        var tokens = await RegisterAsync(email);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        var wrongBuilding = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Freshman",
            complete = true,
            housing = new
            {
                houseCode = "dorn",
                floorCode = "3",
                roomCode = "309",
                bedLocationCode = "C-A"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, wrongBuilding.StatusCode);
        Assert.Contains("HOUSING_SELECTION_INVALID", await wrongBuilding.Content.ReadAsStringAsync());

        var missingFloor = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Freshman",
            complete = true,
            housing = new
            {
                houseCode = "fesermayer",
                roomCode = "309",
                bedLocationCode = "C-A"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingFloor.StatusCode);
        Assert.Contains("HOUSING_SELECTION_INVALID", await missingFloor.Content.ReadAsStringAsync());

        var crossFloorFezermayer = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Freshman",
            complete = true,
            housing = new
            {
                houseCode = "fesermayer",
                floorCode = "2",
                roomCode = "309",
                bedLocationCode = "C-A"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, crossFloorFezermayer.StatusCode);
        Assert.Contains("HOUSING_SELECTION_INVALID", await crossFloorFezermayer.Content.ReadAsStringAsync());

        var oldFezermayer309PlaceholderD = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Freshman",
            complete = true,
            housing = new
            {
                houseCode = "fesermayer",
                floorCode = "3",
                roomCode = "309",
                bedLocationCode = "D"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, oldFezermayer309PlaceholderD.StatusCode);
        Assert.Contains(
            "HOUSING_SELECTION_INVALID",
            await oldFezermayer309PlaceholderD.Content.ReadAsStringAsync());

        var invented399Ca = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Freshman",
            complete = true,
            housing = new
            {
                houseCode = "fesermayer",
                floorCode = "3",
                roomCode = "399",
                bedLocationCode = "C-A"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, invented399Ca.StatusCode);
        Assert.Contains("HOUSING_SELECTION_INVALID", await invented399Ca.Content.ReadAsStringAsync());

        var removedLa114B = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Freshman",
            complete = true,
            housing = new
            {
                houseCode = "livingston-alexander",
                floorCode = "1",
                roomCode = "114",
                bedLocationCode = "B"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, removedLa114B.StatusCode);
        Assert.Contains("HOUSING_SELECTION_INVALID", await removedLa114B.Content.ReadAsStringAsync());

        var floorOnFloorless = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Upperclassman",
            complete = true,
            housing = new
            {
                houseCode = "baldwin",
                floorCode = "1",
                roomCode = "01",
                bedLocationCode = "3A"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, floorOnFloorless.StatusCode);
        Assert.Contains("HOUSING_SELECTION_INVALID", await floorOnFloorless.Content.ReadAsStringAsync());

        var validFloorless = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Upperclassman",
            complete = false,
            housing = new
            {
                houseCode = "cather",
                roomCode = "01",
                bedLocationCode = "2A"
            }
        });
        Assert.Equal(HttpStatusCode.OK, validFloorless.StatusCode);
        var meFloorless = await _client.GetAsync("/api/v1/users/me");
        using (var floorlessDoc = JsonDocument.Parse(await meFloorless.Content.ReadAsStringAsync()))
        {
            var housing = floorlessDoc.RootElement.GetProperty("selfReportedHousing");
            Assert.Equal("cather", housing.GetProperty("houseCode").GetString());
            Assert.Equal(JsonValueKind.Null, housing.GetProperty("floorCode").ValueKind);
            Assert.Equal("01", housing.GetProperty("roomCode").GetString());
            Assert.Equal("2A", housing.GetProperty("bedLocationCode").GetString());
        }

        var crossFloorDorn = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Upperclassman",
            complete = true,
            housing = new
            {
                houseCode = "dorn",
                floorCode = "1",
                roomCode = "209",
                bedLocationCode = "C-A"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, crossFloorDorn.StatusCode);
        Assert.Contains("HOUSING_SELECTION_INVALID", await crossFloorDorn.Content.ReadAsStringAsync());

        var invented108Cb = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Upperclassman",
            complete = true,
            housing = new
            {
                houseCode = "dorn",
                floorCode = "1",
                roomCode = "108",
                bedLocationCode = "C-B"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, invented108Cb.StatusCode);
        Assert.Contains("HOUSING_SELECTION_INVALID", await invented108Cb.Content.ReadAsStringAsync());

        var old309PlaceholderD = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Upperclassman",
            complete = true,
            housing = new
            {
                houseCode = "dorn",
                floorCode = "3",
                roomCode = "309",
                bedLocationCode = "D"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, old309PlaceholderD.StatusCode);
        Assert.Contains("HOUSING_SELECTION_INVALID", await old309PlaceholderD.Content.ReadAsStringAsync());


        var first = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Freshman",
            complete = true,
            housing = new
            {
                houseCode = "fesermayer",
                floorCode = "3",
                roomCode = "307",
                bedLocationCode = "D-A"
            }
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await _client.PutAsJsonAsync("/api/v1/users/me/onboarding", new
        {
            firstName = "Grace",
            lastName = "Hopper",
            classStanding = "Freshman",
            complete = true,
            housing = new
            {
                houseCode = "fesermayer",
                floorCode = "3",
                roomCode = "307",
                bedLocationCode = "D-A"
            }
        });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var user = await db.UsersSet.SingleAsync(item => item.NormalizedEmail == email);
        Assert.Equal(1, await db.UsersSet.CountAsync(item => item.NormalizedEmail == email));
        Assert.Equal("fesermayer", user.SelfReportedHouseCode);
        Assert.Equal("307", user.SelfReportedRoomCode);
        Assert.Equal("D-A", user.SelfReportedBedLocationCode);
        Assert.False(await db.HousingAssignmentsSet.AnyAsync(item => item.UserId == user.Id));
    }

    [Fact]
    public async Task Preprovisioned_student_with_trusted_placement_bypasses_onboarding()
    {
        var token = await TestAuthHelper.LoginAsync(_client, DevelopmentSeedIds.Student1Id);
        TestAuthHelper.SetBearerToken(_client, token);

        var response = await _client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(document.RootElement.GetProperty("needsOnboarding").GetBoolean());
        Assert.True(document.RootElement.GetProperty("isOnboardingComplete").GetBoolean());
        Assert.Equal(
            DevelopmentSeedIds.NorthSectionAId.ToString(),
            document.RootElement.GetProperty("currentHousingAssignment").GetProperty("sectionId").GetString());
    }

    private async Task<TokenResponse> RegisterAsync(string email)
    {
        var request = await _client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email });
        request.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
        var challengeId = document.RootElement.GetProperty("challengeId").GetGuid();
        var code = _factory.LoginCodeEmailSender.CodeFor(email);
        var verify = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId, email, code });
        verify.EnsureSuccessStatusCode();
        return (await verify.Content.ReadFromJsonAsync<TokenResponse>())!;
    }
}
