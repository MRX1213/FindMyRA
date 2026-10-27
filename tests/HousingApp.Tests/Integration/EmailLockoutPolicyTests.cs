using System.Net;
using System.Net.Http.Json;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Application.Services;
using HousingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace HousingApp.Tests.Integration;

public class EmailLockoutPolicyTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task Configured_limit_locks_at_exact_boundary_and_cooldown_does_not_reset_it(int limit)
    {
        using var factory = new CustomWebApplicationFactory(limit);
        using var client = factory.CreateClient();
        Assert.Equal(limit, factory.Services.GetRequiredService<IOptions<EmailLoginOptions>>().Value.MaxVerificationAttempts);
        var request = await RequestAsync(client);
        var code = factory.LoginCodeEmailSender.CodeFor(Email);
        var wrongCode = code == "000000" ? "111111" : "000000";
        for (var i = 1; i <= limit; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await VerifyAsync(client, request.ChallengeId, wrongCode)).StatusCode);
            using var scope = factory.Services.CreateScope();
            var row = await scope.ServiceProvider.GetRequiredService<HousingDbContext>().EmailLoginChallengesSet.FindAsync(request.ChallengeId);
            Assert.Equal(i, row!.FailedAttempts);
            Assert.Equal(i == limit, row.ConsumedAt is not null);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await VerifyAsync(client, request.ChallengeId, code)).StatusCode);
        var suppressed = await RequestAsync(client);
        Assert.Equal(request.ChallengeId, suppressed.ChallengeId);
        Assert.Equal(1, factory.LoginCodeEmailSender.SendCountFor(Email));
        Assert.Equal(HttpStatusCode.Unauthorized, (await VerifyAsync(client, suppressed.ChallengeId, code)).StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            Assert.Empty(await db.RefreshTokensSet.ToListAsync());
            var row = await db.EmailLoginChallengesSet.FindAsync(request.ChallengeId);
            row!.CreatedAt = row.CreatedAt.AddSeconds(-61);
            await db.SaveChangesAsync();
        }
        var resent = await RequestAsync(client);
        Assert.NotEqual(request.ChallengeId, resent.ChallengeId);
        Assert.Equal(2, factory.LoginCodeEmailSender.SendCountFor(Email));
        Assert.Equal(HttpStatusCode.Unauthorized, (await VerifyAsync(client, request.ChallengeId, code)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(client, resent.ChallengeId, factory.LoginCodeEmailSender.CodeFor(Email))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await VerifyAsync(client, resent.ChallengeId, factory.LoginCodeEmailSender.CodeFor(Email))).StatusCode);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task Correct_code_is_accepted_with_one_attempt_remaining(int limit)
    {
        using var factory = new CustomWebApplicationFactory(limit);
        using var client = factory.CreateClient();
        var request = await RequestAsync(client);
        var code = factory.LoginCodeEmailSender.CodeFor(Email);
        for (var i = 0; i < limit - 1; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await VerifyAsync(client, request.ChallengeId, code == "000000" ? "111111" : "000000")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(client, request.ChallengeId, code)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await VerifyAsync(client, request.ChallengeId, code)).StatusCode);
    }

    [Theory]
    [InlineData("Development", 10)]
    [InlineData("Production", 5)]
    public async Task Actual_app_binding_without_test_policy_override_is_explicit(string environment, int limit)
    {
        Assert.Equal(5, new EmailLoginOptions().MaxVerificationAttempts);
        using var factory = new CustomWebApplicationFactory(null);
        using var host = factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment));
        using var client = host.CreateClient();
        Assert.Equal(limit, host.Services.GetRequiredService<IOptions<EmailLoginOptions>>().Value.MaxVerificationAttempts);
        var request = await RequestAsync(client);
        var code = factory.LoginCodeEmailSender.CodeFor(Email);
        for (var i = 0; i < limit; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await VerifyAsync(client, request.ChallengeId, code == "000000" ? "111111" : "000000")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await VerifyAsync(client, request.ChallengeId, code)).StatusCode);
    }

    private const string Email = "dev.student2@example.edu";
    private static async Task<EmailCodeRequestResponse> RequestAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/email-code/request", new { email = Email });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmailCodeRequestResponse>())!;
    }
    private static Task<HttpResponseMessage> VerifyAsync(HttpClient client, Guid challengeId, string code) =>
        client.PostAsJsonAsync("/api/v1/auth/email-code/verify", new { challengeId, email = Email, code });
}
