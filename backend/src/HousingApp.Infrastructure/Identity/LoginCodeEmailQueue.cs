using System.Threading.Channels;
using HousingApp.Application.Common.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HousingApp.Infrastructure.Identity;

public sealed class LoginCodeEmailQueue : ILoginCodeEmailQueue
{
    private readonly Channel<LoginCodeEmailMessage> _channel = Channel.CreateBounded<LoginCodeEmailMessage>(
        new BoundedChannelOptions(1_000)
        {
            FullMode = BoundedChannelFullMode.DropWrite,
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
            if (message.Recipient is null)
            {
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
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Login-code email delivery failed for challenge {ChallengeId}.",
                    message.ChallengeId);
            }
        }
    }
}
