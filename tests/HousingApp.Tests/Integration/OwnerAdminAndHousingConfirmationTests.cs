using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HousingApp.Application.Services;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Tests.Integration;

public class OwnerAdminAndHousingConfirmationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public OwnerAdminAndHousingConfirmationTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Anonymous_student_ra_rd_and_nonowner_admin_denied_admin_users_api()
    {
        await ClearOwnersAsync();

        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/admin/users")).StatusCode);

        foreach (var userId in new[]
                 {
                     DevelopmentSeedIds.Student1Id,
                     DevelopmentSeedIds.RaNorthAId,
                     DevelopmentSeedIds.RdId,
                     DevelopmentSeedIds.HousingAdminId
                 })
        {
            using var client = await ClientForAsync(userId);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/users")).StatusCode);
        }
    }

    [Fact]
    public async Task Self_registration_cannot_elevate_to_owner_or_staff()
    {
        var email = $"selfreg.{Guid.NewGuid():N}@example.edu";
        using var client = _factory.CreateClient();
        var request = await client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email });
        Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);
        var code = _factory.LoginCodeEmailSender.CodeFor(email);
        using var challengeDoc = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
        var challengeId = challengeDoc.RootElement.GetProperty("challengeId").GetGuid();

        var verify = await client.PostAsJsonAsync("/api/v1/auth/email-code/verify", new
        {
            challengeId,
            email,
            code
        });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var user = await db.UsersSet.SingleAsync(item => item.NormalizedEmail == email);
        Assert.Equal(UserRole.Student, user.Role);
        Assert.False(user.IsOwner);
    }

    [Fact]
    public async Task Owner_gmail_exception_allows_exact_owner_only_not_all_gmail()
    {
        var ownerEmail = $"owner.{Guid.NewGuid():N}@gmail.com";
        await ClearOwnersAsync();
        var ownerId = await BootstrapOwnerAsync(ownerEmail);

        using var client = _factory.CreateClient();
        var ownerRequest = await client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email = ownerEmail });
        Assert.Equal(HttpStatusCode.Accepted, ownerRequest.StatusCode);
        Assert.True(_factory.LoginCodeEmailSender.HasCodeFor(ownerEmail));

        var randomGmail = $"random.{Guid.NewGuid():N}@gmail.com";
        var denied = await client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email = randomGmail });
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        Assert.Contains("EMAIL_DOMAIN_NOT_ALLOWED", await denied.Content.ReadAsStringAsync());
        Assert.False(_factory.LoginCodeEmailSender.HasCodeFor(randomGmail));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        Assert.True(await db.UsersSet.AnyAsync(user => user.Id == ownerId && user.IsOwner));
    }

    [Fact]
    public async Task Owner_bootstrap_is_singleton_and_second_owner_blocked()
    {
        await ClearOwnersAsync();
        var first = await BootstrapOwnerAsync($"first.{Guid.NewGuid():N}@gmail.com");
        using var scope = _factory.Services.CreateScope();
        var bootstrap = scope.ServiceProvider.GetRequiredService<OwnerBootstrapService>();
        var second = await bootstrap.BootstrapAsync($"second.{Guid.NewGuid():N}@gmail.com", confirmed: true);
        Assert.False(second.Succeeded);
        Assert.Contains("already exists", second.Message, StringComparison.OrdinalIgnoreCase);

        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        Assert.Equal(1, await db.UsersSet.CountAsync(user => user.IsOwner));
        Assert.Equal(first, (await db.UsersSet.SingleAsync(user => user.IsOwner)).Id);
    }

    [Fact]
    public async Task Owner_can_create_ra_with_section_assignment_and_cannot_grant_housing_admin()
    {
        await ClearOwnersAsync();
        var ownerId = await BootstrapOwnerAsync($"owner.create.{Guid.NewGuid():N}@example.edu");
        using var client = await ClientForAsync(ownerId);

        var email = $"new.ra.{Guid.NewGuid():N}@example.edu";
        var create = await client.PostAsJsonAsync("/api/v1/admin/users", new
        {
            email,
            displayName = "New RA",
            role = "RA",
            sectionId = DevelopmentSeedIds.NorthSectionAId
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var ra = await db.UsersSet.SingleAsync(user => user.NormalizedEmail == email);
        Assert.Equal(UserRole.RA, ra.Role);
        Assert.False(ra.IsOwner);
        Assert.NotNull(ra.OnboardingCompletedAt);
        Assert.True(await db.StaffAssignmentsSet.AnyAsync(assignment =>
            assignment.UserId == ra.Id &&
            assignment.SectionId == DevelopmentSeedIds.NorthSectionAId &&
            assignment.Status == AssignmentStatus.Active));

        var elevate = await client.PutAsJsonAsync($"/api/v1/admin/users/{ra.Id}", new
        {
            role = "HousingAdmin",
            confirmSensitiveChange = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, elevate.StatusCode);
        Assert.Contains("OWNER_PRIVILEGE_FORBIDDEN", await elevate.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Owner_cannot_self_demote_or_deactivate()
    {
        await ClearOwnersAsync();
        var ownerId = await BootstrapOwnerAsync($"owner.lock.{Guid.NewGuid():N}@example.edu");
        using var client = await ClientForAsync(ownerId);

        var demote = await client.PutAsJsonAsync($"/api/v1/admin/users/{ownerId}", new
        {
            role = "Student",
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            confirmSensitiveChange = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, demote.StatusCode);
        Assert.Contains("OWNER_LOCKOUT_FORBIDDEN", await demote.Content.ReadAsStringAsync());

        var deactivate = await client.PutAsJsonAsync($"/api/v1/admin/users/{ownerId}", new
        {
            isActive = false,
            confirmSensitiveChange = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, deactivate.StatusCode);
    }

    [Fact]
    public async Task Role_change_revokes_refresh_tokens()
    {
        await ClearOwnersAsync();
        var ownerId = await BootstrapOwnerAsync($"owner.revoke.{Guid.NewGuid():N}@example.edu");
        using var ownerClient = await ClientForAsync(ownerId);

        var email = $"revoke.target.{Guid.NewGuid():N}@example.edu";
        var create = await ownerClient.PostAsJsonAsync("/api/v1/admin/users", new
        {
            email,
            displayName = "Revoke Target",
            role = "Student",
            sectionId = DevelopmentSeedIds.NorthSectionAId
        });
        create.EnsureSuccessStatusCode();
        using var createdDoc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var targetId = createdDoc.RootElement.GetProperty("id").GetGuid();

        using var targetClient = _factory.CreateClient();
        var login = await targetClient.PostAsJsonAsync("/api/v1/auth/dev/login", new { userId = targetId });
        login.EnsureSuccessStatusCode();
        using var loginDoc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var refreshToken = loginDoc.RootElement.GetProperty("refreshToken").GetString();

        var update = await ownerClient.PutAsJsonAsync($"/api/v1/admin/users/{targetId}", new
        {
            role = "RA",
            sectionId = DevelopmentSeedIds.NorthSectionAId,
            confirmSensitiveChange = true
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var refresh = await targetClient.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Student_and_out_of_scope_staff_denied_housing_confirmation()
    {
        var pending = await CreatePendingSelfReportStudentAsync(
            "dorn",
            "1",
            "108",
            "C-A");

        using var studentClient = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await studentClient.GetAsync("/api/v1/housing-confirmations/pending")).StatusCode);

        // RA for Fesenmyer Floor 1 North should not see Dorn pending.
        using var raClient = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        var pendingList = await raClient.GetAsync("/api/v1/housing-confirmations/pending");
        pendingList.EnsureSuccessStatusCode();
        using var listDoc = JsonDocument.Parse(await pendingList.Content.ReadAsStringAsync());
        Assert.DoesNotContain(
            listDoc.RootElement.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("userId").GetGuid() == pending.Id);

        var confirm = await raClient.PostAsJsonAsync(
            $"/api/v1/housing-confirmations/{pending.Id}/confirm",
            new { expectedUpdatedAt = pending.UpdatedAt });
        Assert.Equal(HttpStatusCode.Forbidden, confirm.StatusCode);
    }

    [Fact]
    public async Task In_scope_rd_can_confirm_unique_mapping_and_ambiguous_requires_section()
    {
        await ClearOwnersAsync();
        // Dorn Floor 1 maps uniquely to SectionId(20). Catalog: DN-108C-A → room 108 / bed C-A.
        var pending = await CreatePendingSelfReportStudentAsync("dorn", "1", "108", "C-A");

        using var rdClient = await ClientForAsync(DevelopmentSeedIds.RdNorthHallId);
        var list = await rdClient.GetAsync("/api/v1/housing-confirmations/pending");
        list.EnsureSuccessStatusCode();
        using var listDoc = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Contains(
            listDoc.RootElement.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("userId").GetGuid() == pending.Id);

        var confirm = await rdClient.PostAsJsonAsync(
            $"/api/v1/housing-confirmations/{pending.Id}/confirm",
            new { expectedUpdatedAt = pending.UpdatedAt });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        Assert.True(await db.HousingAssignmentsSet.AnyAsync(assignment =>
            assignment.UserId == pending.Id &&
            assignment.SectionId == DevelopmentSeedIds.SectionId(20) &&
            assignment.Status == AssignmentStatus.Active));

        // Ambiguous: Livingston Alexander floor 1 has North/South. Catalog: LA-106-A.
        var ambiguous = await CreatePendingSelfReportStudentAsync("livingston-alexander", "1", "106", "A");
        using var ownerClient = await ClientForAsync(await BootstrapOwnerAsync($"owner.conf.{Guid.NewGuid():N}@example.edu"));
        var ambiguousConfirm = await ownerClient.PostAsJsonAsync(
            $"/api/v1/housing-confirmations/{ambiguous.Id}/confirm",
            new { expectedUpdatedAt = ambiguous.UpdatedAt });
        Assert.Equal(HttpStatusCode.Conflict, ambiguousConfirm.StatusCode);
        Assert.Contains("SECTION_MAPPING_AMBIGUOUS", await ambiguousConfirm.Content.ReadAsStringAsync());

        var resolved = await ownerClient.PostAsJsonAsync(
            $"/api/v1/housing-confirmations/{ambiguous.Id}/confirm",
            new
            {
                sectionId = DevelopmentSeedIds.SectionId(3),
                expectedUpdatedAt = ambiguous.UpdatedAt
            });
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
    }

    [Fact]
    public async Task Stale_pending_confirmation_is_rejected()
    {
        await ClearOwnersAsync();
        var ownerId = await BootstrapOwnerAsync($"owner.stale.{Guid.NewGuid():N}@example.edu");
        var pending = await CreatePendingSelfReportStudentAsync("hemingway", null, "01", "2A");

        using var client = await ClientForAsync(ownerId);
        var stale = await client.PostAsJsonAsync(
            $"/api/v1/housing-confirmations/{pending.Id}/confirm",
            new { expectedUpdatedAt = pending.UpdatedAt.AddMinutes(-5) });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("PENDING_STALE", await stale.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Current_user_exposes_isOwner_flag()
    {
        await ClearOwnersAsync();
        var ownerId = await BootstrapOwnerAsync($"owner.me.{Guid.NewGuid():N}@example.edu");
        using var ownerClient = await ClientForAsync(ownerId);
        using var meDoc = JsonDocument.Parse(await (await ownerClient.GetAsync("/api/v1/users/me")).Content.ReadAsStringAsync());
        Assert.True(meDoc.RootElement.GetProperty("isOwner").GetBoolean());

        using var adminClient = await ClientForAsync(DevelopmentSeedIds.HousingAdminId);
        using var adminDoc = JsonDocument.Parse(await (await adminClient.GetAsync("/api/v1/users/me")).Content.ReadAsStringAsync());
        Assert.False(adminDoc.RootElement.GetProperty("isOwner").GetBoolean());
    }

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

    private async Task<Guid> BootstrapOwnerAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var bootstrap = scope.ServiceProvider.GetRequiredService<OwnerBootstrapService>();
        var result = await bootstrap.BootstrapAsync(email, confirmed: true);
        Assert.True(result.Succeeded, result.Message);
        return result.UserId!.Value;
    }

    private async Task ClearOwnersAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        foreach (var owner in await db.UsersSet.Where(user => user.IsOwner).ToListAsync())
        {
            owner.IsOwner = false;
        }

        await db.SaveChangesAsync();
    }

    private async Task<User> CreatePendingSelfReportStudentAsync(
        string houseCode,
        string? floorCode,
        string roomCode,
        string bedCode)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var now = DateTimeOffset.UtcNow;
        var id = Guid.NewGuid();
        var email = $"pending.{id:N}@example.edu";
        var user = new User
        {
            Id = id,
            UniversityUserId = $"pending:{email}",
            Email = email,
            NormalizedEmail = email,
            DisplayName = "Pending Student",
            FirstName = "Pending",
            LastName = "Student",
            ClassStanding = houseCode is "fesermayer" or "livingston-alexander"
                ? ClassStanding.Freshman
                : ClassStanding.Upperclassman,
            Role = UserRole.Student,
            IsActive = true,
            OnboardingCompletedAt = now,
            SelfReportedHouseCode = houseCode,
            SelfReportedFloorCode = floorCode,
            SelfReportedRoomCode = roomCode,
            SelfReportedBedLocationCode = bedCode,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.UsersSet.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}
