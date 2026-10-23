using Microsoft.Extensions.Logging;

namespace HousingApp.Application.Services;

/// <summary>Only opaque correlation IDs and controlled diagnostic values belong here.</summary>
public static class EmailDeliveryDiagnostics
{
    public static void Write(ILogger logger, string eventName, Guid? challengeId, string requestTraceId,
        string? purpose = null, string? reason = null, string? exceptionType = null, int? smtpStatus = null,
        LogLevel level = LogLevel.Information) =>
        logger.Log(level, new EventId(4100, eventName),
            "{DiagnosticEvent} ChallengeId={ChallengeId} RequestTraceId={RequestTraceId} Purpose={Purpose} Reason={Reason} ExceptionType={ExceptionType} SmtpStatus={SmtpStatus}",
            eventName, challengeId, requestTraceId, purpose, reason, exceptionType, smtpStatus);
}
