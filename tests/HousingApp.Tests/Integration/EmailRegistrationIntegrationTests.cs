using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Tests.Integration;

public class EmailRegistrationIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public EmailRegistrationIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Unknown_allowed_school_email_receives_code_and_creates_student_on_verify()
    {
        const string email = "new.student@example.edu";
        var requestResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request",
            new { email });

        Assert.Equal(HttpStatusCode.Accepted, requestResponse.StatusCode);
        using var requestDocument = JsonDocument.Parse(await requestResponse.Content.ReadAsStringAsync());
        var challengeId = requestDocument.RootElement.GetProperty("challengeId").GetGuid();
        Assert.True(_factory.LoginCodeEmailSender.HasCodeFor(email));

        var code = _factory.LoginCodeEmailSender.CodeFor(email);
        var verifyResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId, email, code });

        Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);
        var tokens = await verifyResponse.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(tokens);
        Assert.Equal("Student", tokens.Role);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var user = await db.UsersSet.SingleAsync(item => item.NormalizedEmail == email);
        Assert.Equal(UserRole.Student, user.Role);
        Assert.True(user.IsActive);
        Assert.Equal(tokens.UserId, user.Id);
        Assert.False(await db.HousingAssignmentsSet.AnyAsync(item => item.UserId == user.Id));

        var replay = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId, email, code });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task Existing_active_account_request_uses_login_purpose_and_preserves_identity_role()
    {
        const string email = "dev.rd@example.edu";
        Guid originalId;
        UserRole originalRole;
        string originalDisplayName;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var user = await db.UsersSet.SingleAsync(item => item.NormalizedEmail == email);
            originalId = user.Id;
            originalRole = user.Role;
            originalDisplayName = user.DisplayName;
            Assert.Equal(UserRole.RD, originalRole);
        }

        var requestResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request",
            new { email });
        Assert.Equal(HttpStatusCode.Accepted, requestResponse.StatusCode);
        Assert.Equal(EmailAuthPurpose.Login, _factory.LoginCodeEmailSender.PurposeFor(email));

        using var requestDocument = JsonDocument.Parse(await requestResponse.Content.ReadAsStringAsync());
        var challengeId = requestDocument.RootElement.GetProperty("challengeId").GetGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var challenge = await db.EmailLoginChallengesSet.SingleAsync(item => item.Id == challengeId);
            Assert.Equal(EmailAuthPurpose.Login, challenge.Purpose);
            Assert.Equal(originalId, challenge.UserId);
        }

        var code = _factory.LoginCodeEmailSender.CodeFor(email);
        var verifyResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId, email, code });

        Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);
        var tokens = await verifyResponse.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.Equal(originalId, tokens!.UserId);
        Assert.Equal(originalRole.ToString(), tokens.Role);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            Assert.Equal(1, await db.UsersSet.CountAsync(item => item.NormalizedEmail == email));
            var user = await db.UsersSet.SingleAsync(item => item.NormalizedEmail == email);
            Assert.Equal(originalId, user.Id);
            Assert.Equal(originalRole, user.Role);
            Assert.Equal(originalDisplayName, user.DisplayName);
        }
    }

    [Fact]
    public async Task Unknown_account_request_uses_registration_purpose_and_creates_no_user_before_verify()
    {
        const string email = "intent.register@example.edu";
        var requestResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request",
            new { email });

        Assert.Equal(HttpStatusCode.Accepted, requestResponse.StatusCode);
        Assert.True(_factory.LoginCodeEmailSender.HasCodeFor(email));
        Assert.Equal(EmailAuthPurpose.Registration, _factory.LoginCodeEmailSender.PurposeFor(email));

        using var requestDocument = JsonDocument.Parse(await requestResponse.Content.ReadAsStringAsync());
        var challengeId = requestDocument.RootElement.GetProperty("challengeId").GetGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            Assert.False(await db.UsersSet.AnyAsync(item => item.NormalizedEmail == email));
            var challenge = await db.EmailLoginChallengesSet.SingleAsync(item => item.Id == challengeId);
            Assert.Equal(EmailAuthPurpose.Registration, challenge.Purpose);
            Assert.Null(challenge.UserId);
        }
    }

    [Fact]
    public async Task Email_code_request_response_does_not_leak_account_existence()
    {
        const string knownEmail = "dev.student1@example.edu";
        const string unknownEmail = "intent.unknown@example.edu";

        var knownResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request",
            new { email = knownEmail });
        var unknownResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request",
            new { email = unknownEmail });

        Assert.Equal(HttpStatusCode.Accepted, knownResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknownResponse.StatusCode);

        using var knownDocument = JsonDocument.Parse(await knownResponse.Content.ReadAsStringAsync());
        using var unknownDocument = JsonDocument.Parse(await unknownResponse.Content.ReadAsStringAsync());
        var knownRoot = knownDocument.RootElement;
        var unknownRoot = unknownDocument.RootElement;

        Assert.Equal(
            knownRoot.EnumerateObject().Select(property => property.Name).OrderBy(name => name),
            unknownRoot.EnumerateObject().Select(property => property.Name).OrderBy(name => name));
        Assert.Equal(
            knownRoot.GetProperty("message").GetString(),
            unknownRoot.GetProperty("message").GetString());
        Assert.False(knownRoot.TryGetProperty("purpose", out _));
        Assert.False(knownRoot.TryGetProperty("exists", out _));
        Assert.False(knownRoot.TryGetProperty("accountExists", out _));
        Assert.False(knownRoot.TryGetProperty("isRegistration", out _));
        Assert.False(unknownRoot.TryGetProperty("purpose", out _));
        Assert.False(unknownRoot.TryGetProperty("exists", out _));
    }

    [Fact]
    public async Task Known_staff_email_login_retains_existing_role()
    {
        const string email = "dev.ra.001@example.edu";
        var requestResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request",
            new { email });
        Assert.Equal(HttpStatusCode.Accepted, requestResponse.StatusCode);
        using var requestDocument = JsonDocument.Parse(await requestResponse.Content.ReadAsStringAsync());
        var challengeId = requestDocument.RootElement.GetProperty("challengeId").GetGuid();
        var code = _factory.LoginCodeEmailSender.CodeFor(email);

        var verifyResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId, email, code });

        Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);
        var tokens = await verifyResponse.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.Equal(DevelopmentSeedIds.RaNorthAId, tokens!.UserId);
        Assert.Equal("RA", tokens.Role);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var user = await db.UsersSet.SingleAsync(item => item.Id == DevelopmentSeedIds.RaNorthAId);
        Assert.Equal(UserRole.RA, user.Role);
    }

    [Fact]
    public async Task Inactive_account_is_not_reactivated_by_email_code_login()
    {
        const string email = "inactive.selfserve@example.edu";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.UsersSet.Add(new Domain.Entities.User
            {
                Id = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeee0001"),
                UniversityUserId = $"pending:{email}",
                Email = email,
                NormalizedEmail = email,
                DisplayName = "Inactive Self Serve",
                Role = UserRole.Student,
                IsActive = false,
                CreatedAt = now,
                UpdatedAt = now
            });
            await db.SaveChangesAsync();
        }

        var requestResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request",
            new { email });
        Assert.Equal(HttpStatusCode.Accepted, requestResponse.StatusCode);
        Assert.False(_factory.LoginCodeEmailSender.HasCodeFor(email));

        using var requestDocument = JsonDocument.Parse(await requestResponse.Content.ReadAsStringAsync());
        var challengeId = requestDocument.RootElement.GetProperty("challengeId").GetGuid();
        var verifyResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId, email, code = "123456" });
        Assert.Equal(HttpStatusCode.Unauthorized, verifyResponse.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var user = await db.UsersSet.SingleAsync(item => item.NormalizedEmail == email);
            Assert.False(user.IsActive);
            Assert.Equal(1, await db.UsersSet.CountAsync(item => item.NormalizedEmail == email));
        }
    }

    [Fact]
    public async Task Concurrent_first_time_verification_creates_only_one_student()
    {
        const string email = "race.student@example.edu";
        var request = await _client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email });
        using var document = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
        var challengeId = document.RootElement.GetProperty("challengeId").GetGuid();
        var code = _factory.LoginCodeEmailSender.CodeFor(email);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            _factory.CreateClient().PostAsJsonAsync(
                "/api/v1/auth/email-code/verify",
                new { challengeId, email, code })));

        Assert.Single(attempts, item => item.StatusCode == HttpStatusCode.OK);
        Assert.Single(attempts, item => item.StatusCode == HttpStatusCode.Unauthorized);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        Assert.Equal(1, await db.UsersSet.CountAsync(item => item.NormalizedEmail == email));
    }
}
