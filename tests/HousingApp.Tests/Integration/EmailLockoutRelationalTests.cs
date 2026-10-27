using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Application.Services;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Authorization;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HousingApp.Tests.Integration;

public class EmailLockoutRelationalTests
{
    [LocalPostgresFact]
    public async Task Simultaneous_incorrect_attempts_all_count_and_lock_the_challenge()
    {
        await using var fixture = await Fixture.CreateAsync();
        var gate = new SaveGate(5);
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            await using var db = fixture.Context(gate);
            return await fixture.Service(db).VerifyAsync(fixture.Request("000000"));
        }));
        Assert.All(results, Assert.Null);
        await using var read = fixture.Context();
        var challenge = await read.EmailLoginChallengesSet.SingleAsync();
        Assert.Equal(5, challenge.FailedAttempts);
        Assert.NotNull(challenge.ConsumedAt);
        Assert.Null(await fixture.Service(read).VerifyAsync(fixture.Request("123456")));
        Assert.Empty(await read.RefreshTokensSet.ToListAsync());
    }

    [LocalPostgresFact]
    public async Task Final_incorrect_attempt_wins_against_stale_correct_verification()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using (var setup = fixture.Context())
        {
            (await setup.EmailLoginChallengesSet.SingleAsync()).FailedAttempts = 4;
            await setup.SaveChangesAsync();
        }
        var gate = new SaveGate(2, holdFirst: true);
        await using var correctDb = fixture.Context(gate);
        var correct = fixture.Service(correctDb).VerifyAsync(fixture.Request("123456"));
        await gate.FirstArrived.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await using (var wrongDb = fixture.Context(gate))
            Assert.Null(await fixture.Service(wrongDb).VerifyAsync(fixture.Request("000000")));
        gate.ReleaseFirst.TrySetResult();
        Assert.Null(await correct);
        await using var read = fixture.Context();
        Assert.Equal(5, (await read.EmailLoginChallengesSet.SingleAsync()).FailedAttempts);
        Assert.Empty(await read.RefreshTokensSet.ToListAsync());
        Assert.Null(await fixture.Service(read).VerifyAsync(fixture.Request("123456")));
    }

    [LocalPostgresFact]
    public async Task Correct_verification_can_win_before_final_incorrect_attempt_but_never_replay()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using (var setup = fixture.Context())
        {
            (await setup.EmailLoginChallengesSet.SingleAsync()).FailedAttempts = 4;
            await setup.SaveChangesAsync();
        }
        var gate = new SaveGate(2, holdFirst: true);
        await using var wrongDb = fixture.Context(gate);
        var wrong = fixture.Service(wrongDb).VerifyAsync(fixture.Request("000000"));
        await gate.FirstArrived.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await using (var correctDb = fixture.Context(gate))
            Assert.NotNull(await fixture.Service(correctDb).VerifyAsync(fixture.Request("123456")));
        gate.ReleaseFirst.TrySetResult();
        Assert.Null(await wrong);
        await using var read = fixture.Context();
        Assert.Single(await read.RefreshTokensSet.ToListAsync());
        Assert.Null(await fixture.Service(read).VerifyAsync(fixture.Request("123456")));
    }

    [LocalPostgresFact]
    public async Task Simultaneous_correct_attempts_issue_exactly_one_persisted_session()
    {
        await using var fixture = await Fixture.CreateAsync();
        var gate = new SaveGate(2);
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            await using var db = fixture.Context(gate);
            return await fixture.Service(db).VerifyAsync(fixture.Request("123456"));
        }));
        Assert.Single(results, item => item is not null);
        await using var read = fixture.Context();
        Assert.Single(await read.RefreshTokensSet.ToListAsync());
        Assert.Null(await fixture.Service(read).VerifyAsync(fixture.Request("123456")));
    }

    private sealed class SaveGate(int participants, bool holdFirst = false) : SaveChangesInterceptor
    {
        private int _arrived;
        private readonly TaskCompletionSource _allArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource FirstArrived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseFirst { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!eventData.Context!.ChangeTracker.Entries<EmailLoginChallenge>().Any(e => e.State == EntityState.Modified))
                return result;
            var arrival = Interlocked.Increment(ref _arrived);
            if (arrival > participants) return result;
            FirstArrived.TrySetResult();
            if (holdFirst)
            {
                if (arrival == 1) await ReleaseFirst.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            else
            {
                if (arrival == participants) _allArrived.TrySetResult();
                await _allArrived.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }

    private sealed class Fixture(string connection) : IAsyncDisposable
    {
        private readonly Guid _id = Guid.NewGuid();
        private readonly EmailLoginOptions _options = new() { AllowedDomains = ["example.edu"], CodeHashKey = "relational-test-only-hash-key-32-characters" };
        public HousingDbContext Context(IInterceptor? interceptor = null)
        {
            var builder = new DbContextOptionsBuilder<HousingDbContext>().UseNpgsql(connection);
            if (interceptor is not null) builder.AddInterceptors(interceptor);
            return new HousingDbContext(builder.Options);
        }
        public EmailCodeVerifyRequest Request(string code) => new(_id, "student@example.edu", code);
        public EmailLoginService Service(HousingDbContext db) => new(db, new TestLoginCodeEmailSender(),
            new LoginCodeProtector(Options.Create(_options)),
            new JwtTokenService(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["JWT:SigningKey"] = "relational-test-only-signing-key-32-characters", ["JWT:Issuer"] = "test", ["JWT:Audience"] = "test" }).Build()),
            new AuditService(db), TimeProvider.System, Options.Create(_options), NullLogger<EmailLoginService>.Instance);
        public static async Task<Fixture> CreateAsync()
        {
            var builder = new Npgsql.NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("FINDMYRA_TEST_POSTGRES"));
            if (builder.Host is not ("localhost" or "127.0.0.1" or "::1")) throw new InvalidOperationException("Local PostgreSQL only.");
            builder.Database = $"findmyra_otp_test_{Guid.NewGuid():N}";
            var fixture = new Fixture(builder.ConnectionString);
            try
            {
                await using var db = fixture.Context();
                await db.Database.MigrateAsync();
                var user = new User { Id = Guid.NewGuid(), UniversityUserId = "otp-test", Email = "student@example.edu", NormalizedEmail = "student@example.edu", DisplayName = "Test", Role = UserRole.Student, IsActive = true };
                db.UsersSet.Add(user);
                db.EmailLoginChallengesSet.Add(new EmailLoginChallenge { Id = fixture._id, UserId = user.Id, NormalizedEmail = user.NormalizedEmail, Purpose = EmailAuthPurpose.Login, RequestIpHash = "test", CodeHash = new LoginCodeProtector(Options.Create(fixture._options)).HashCode(fixture._id, user.NormalizedEmail, "123456"), CreatedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10) });
                await db.SaveChangesAsync();
                return fixture;
            }
            catch { await fixture.DisposeAsync(); throw; }
        }
        public async ValueTask DisposeAsync()
        {
            await using var db = Context();
            await db.Database.EnsureDeletedAsync();
        }
    }
}
