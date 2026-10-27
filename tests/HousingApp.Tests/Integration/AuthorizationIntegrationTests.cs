using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace HousingApp.Tests.Integration;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = Guid.NewGuid().ToString();
    private readonly int? _maxVerificationAttempts;
    public CustomWebApplicationFactory() : this(5) { }
    internal CustomWebApplicationFactory(int? maxVerificationAttempts) => _maxVerificationAttempts = maxVerificationAttempts;
    public TestLoginCodeEmailSender LoginCodeEmailSender { get; } = new();

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("RateLimit:PermitLimit", "10000");
        builder.UseSetting("EmailLogin:AllowedDomains:0", "example.edu");
        builder.UseSetting("EmailLogin:CodeHashKey", "integration-test-email-code-key-32-characters");
        // Development explicitly allows ten; security behavior tests exercise the source-default policy.
        if (_maxVerificationAttempts is { } maxAttempts)
            builder.UseSetting("EmailLogin:MaxVerificationAttempts", maxAttempts.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ILoginCodeEmailQueue>();
            services.AddSingleton<ILoginCodeEmailQueue>(LoginCodeEmailSender);
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<HousingDbContext>));
            if (descriptor is not null)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<HousingDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            var timeProviderDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(TimeProvider));
            if (timeProviderDescriptor is not null)
            {
                services.Remove(timeProviderDescriptor);
            }

            services.AddSingleton<TimeProvider>(
                new FixedTimeProvider(new DateTimeOffset(2026, 7, 31, 12, 0, 0, TimeSpan.Zero)));

            var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            db.Database.EnsureCreated();
            DevelopmentSeedData.Seed(db);
        });
    }
}

public sealed class TestLoginCodeEmailSender : ILoginCodeEmailQueue
{
    private readonly Dictionary<string, string> _codes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EmailAuthPurpose> _purposes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _sendCounts = new(StringComparer.OrdinalIgnoreCase);
    public bool FailDelivery { get; set; }

    public bool TryEnqueue(LoginCodeEmailMessage message)
    {
        if (FailDelivery)
        {
            return false;
        }

        if (message.Recipient is not null)
        {
            _codes[message.Recipient] = message.Code;
            _purposes[message.Recipient] = message.Purpose;
            _sendCounts[message.Recipient] = _sendCounts.GetValueOrDefault(message.Recipient) + 1;
        }

        return true;
    }

    public string CodeFor(string email) => _codes[email];
    public bool HasCodeFor(string email) => _codes.ContainsKey(email);
    public EmailAuthPurpose PurposeFor(string email) => _purposes[email];
    public int SendCountFor(string email) => _sendCounts.GetValueOrDefault(email);
}

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}

public static class TestAuthHelper
{
    public static async Task<string> LoginAsync(HttpClient client, Guid userId)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/dev/login", new DevLoginRequest(userId));
        response.EnsureSuccessStatusCode();
        var tokenResponse = await response.Content.ReadFromJsonAsync<TokenResponse>();
        return tokenResponse!.AccessToken;
    }

    public static void SetBearerToken(HttpClient client, string accessToken)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    }
}

public class AuthorizationIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AuthorizationIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Active_preprovisioned_user_can_login_with_an_emailed_one_time_code()
    {
        const string email = "dev.student1@example.edu";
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
        Assert.Equal(DevelopmentSeedIds.Student1Id, tokens!.UserId);

        var replayResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId, email, code });
        Assert.Equal(HttpStatusCode.Unauthorized, replayResponse.StatusCode);
    }

    [Fact]
    public async Task Email_code_request_does_not_reveal_unknown_accounts_and_uses_generic_response()
    {
        const string email = "unknown.enumeration@example.edu";
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request",
            new { email });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.NotEqual(Guid.Empty, document.RootElement.GetProperty("challengeId").GetGuid());
        Assert.Contains("eligible", document.RootElement.GetProperty("message").GetString());
        Assert.True(_factory.LoginCodeEmailSender.HasCodeFor(email));
    }

    [Fact]
    public async Task Email_code_request_rejects_non_school_domains()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request",
            new { email = "person@gmail.com" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("EMAIL_DOMAIN_NOT_ALLOWED", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Email_delivery_failure_does_not_reveal_that_an_account_exists()
    {
        _factory.LoginCodeEmailSender.FailDelivery = true;
        try
        {
            var response = await _client.PostAsJsonAsync(
                "/api/v1/auth/email-code/request",
                new { email = "dorn.c315@example.edu" });

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }
        finally
        {
            _factory.LoginCodeEmailSender.FailDelivery = false;
        }
    }

    [Fact]
    public async Task Email_code_is_hashed_limited_to_five_attempts_and_resend_is_cooled_down()
    {
        const string email = "dev.student2@example.edu";
        var first = await _client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email });
        using var firstDocument = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        var challengeId = firstDocument.RootElement.GetProperty("challengeId").GetGuid();
        var code = _factory.LoginCodeEmailSender.CodeFor(email);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var challenge = await db.EmailLoginChallengesSet.FindAsync(challengeId);
            Assert.NotNull(challenge);
            Assert.NotEqual(code, challenge.CodeHash);
            Assert.DoesNotContain(code, challenge.CodeHash);
        }

        var second = await _client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email });
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Equal(1, _factory.LoginCodeEmailSender.SendCountFor(email));

        var wrongCode = code == "000000" ? "111111" : "000000";
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var wrong = await _client.PostAsJsonAsync(
                "/api/v1/auth/email-code/verify",
                new { challengeId, email, code = wrongCode });
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        var locked = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId, email, code });
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
    }

    [Fact]
    public async Task Expired_email_code_and_code_for_deactivated_user_are_rejected()
    {
        const string expiredEmail = "dev.student4@example.edu";
        var expiredRequest = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request", new { email = expiredEmail });
        using var expiredDocument = JsonDocument.Parse(await expiredRequest.Content.ReadAsStringAsync());
        var expiredChallengeId = expiredDocument.RootElement.GetProperty("challengeId").GetGuid();
        var expiredCode = _factory.LoginCodeEmailSender.CodeFor(expiredEmail);

        const string inactiveEmail = "dev.student5@example.edu";
        var inactiveRequest = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/request", new { email = inactiveEmail });
        using var inactiveDocument = JsonDocument.Parse(await inactiveRequest.Content.ReadAsStringAsync());
        var inactiveChallengeId = inactiveDocument.RootElement.GetProperty("challengeId").GetGuid();
        var inactiveCode = _factory.LoginCodeEmailSender.CodeFor(inactiveEmail);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var expiredChallenge = await db.EmailLoginChallengesSet.FindAsync(expiredChallengeId);
            expiredChallenge!.ExpiresAt = DateTimeOffset.MinValue;
            var inactiveUser = await db.UsersSet.FindAsync(DevelopmentSeedIds.Student5Id);
            inactiveUser!.IsActive = false;
            await db.SaveChangesAsync();
        }

        var expired = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId = expiredChallengeId, email = expiredEmail, code = expiredCode });
        var inactive = await _client.PostAsJsonAsync(
            "/api/v1/auth/email-code/verify",
            new { challengeId = inactiveChallengeId, email = inactiveEmail, code = inactiveCode });

        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, inactive.StatusCode);
    }

    [Fact]
    public async Task Concurrent_email_code_replay_issues_only_one_session()
    {
        const string email = "dev.student3@example.edu";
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
    }

    [Fact]
    public async Task Development_auth_endpoints_are_not_available_in_production()
    {
        using var productionFactory = _factory.WithWebHostBuilder(builder =>
            builder.UseEnvironment(Environments.Production));
        using var client = productionFactory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync("/api/v1/auth/dev/users")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync("/api/v1/auth/dev/login",
                new DevLoginRequest(DevelopmentSeedIds.Student1Id))).StatusCode);
    }

    [Fact]
    public async Task Student_can_access_own_supply_request()
    {
        var token = await TestAuthHelper.LoginAsync(_client, DevelopmentSeedIds.Student1Id);
        TestAuthHelper.SetBearerToken(_client, token);

        var response = await _client.GetAsync($"/api/v1/supply-requests/{DevelopmentSeedIds.SampleRequest1Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Student_cannot_access_other_section_supply_request_via_direct_id()
    {
        var token = await TestAuthHelper.LoginAsync(_client, DevelopmentSeedIds.Student4Id);
        TestAuthHelper.SetBearerToken(_client, token);

        var response = await _client.GetAsync($"/api/v1/supply-requests/{DevelopmentSeedIds.SampleRequest1Id}");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("REQUEST_NOT_AUTHORIZED", body);
    }

    [Fact]
    public async Task RA_can_access_request_in_assigned_section()
    {
        var token = await TestAuthHelper.LoginAsync(_client, DevelopmentSeedIds.RaNorthAId);
        TestAuthHelper.SetBearerToken(_client, token);

        var response = await _client.GetAsync($"/api/v1/supply-requests/{DevelopmentSeedIds.SampleRequest1Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RA_cannot_access_request_outside_assigned_section()
    {
        var token = await TestAuthHelper.LoginAsync(_client, DevelopmentSeedIds.RaSouthBId);
        TestAuthHelper.SetBearerToken(_client, token);

        var response = await _client.GetAsync($"/api/v1/supply-requests/{DevelopmentSeedIds.SampleRequest1Id}");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_user_cannot_access_current_user_profile()
    {
        var response = await _client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Authenticated_student_receives_current_profile_with_assignment()
    {
        var token = await TestAuthHelper.LoginAsync(_client, DevelopmentSeedIds.Student1Id);
        TestAuthHelper.SetBearerToken(_client, token);

        var response = await _client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal(DevelopmentSeedIds.Student1Id.ToString(), root.GetProperty("id").GetString());
        Assert.Equal("Student", root.GetProperty("role").GetString());
        Assert.Equal(DevelopmentSeedIds.NorthSectionAId.ToString(), root.GetProperty("currentHousingAssignment").GetProperty("sectionId").GetString());
    }
}
