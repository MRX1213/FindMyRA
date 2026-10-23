using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Mail;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.Services;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HousingApp.Tests.Services;

public class EmailDeliveryDiagnosticsTests
{
    [Fact]
    public async Task Full_queue_rejects_new_message_without_blocking_or_dropping_accepted_messages()
    {
        var queue = new LoginCodeEmailQueue();
        var accepted = Enumerable.Range(0, 1_000).Select(_ => Message()).ToArray();
        foreach (var message in accepted) Assert.True(queue.TryEnqueue(message));
        Assert.False(queue.TryEnqueue(Message()));
        var logger = new CaptureLogger<LoginCodeEmailWorker>();
        using var worker = new LoginCodeEmailWorker(queue, new Sender(), logger);
        await worker.StartAsync(default);
        try
        {
            var deadline = Task.Delay(TimeSpan.FromSeconds(5));
            while (logger.Entries.Count(e => e.Event.Name == "EmailCodeSmtpAccepted") < accepted.Length && !deadline.IsCompleted) await Task.Delay(10);
            var processed = logger.Entries.Where(e => e.Event.Name == "EmailCodeSmtpAccepted").Select(e => (Guid)e.Fields["ChallengeId"]!).Order().ToArray();
            Assert.Equal(accepted.Select(m => m.ChallengeId).Order().ToArray(), processed);
        }
        finally { await worker.StopAsync(default); }
    }

    [Theory]
    [InlineData(false, EmailAuthPurpose.Registration)]
    [InlineData(true, EmailAuthPurpose.Login)]
    public async Task Eligible_request_logs_classification_and_queue_acceptance_without_private_data(bool known, EmailAuthPurpose purpose)
    {
        using var db = Database();
        if (known) { db.UsersSet.Add(User(true)); await db.SaveChangesAsync(); }
        var logger = new CaptureLogger<EmailLoginService>();
        var queue = new TestQueue();
        using var activity = new Activity("test").Start();
        var result = await Service(db, queue, logger).RequestAsync("private@example.edu", "192.0.2.123");
        var entry = Assert.Single(logger.Entries, e => e.Event.Name == "EmailCodeQueueAccepted");
        Assert.Equal(result.ChallengeId, entry.Fields["ChallengeId"]);
        Assert.Equal(purpose.ToString(), entry.Fields["Purpose"]);
        Assert.Equal(activity.TraceId.ToString(), entry.Fields["RequestTraceId"]);
        Assert.Single(queue.Messages);
        AssertPrivate(logger.Entries);
    }

    [Theory]
    [InlineData("domain", "EmailCodeEligibilitySuppressed")]
    [InlineData("inactive", "EmailCodeEligibilitySuppressed")]
    [InlineData("cooldown", "EmailCodeCooldownSuppressed")]
    [InlineData("email", "EmailCodeEmailQuotaSuppressed")]
    [InlineData("ip", "EmailCodeIpQuotaSuppressed")]
    [InlineData("queue-full", "EmailCodeQueueRejected")]
    [InlineData("queue-throws", "EmailCodeQueueRejected")]
    public async Task Suppression_and_queue_failure_have_private_safe_diagnostics(string scenario, string expected)
    {
        using var db = Database();
        var options = new EmailLoginOptions { AllowedDomains = scenario == "domain" ? ["other.edu"] : ["example.edu"] };
        if (scenario == "inactive") { db.UsersSet.Add(User(false)); await db.SaveChangesAsync(); }
        if (scenario == "email") options.MaxRequestsPerEmailPerHour = 0;
        if (scenario == "ip") options.MaxRequestsPerIpPerHour = 0;
        var logger = new CaptureLogger<EmailLoginService>();
        var queue = new TestQueue { Reject = scenario == "queue-full", Throw = scenario == "queue-throws" };
        var service = Service(db, queue, logger, options);
        var first = await service.RequestAsync("private@example.edu", "192.0.2.123");
        if (scenario == "cooldown")
        {
            var second = await service.RequestAsync("private@example.edu", "192.0.2.123");
            Assert.Equal(first.ChallengeId, second.ChallengeId);
        }
        var entry = Assert.Single(logger.Entries, e => e.Event.Name == expected);
        Assert.NotNull(entry.Fields["ChallengeId"]);
        if (scenario == "domain" || scenario == "inactive") Assert.Equal(scenario, entry.Fields["Reason"]);
        if (scenario.StartsWith("queue-")) Assert.NotNull((await db.EmailLoginChallengesSet.SingleAsync()).ConsumedAt);
        if (scenario == "inactive") Assert.Null(Assert.Single(queue.Messages).Recipient);
        if (scenario == "domain") Assert.Empty(queue.Messages);
        AssertPrivate(logger.Entries);
    }

    [Fact]
    public async Task Concurrent_challenge_reuse_is_logged_without_queueing_again()
    {
        using var db = new RacingDb(new DbContextOptionsBuilder<HousingDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var prior = new EmailLoginChallenge { Id = Guid.NewGuid(), NormalizedEmail = "private@example.edu", RequestIpHash = "IP_HASH", CodeHash = "HASH", CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-2), ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(8) };
        db.EmailLoginChallengesSet.Add(prior);
        await db.SaveChangesAsync();
        db.FailNextSave = true;
        var logger = new CaptureLogger<EmailLoginService>();
        var queue = new TestQueue();
        var response = await Service(db, queue, logger).RequestAsync("private@example.edu", "192.0.2.123");
        Assert.Equal(prior.Id, response.ChallengeId);
        var entry = Assert.Single(logger.Entries, e => e.Event.Name == "EmailCodeConcurrentChallengeReused");
        Assert.Equal(prior.Id, entry.Fields["ChallengeId"]);
        Assert.Empty(queue.Messages);
        AssertPrivate(logger.Entries);
    }

    private sealed class RacingDb(DbContextOptions<HousingDbContext> options) : HousingDbContext(options)
    {
        public bool FailNextSave { get; set; }
        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (FailNextSave) { FailNextSave = false; throw new DbUpdateException("private@example.edu private body"); }
            return base.SaveChangesAsync(cancellationToken);
        }
    }

    [Theory]
    [InlineData("success", "EmailCodeSmtpAccepted")]
    [InlineData("failure", "EmailCodeSmtpFailed")]
    [InlineData("inactive", "EmailCodeWorkerSuppressed")]
    public async Task Worker_logs_processing_and_smtp_outcome_without_private_data(string scenario, string expected)
    {
        var queue = new LoginCodeEmailQueue();
        var logger = new CaptureLogger<LoginCodeEmailWorker>();
        var sender = new Sender { Fail = scenario == "failure" };
        using var worker = new LoginCodeEmailWorker(queue, sender, logger);
        var message = Message() with { Recipient = scenario == "inactive" ? null : "private@example.edu", RequestTraceId = "test-trace" };
        Assert.True(queue.TryEnqueue(message));
        await worker.StartAsync(default);
        try
        {
            var deadline = Task.Delay(TimeSpan.FromSeconds(5));
            while (!logger.Entries.Any(e => e.Event.Name == expected) && !deadline.IsCompleted) await Task.Delay(10);
            var entry = Assert.Single(logger.Entries, e => e.Event.Name == expected);
            Assert.Equal(message.ChallengeId, entry.Fields["ChallengeId"]);
            Assert.Equal("test-trace", entry.Fields["RequestTraceId"]);
            Assert.Single(logger.Entries, e => e.Event.Name == "EmailCodeWorkerProcessing");
            if (scenario == "failure") Assert.Equal(550, entry.Fields["SmtpStatus"]);
            Assert.Equal(scenario == "inactive" ? 0 : 1, sender.Calls);
            AssertPrivate(logger.Entries);
        }
        finally { await worker.StopAsync(default); }
    }

    private sealed class Sender : ILoginCodeEmailSender
    {
        public bool Fail { get; init; }
        public int Calls { get; private set; }
        public Task SendAsync(string email, string code, int codeLifetimeMinutes, EmailAuthPurpose purpose, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Fail) throw new SmtpFailedRecipientException(SmtpStatusCode.MailboxUnavailable, email, "private body sensitive-password 938271");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Controller_domain_rejection_logs_without_changing_public_error()
    {
        using var db = Database();
        var logger = new CaptureLogger<HousingApp.Api.Controllers.AuthController>();
        var service = Service(db, new TestQueue(), new CaptureLogger<EmailLoginService>(), new EmailLoginOptions { AllowedDomains = ["other.edu"] });
        var controller = new HousingApp.Api.Controllers.AuthController(null!, db, null!, new Audit(), service, logger)
        { ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() } };
        var response = await controller.RequestEmailCode(new HousingApp.Application.DTOs.Auth.EmailCodeRequest("private@example.edu"), default);
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(response.Result);
        Assert.Single(logger.Entries, e => e.Event.Name == "EmailCodeEligibilitySuppressed");
        AssertPrivate(logger.Entries);
    }

    private static HousingDbContext Database() => new(new DbContextOptionsBuilder<HousingDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static User User(bool active) => new() { Id = Guid.NewGuid(), Email = "private@example.edu", NormalizedEmail = "private@example.edu", UniversityUserId = "synthetic", DisplayName = "Private Name", IsActive = active };
    private static EmailLoginService Service(HousingDbContext db, TestQueue queue, CaptureLogger<EmailLoginService> logger, EmailLoginOptions? options = null) => new(
        db, queue, new Protector(), null!, new Audit(), TimeProvider.System,
        Options.Create(options ?? new EmailLoginOptions { AllowedDomains = ["example.edu"] }), logger);
    private static void AssertPrivate(IEnumerable<LogEntry> entries)
    {
        foreach (var entry in entries)
        {
            Assert.Null(entry.Exception);
            var text = entry.Text + string.Join(" ", entry.Fields.Select(f => f.Key + "=" + f.Value));
            foreach (var secret in new[] { "private@example.edu", "Private Name", "938271", "192.0.2.123", "sensitive-password", "private body" })
                Assert.DoesNotContain(secret, text);
        }
    }
    private sealed class TestQueue : ILoginCodeEmailQueue
    {
        public List<LoginCodeEmailMessage> Messages { get; } = [];
        public bool Reject { get; init; }
        public bool Throw { get; init; }
        public bool TryEnqueue(LoginCodeEmailMessage message)
        {
            if (Throw) throw new InvalidOperationException("private@example.edu 938271 sensitive-password private body");
            if (Reject) return false;
            Messages.Add(message); return true;
        }
    }
    private sealed class Protector : ILoginCodeProtector
    {
        public string GenerateCode() => "938271";
        public string HashCode(Guid id, string email, string code) => "HASH";
        public string HashIdentifier(string value) => "IP_HASH";
    }
    private sealed class Audit : IAuditService
    {
        public Task LogAsync(Guid? actorUserId, string action, string resourceType, string? resourceId, AuditResult result, object? metadata = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
    private sealed record LogEntry(EventId Event, Dictionary<string, object?> Fields, string Text, Exception? Exception);
    private sealed class CaptureLogger<T> : ILogger<T>
    {
        public ConcurrentQueue<LogEntry> Entries { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Enqueue(new(eventId, ((IEnumerable<KeyValuePair<string, object?>>)state!).ToDictionary(p => p.Key, p => p.Value), formatter(state, exception), exception));
    }

    private static LoginCodeEmailMessage Message() => new(Guid.NewGuid(), "private@example.edu", "938271", 10, EmailAuthPurpose.Registration);
}
