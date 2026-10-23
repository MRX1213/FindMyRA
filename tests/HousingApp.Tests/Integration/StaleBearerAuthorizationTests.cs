using System.Net;
using System.Net.Http.Json;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Tests.Integration;

public class StaleBearerAuthorizationTests
{
    [Theory]
    [InlineData("/api/v1/supply-requests")]
    [InlineData("/api/v1/tasks")]
    [InlineData("/api/v1/conversations")]
    [InlineData("/api/v1/users/me")]
    [InlineData("/api/v1/admin/users")]
    public async Task Deactivated_user_bearer_is_rejected_by_shared_pipeline(string endpoint)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var token = await TestAuthHelper.LoginAsync(client, DevelopmentSeedIds.RaNorthAId);
        TestAuthHelper.SetBearerToken(client, token);
        await MutateAsync(factory, async db =>
        {
            (await db.UsersSet.SingleAsync(u => u.Id == DevelopmentSeedIds.RaNorthAId)).IsActive = false;
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(endpoint)).StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/supply-requests")]
    [InlineData("/api/v1/tasks")]
    [InlineData("/api/v1/conversations")]
    [InlineData("/api/v1/users/me")]
    public async Task Changed_role_bearer_is_rejected_by_shared_pipeline(string endpoint)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        TestAuthHelper.SetBearerToken(client, await TestAuthHelper.LoginAsync(client, DevelopmentSeedIds.RaNorthAId));
        await MutateAsync(factory, async db =>
        {
            (await db.UsersSet.SingleAsync(u => u.Id == DevelopmentSeedIds.RaNorthAId)).Role = UserRole.Student;
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(endpoint)).StatusCode);
    }

    [Fact]
    public async Task Revoking_sessions_rejects_existing_access_token()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        TestAuthHelper.SetBearerToken(client, await TestAuthHelper.LoginAsync(client, DevelopmentSeedIds.RaNorthAId));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/users/me")).StatusCode);
        await MutateAsync(factory, async db =>
        {
            foreach (var session in await db.RefreshTokensSet.Where(t => t.UserId == DevelopmentSeedIds.RaNorthAId).ToListAsync())
                session.RevokedAt = DateTimeOffset.UtcNow;
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/users/me")).StatusCode);
    }

    [Theory]
    [InlineData("list")]
    [InlineData("login")]
    [InlineData("role")]
    [InlineData("refresh")]
    public async Task Owner_is_excluded_from_anonymous_development_authentication(string operation)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/dev/login", new DevLoginRequest(DevelopmentSeedIds.HousingAdminId));
        var original = (await login.Content.ReadFromJsonAsync<TokenResponse>())!;
        await MutateAsync(factory, async db =>
        {
            (await db.UsersSet.SingleAsync(u => u.Id == DevelopmentSeedIds.HousingAdminId)).IsOwner = true;
        });
        if (operation == "list")
        {
            var users = (await client.GetFromJsonAsync<DevUserSummary[]>("/api/v1/auth/dev/users"))!;
            Assert.DoesNotContain(users, u => u.Id == DevelopmentSeedIds.HousingAdminId);
        }
        else if (operation == "login")
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/dev/login", new DevLoginRequest(DevelopmentSeedIds.HousingAdminId))).StatusCode);
        else if (operation == "role")
            Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/v1/auth/dev/users/{DevelopmentSeedIds.HousingAdminId}/role", new { role = "Student" })).StatusCode);
        else
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(original.RefreshToken))).StatusCode);
        using var scope = factory.Services.CreateScope();
        var owner = await scope.ServiceProvider.GetRequiredService<HousingDbContext>().UsersSet.SingleAsync(u => u.Id == DevelopmentSeedIds.HousingAdminId);
        Assert.True(owner.IsOwner);
        Assert.Equal(UserRole.HousingAdmin, owner.Role);
    }

    [Fact]
    public async Task Owner_otp_can_authenticate_and_refresh_without_dev_bypass()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        const string email = "owner.otp@example.edu";
        await MutateAsync(factory, async db =>
        {
            var owner = await db.UsersSet.SingleAsync(u => u.Id == DevelopmentSeedIds.HousingAdminId);
            owner.IsOwner = true;
            owner.Email = email;
            owner.NormalizedEmail = email;
        });
        var request = await client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email });
        request.EnsureSuccessStatusCode();
        var challenge = (await request.Content.ReadFromJsonAsync<EmailCodeRequestResponse>())!;
        var verify = await client.PostAsJsonAsync("/api/v1/auth/email-code/verify", new EmailCodeVerifyRequest(challenge.ChallengeId, email, factory.LoginCodeEmailSender.CodeFor(email)));
        verify.EnsureSuccessStatusCode();
        var first = (await verify.Content.ReadFromJsonAsync<TokenResponse>())!;
        TestAuthHelper.SetBearerToken(client, first.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/users")).StatusCode);
        var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(first.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var second = (await refresh.Content.ReadFromJsonAsync<TokenResponse>())!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/users")).StatusCode);
        TestAuthHelper.SetBearerToken(client, second.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/users")).StatusCode);
    }

    [Fact]
    public async Task Development_role_round_trip_cannot_restore_revoked_bearer_or_refresh()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/dev/login", new DevLoginRequest(DevelopmentSeedIds.RaNorthAId));
        var original = (await login.Content.ReadFromJsonAsync<TokenResponse>())!;
        foreach (var role in new[] { "Student", "RA" })
        {
            var update = await client.PutAsJsonAsync($"/api/v1/auth/dev/users/{DevelopmentSeedIds.RaNorthAId}/role", new { role });
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        }
        TestAuthHelper.SetBearerToken(client, original.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/tasks")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(original.RefreshToken))).StatusCode);
        TestAuthHelper.SetBearerToken(client, await TestAuthHelper.LoginAsync(client, DevelopmentSeedIds.RaNorthAId));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/tasks")).StatusCode);
    }

    private static async Task MutateAsync(CustomWebApplicationFactory factory, Func<HousingDbContext, Task> mutation)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        await mutation(db);
        await db.SaveChangesAsync();
    }
}
