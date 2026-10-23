using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.Services;
using HousingApp.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace HousingApp.Infrastructure.Identity;

public sealed class LoginCodeProtector : ILoginCodeProtector
{
    private readonly byte[] _key;

    public LoginCodeProtector(IOptions<EmailLoginOptions> options)
    {
        var key = options.Value.CodeHashKey;
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
        {
            throw new InvalidOperationException("EmailLogin:CodeHashKey must be at least 32 characters.");
        }

        _key = Encoding.UTF8.GetBytes(key);
    }

    public string GenerateCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    public string HashCode(Guid challengeId, string normalizedEmail, string code) =>
        HashIdentifier($"code:{challengeId:N}:{normalizedEmail}:{code}");

    public string HashIdentifier(string value)
    {
        using var hmac = new HMACSHA256(_key);
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(value)));
    }
}

public sealed class SmtpLoginCodeEmailSender : ILoginCodeEmailSender
{
    private readonly IConfiguration _configuration;

    public SmtpLoginCodeEmailSender(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task SendAsync(
        string email,
        string code,
        int codeLifetimeMinutes,
        EmailAuthPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        var host = _configuration["Email:Smtp:Host"];
        var senderAddress = _configuration["Email:FromAddress"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(senderAddress))
        {
            throw new InvalidOperationException("SMTP host and Email:FromAddress are required for email-code login.");
        }

        var (subject, body) = LoginCodeEmailCopy.For(purpose, code, codeLifetimeMinutes);
        using var message = new MailMessage
        {
            From = new MailAddress(senderAddress, _configuration["Email:FromName"] ?? "FindMyRA"),
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };
        message.To.Add(new MailAddress(email));

        using var client = new SmtpClient(host, _configuration.GetValue("Email:Smtp:Port", 587))
        {
            EnableSsl = _configuration.GetValue("Email:Smtp:UseTls", true)
        };
        var username = _configuration["Email:Smtp:Username"];
        if (!string.IsNullOrWhiteSpace(username))
        {
            client.Credentials = new NetworkCredential(username, _configuration["Email:Smtp:Password"]);
        }

        await client.SendMailAsync(message, cancellationToken);
    }
}
