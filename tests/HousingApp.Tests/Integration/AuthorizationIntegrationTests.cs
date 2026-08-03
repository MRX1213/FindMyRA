using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Tests.Integration;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("RateLimit:PermitLimit", "10000");
        builder.ConfigureServices(services =>
        {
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
    private readonly HttpClient _client;

    public AuthorizationIntegrationTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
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
