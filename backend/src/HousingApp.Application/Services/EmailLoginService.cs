using System.Globalization;
using System.Diagnostics;
using System.Security.Cryptography;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Auth;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace HousingApp.Application.Services;

public sealed class EmailLoginOptions
{
    public const string SectionName = "EmailLogin";
    public string[] AllowedDomains { get; set; } = [];
    public string CodeHashKey { get; set; } = string.Empty;
    public int CodeLifetimeMinutes { get; set; } = 10;
    public int ResendCooldownSeconds { get; set; } = 60;
    public int MaxRequestsPerEmailPerHour { get; set; } = 5;
    public int MaxRequestsPerIpPerHour { get; set; } = 20;
    public int MaxVerificationAttempts { get; set; } = 5;
}

public sealed class EmailLoginService
{
    private const string AcceptedMessage = "If the address is eligible, a sign-in code will arrive shortly.";
    private readonly IApplicationDbContext _dbContext;
    private readonly ILoginCodeEmailQueue _emailQueue;
    private readonly ILoginCodeProtector _protector;
    private readonly ITokenService _tokenService;
    private readonly IAuditService _auditService;
    private readonly TimeProvider _timeProvider;
    private readonly EmailLoginOptions _options;
    private readonly ILogger<EmailLoginService> _logger;

    public EmailLoginService(
        IApplicationDbContext dbContext,
        ILoginCodeEmailQueue emailQueue,
        ILoginCodeProtector protector,
        ITokenService tokenService,
        IAuditService auditService,
        TimeProvider timeProvider,
        IOptions<EmailLoginOptions> options,
        ILogger<EmailLoginService> logger)
    {
        _dbContext = dbContext;
        _emailQueue = emailQueue;
        _protector = protector;
        _tokenService = tokenService;
        _auditService = auditService;
        _timeProvider = timeProvider;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<EmailCodeRequestResponse> RequestAsync(
        string email,
        string requestIp,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        var now = _timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(_options.CodeLifetimeMinutes);
        var responseId = Guid.NewGuid();
        var requestTraceId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");

        if (!await IsEligibleForEmailLoginAsync(normalizedEmail, cancellationToken))
        {
            EmailDeliveryDiagnostics.Write(_logger, "EmailCodeEligibilitySuppressed", responseId, requestTraceId, reason: "domain");
            return new EmailCodeRequestResponse(responseId, AcceptedMessage, expiresAt);
        }

        var ipHash = _protector.HashIdentifier(requestIp);
        var hourAgo = now.AddHours(-1);
        var tooManyForEmail = await _dbContext.EmailLoginChallenges.CountAsync(
            item => item.NormalizedEmail == normalizedEmail && item.CreatedAt >= hourAgo,
            cancellationToken) >= _options.MaxRequestsPerEmailPerHour;
        var tooManyForIp = await _dbContext.EmailLoginChallenges.CountAsync(
            item => item.RequestIpHash == ipHash && item.CreatedAt >= hourAgo,
            cancellationToken) >= _options.MaxRequestsPerIpPerHour;
        var latestChallenge = await _dbContext.EmailLoginChallenges
            .Where(item => item.NormalizedEmail == normalizedEmail)
            .OrderByDescending(item => item.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        var cooldownApplies = latestChallenge is not null &&
                              latestChallenge.CreatedAt > now.AddSeconds(-_options.ResendCooldownSeconds);

        if (tooManyForEmail || tooManyForIp || cooldownApplies)
        {
            var suppressedId = cooldownApplies ? latestChallenge!.Id : responseId;
            if (tooManyForEmail) EmailDeliveryDiagnostics.Write(_logger, "EmailCodeEmailQuotaSuppressed", suppressedId, requestTraceId);
            if (tooManyForIp) EmailDeliveryDiagnostics.Write(_logger, "EmailCodeIpQuotaSuppressed", suppressedId, requestTraceId);
            if (cooldownApplies) EmailDeliveryDiagnostics.Write(_logger, "EmailCodeCooldownSuppressed", suppressedId, requestTraceId);
            return new EmailCodeRequestResponse(
                cooldownApplies ? latestChallenge!.Id : responseId,
                AcceptedMessage,
                cooldownApplies ? latestChallenge!.ExpiresAt : expiresAt);
        }

        var existingUser = await _dbContext.Users.FirstOrDefaultAsync(
            item => item.NormalizedEmail == normalizedEmail,
            cancellationToken);
        var activeUser = existingUser is { IsActive: true } ? existingUser : null;
        var isInactiveAccount = existingUser is { IsActive: false };
        // Classify before queueing: existing account => Login; unknown allowed-domain => Registration.
        // Inactive accounts stay inactive: accept generically but do not deliver a usable code.
        var purpose = existingUser is not null
            ? EmailAuthPurpose.Login
            : EmailAuthPurpose.Registration;
        var shouldDeliverCode = !isInactiveAccount;
        if (isInactiveAccount)
            EmailDeliveryDiagnostics.Write(_logger, "EmailCodeEligibilitySuppressed", responseId, requestTraceId, reason: "inactive");
        var challenge = new EmailLoginChallenge
        {
            Id = responseId,
            UserId = activeUser?.Id,
            NormalizedEmail = normalizedEmail,
            RequestIpHash = ipHash,
            Purpose = purpose,
            CreatedAt = now,
            ExpiresAt = expiresAt
        };
        var code = _protector.GenerateCode();
        challenge.CodeHash = _protector.HashCode(challenge.Id, normalizedEmail, code);

        var priorChallenges = await _dbContext.EmailLoginChallenges
            .Where(item => item.NormalizedEmail == normalizedEmail && item.ConsumedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var prior in priorChallenges)
        {
            prior.ConsumedAt = now;
        }

        _dbContext.AddEmailLoginChallenge(challenge);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            _dbContext.ClearTrackedChanges();
            var concurrentlyIssued = await _dbContext.EmailLoginChallenges
                .Where(item => item.NormalizedEmail == normalizedEmail && item.ConsumedAt == null)
                .OrderByDescending(item => item.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (concurrentlyIssued is null)
            {
                throw;
            }

            EmailDeliveryDiagnostics.Write(_logger, "EmailCodeConcurrentChallengeReused", concurrentlyIssued.Id, requestTraceId);
            return new EmailCodeRequestResponse(
                concurrentlyIssued.Id,
                AcceptedMessage,
                concurrentlyIssued.ExpiresAt);
        }

        var recipient = shouldDeliverCode
            ? activeUser?.Email ?? normalizedEmail
            : null;
        var queued = false;
        string? queueExceptionType = null;
        try
        {
            queued = _emailQueue.TryEnqueue(new LoginCodeEmailMessage(
                challenge.Id,
                recipient,
                code,
                _options.CodeLifetimeMinutes,
                purpose,
                requestTraceId));
        }
        catch (Exception exception)
        {
            queueExceptionType = exception.GetType().Name;
        }

        if (!queued)
        {
            challenge.ConsumedAt = now;
            await _dbContext.SaveChangesAsync(cancellationToken);
            EmailDeliveryDiagnostics.Write(_logger, "EmailCodeQueueRejected", challenge.Id, requestTraceId, purpose.ToString(),
                reason: queueExceptionType is null ? "full" : "exception", exceptionType: queueExceptionType, level: LogLevel.Error);
            await _auditService.LogAsync(
                activeUser?.Id,
                "auth.email_code_delivery",
                "EmailLoginChallenge",
                challenge.Id.ToString(),
                AuditResult.Failure,
                cancellationToken: cancellationToken);
            return new EmailCodeRequestResponse(responseId, AcceptedMessage, expiresAt);
        }

        EmailDeliveryDiagnostics.Write(_logger, "EmailCodeQueueAccepted", challenge.Id, requestTraceId, purpose.ToString());
        await _auditService.LogAsync(
            activeUser?.Id,
            "auth.email_code_requested",
            "EmailLoginChallenge",
            challenge.Id.ToString(),
            AuditResult.Success,
            new
            {
                EligibleAccount = activeUser is not null,
                SelfRegistrationCandidate = activeUser is null && shouldDeliverCode
            },
            cancellationToken);

        return new EmailCodeRequestResponse(responseId, AcceptedMessage, expiresAt);
    }

    public async Task<TokenResponse?> VerifyAsync(
        EmailCodeVerifyRequest request,
        CancellationToken cancellationToken = default)
    {
        // A rejected concurrent guess must still consume an attempt. Reload after a
        // lost optimistic update; never overwrite a newer counter or consumption.
        // Each conflict advances the persisted counter (or consumes the challenge),
        // so the configured attempt budget also bounds the retries.
        for (var retry = 0; retry < _options.MaxVerificationAttempts; retry++)
        {
            try
            {
                return await VerifyOnceAsync(request, cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                _dbContext.ClearTrackedChanges();
            }
        }
        return null;
    }

    private async Task<TokenResponse?> VerifyOnceAsync(
        EmailCodeVerifyRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        var now = _timeProvider.GetUtcNow();
        var challenge = await _dbContext.EmailLoginChallenges
            .Include(item => item.User)
            .FirstOrDefaultAsync(item => item.Id == request.ChallengeId, cancellationToken);

        if (challenge is null ||
            challenge.ConsumedAt is not null ||
            challenge.ExpiresAt <= now ||
            challenge.FailedAttempts >= _options.MaxVerificationAttempts ||
            challenge.NormalizedEmail != normalizedEmail)
        {
            await AuditVerificationFailureAsync(challenge?.UserId, request.ChallengeId, cancellationToken);
            return null;
        }

        if (challenge.User is { IsActive: false })
        {
            await AuditVerificationFailureAsync(challenge.UserId, request.ChallengeId, cancellationToken);
            return null;
        }

        var suppliedHash = _protector.HashCode(challenge.Id, normalizedEmail, request.Code.Trim());
        if (!FixedTimeEquals(challenge.CodeHash, suppliedHash))
        {
            challenge.FailedAttempts++;
            if (challenge.FailedAttempts >= _options.MaxVerificationAttempts)
            {
                challenge.ConsumedAt = now;
            }

            // Let the caller retry a conflicting failed-attempt update against fresh state.
            await _dbContext.SaveChangesAsync(cancellationToken);
            await AuditVerificationFailureAsync(challenge.UserId, challenge.Id, cancellationToken);
            return null;
        }

        // Consume the challenge before account creation / token issuance so concurrent
        // verification attempts cannot both succeed or create duplicate students.
        challenge.ConsumedAt = now;
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        User user;
        try
        {
            user = await ResolveOrCreateStudentAsync(challenge, normalizedEmail, now, cancellationToken);
        }
        catch (DbUpdateException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            await AuditVerificationFailureAsync(challenge.UserId, challenge.Id, cancellationToken);
            return null;
        }

        if (!user.IsActive)
        {
            await AuditVerificationFailureAsync(user.Id, challenge.Id, cancellationToken);
            return null;
        }

        challenge.UserId = user.Id;
        TokenResponse tokens;
        try
        {
            tokens = await IssueTokensAsync(user, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        await _auditService.LogAsync(
            user.Id,
            "auth.email_code_verified",
            "User",
            user.Id.ToString(),
            AuditResult.Success,
            cancellationToken: cancellationToken);
        return tokens;
    }

    private async Task<User> ResolveOrCreateStudentAsync(
        EmailLoginChallenge challenge,
        string normalizedEmail,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Re-check live account state at verification time to handle races after request.
        var existing = await _dbContext.Users.FirstOrDefaultAsync(
            item => item.NormalizedEmail == normalizedEmail,
            cancellationToken);

        if (existing is not null)
        {
            // Never overwrite role, profile, or assignments for an existing identity.
            return existing;
        }

        if (challenge.Purpose != EmailAuthPurpose.Registration)
        {
            throw new InvalidOperationException("Login challenge has no matching active account.");
        }

        var student = new User
        {
            Id = Guid.NewGuid(),
            UniversityUserId = $"pending:{normalizedEmail}",
            Email = normalizedEmail,
            NormalizedEmail = normalizedEmail,
            DisplayName = DerivePendingDisplayName(normalizedEmail),
            Role = UserRole.Student,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        _dbContext.AddUser(student);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return student;
        }
        catch (DbUpdateException)
        {
            _dbContext.ClearTrackedChanges();
            var raced = await _dbContext.Users.FirstOrDefaultAsync(
                item => item.NormalizedEmail == normalizedEmail,
                cancellationToken);
            if (raced is null)
            {
                throw;
            }

            return raced;
        }
    }

    private static string DerivePendingDisplayName(string normalizedEmail)
    {
        var separator = normalizedEmail.IndexOf('@');
        var local = separator > 0 ? normalizedEmail[..separator] : normalizedEmail;
        return string.IsNullOrWhiteSpace(local) ? "Student" : local;
    }

    private async Task<TokenResponse> IssueTokensAsync(User user, CancellationToken cancellationToken)
    {
        var sessionId = Guid.NewGuid();
        var (accessToken, expiresAt) = _tokenService.CreateAccessToken(user, sessionId, emailVerified: true);
        var refreshToken = _tokenService.GenerateRefreshToken();
        _dbContext.AddRefreshToken(new RefreshToken
        {
            Id = sessionId,
            UserId = user.Id,
            // Persist authentication provenance so dev refresh sessions cannot become owner sessions.
            TokenHash = "otp:" + _tokenService.HashToken(refreshToken),
            ExpiresAt = _timeProvider.GetUtcNow().AddDays(7),
            CreatedAt = _timeProvider.GetUtcNow()
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
        return new TokenResponse(accessToken, refreshToken, expiresAt, user.Id, user.Role.ToString(), user.DisplayName);
    }

    private Task AuditVerificationFailureAsync(Guid? userId, Guid challengeId, CancellationToken cancellationToken) =>
        _auditService.LogAsync(
            userId,
            "auth.email_code_verified",
            "EmailLoginChallenge",
            challengeId.ToString(),
            AuditResult.Failure,
            cancellationToken: cancellationToken);

    public bool IsAllowedSchoolEmail(string email) => IsAllowedNormalizedSchoolEmail(NormalizeEmail(email));

    /// <summary>
    /// School-domain allowlist, plus exact normalized email of the active singleton owner
    /// (personal Gmail exception). Never opens all of gmail.com for self-registration.
    /// </summary>
    public async Task<bool> IsEligibleForEmailLoginAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeEmail(email);
        if (IsAllowedNormalizedSchoolEmail(normalized))
        {
            return true;
        }

        return await _dbContext.Users.AsNoTracking().AnyAsync(
            user => user.IsOwner && user.IsActive && user.NormalizedEmail == normalized,
            cancellationToken);
    }

    private bool IsAllowedNormalizedSchoolEmail(string normalizedEmail)
    {
        var separator = normalizedEmail.LastIndexOf('@');
        if (separator <= 0 || separator == normalizedEmail.Length - 1)
        {
            return false;
        }

        var domain = normalizedEmail[(separator + 1)..];
        return _options.AllowedDomains.Any(allowed =>
            domain.Equals(allowed.Trim().TrimStart('@'), StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLower(CultureInfo.InvariantCulture);

    private static bool FixedTimeEquals(string expectedHex, string actualHex)
    {
        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(expectedHex),
                Convert.FromHexString(actualHex));
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
