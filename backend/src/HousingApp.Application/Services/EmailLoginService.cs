using System.Globalization;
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

        if (!IsAllowedNormalizedSchoolEmail(normalizedEmail))
        {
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
            return new EmailCodeRequestResponse(
                cooldownApplies ? latestChallenge!.Id : responseId,
                AcceptedMessage,
                cooldownApplies ? latestChallenge!.ExpiresAt : expiresAt);
        }

        var user = await _dbContext.Users.FirstOrDefaultAsync(
            item => item.IsActive && item.NormalizedEmail == normalizedEmail,
            cancellationToken);
        var challenge = new EmailLoginChallenge
        {
            Id = responseId,
            UserId = user?.Id,
            NormalizedEmail = normalizedEmail,
            RequestIpHash = ipHash,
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

            return new EmailCodeRequestResponse(
                concurrentlyIssued.Id,
                AcceptedMessage,
                concurrentlyIssued.ExpiresAt);
        }

        var queued = false;
        try
        {
            queued = _emailQueue.TryEnqueue(new LoginCodeEmailMessage(
                challenge.Id,
                user?.Email,
                code,
                expiresAt));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Login-code email queue failed for challenge {ChallengeId}.", challenge.Id);
        }

        if (!queued)
        {
            challenge.ConsumedAt = now;
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogError("Login-code email was not queued for challenge {ChallengeId}.", challenge.Id);
            await _auditService.LogAsync(
                user?.Id,
                "auth.email_code_delivery",
                "EmailLoginChallenge",
                challenge.Id.ToString(),
                AuditResult.Failure,
                cancellationToken: cancellationToken);
            return new EmailCodeRequestResponse(responseId, AcceptedMessage, expiresAt);
        }

        await _auditService.LogAsync(
            user?.Id,
            "auth.email_code_requested",
            "EmailLoginChallenge",
            challenge.Id.ToString(),
            AuditResult.Success,
            new { EligibleAccount = user is not null },
            cancellationToken);

        return new EmailCodeRequestResponse(responseId, AcceptedMessage, expiresAt);
    }

    public async Task<TokenResponse?> VerifyAsync(
        EmailCodeVerifyRequest request,
        CancellationToken cancellationToken = default)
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
            challenge.NormalizedEmail != normalizedEmail ||
            challenge.User is null ||
            !challenge.User.IsActive)
        {
            await AuditVerificationFailureAsync(challenge?.UserId, request.ChallengeId, cancellationToken);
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

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return null;
            }
            await AuditVerificationFailureAsync(challenge.UserId, challenge.Id, cancellationToken);
            return null;
        }

        challenge.ConsumedAt = now;
        TokenResponse tokens;
        try
        {
            tokens = await IssueTokensAsync(challenge.User, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        await _auditService.LogAsync(
            challenge.UserId,
            "auth.email_code_verified",
            "User",
            challenge.UserId?.ToString(),
            AuditResult.Success,
            cancellationToken: cancellationToken);
        return tokens;
    }

    private async Task<TokenResponse> IssueTokensAsync(User user, CancellationToken cancellationToken)
    {
        var (accessToken, expiresAt) = _tokenService.CreateAccessToken(user);
        var refreshToken = _tokenService.GenerateRefreshToken();
        _dbContext.AddRefreshToken(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = _tokenService.HashToken(refreshToken),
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
