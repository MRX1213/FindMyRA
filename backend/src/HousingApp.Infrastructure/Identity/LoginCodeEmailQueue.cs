using System.Threading.Channels;
using System.Net.Mail;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HousingApp.Infrastructure.Identity;

public sealed class LoginCodeEmailQueue : ILoginCodeEmailQueue
{
    private readonly Channel<LoginCodeEmailMessage> _channel = Channel.CreateBounded<LoginCodeEmailMessage>(
        new BoundedChannelOptions(1_000)
        {
            // TryWrite stays nonblocking and returns false when full; DropWrite reports
            // success even when discarding the new code.
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });

    public bool TryEnqueue(LoginCodeEmailMessage message) => _channel.Writer.TryWrite(message);

    internal IAsyncEnumerable<LoginCodeEmailMessage> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}

public sealed class LoginCodeEmailWorker : BackgroundService
{
    private readonly LoginCodeEmailQueue _queue;
    private readonly ILoginCodeEmailSender _sender;
    private readonly ILogger<LoginCodeEmailWorker> _logger;

    public LoginCodeEmailWorker(
        LoginCodeEmailQueue queue,
        ILoginCodeEmailSender sender,
        ILogger<LoginCodeEmailWorker> logger)
    {
        _queue = queue;
        _sender = sender;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _queue.ReadAllAsync(stoppingToken))
        {
            EmailDeliveryDiagnostics.Write(_logger, "EmailCodeWorkerProcessing", message.ChallengeId, message.RequestTraceId, message.Purpose.ToString());
            if (message.Recipient is null)
            {
                EmailDeliveryDiagnostics.Write(_logger, "EmailCodeWorkerSuppressed", message.ChallengeId, message.RequestTraceId, reason: "inactive");
                continue;
            }

            try
            {
                await _sender.SendAsync(
                    message.Recipient,
                    message.Code,
                    message.CodeLifetimeMinutes,
                    message.Purpose,
                    stoppingToken);
                // The SMTP adapter returns only after SendMailAsync completes. This is
                // provider acceptance, not proof of inbox delivery or a Sent Items copy.
                EmailDeliveryDiagnostics.Write(_logger, "EmailCodeSmtpAccepted", message.ChallengeId, message.RequestTraceId, message.Purpose.ToString());
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                EmailDeliveryDiagnostics.Write(_logger, "EmailCodeSmtpFailed", message.ChallengeId, message.RequestTraceId,
                    message.Purpose.ToString(), exceptionType: exception.GetType().Name,
                    smtpStatus: exception is SmtpException smtp ? (int)smtp.StatusCode : null, level: LogLevel.Error);
            }
        }
    }
}
