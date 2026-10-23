using HousingApp.Domain.Enums;

namespace HousingApp.Application.Services;

public static class LoginCodeEmailCopy
{
    public static (string Subject, string Body) For(
        EmailAuthPurpose purpose,
        string code,
        int codeLifetimeMinutes)
    {
        var expiry = $"This code expires in {FormatLifetime(codeLifetimeMinutes)}.";
        return purpose switch
        {
            EmailAuthPurpose.Registration => (
                "Your FindMyRA registration code",
                $"Your FindMyRA registration code is {code}. Enter it to create your student account. {expiry} If you did not request this, you can ignore this email."),
            _ => (
                "Your FindMyRA sign-in code",
                $"Your FindMyRA sign-in code is {code}. {expiry} If you did not request this code, you can ignore this email.")
        };
    }

    internal static string FormatLifetime(int codeLifetimeMinutes)
    {
        if (codeLifetimeMinutes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(codeLifetimeMinutes), "Code lifetime must be positive.");
        }

        if (codeLifetimeMinutes % 60 == 0)
        {
            var hours = codeLifetimeMinutes / 60;
            return hours == 1 ? "1 hour" : $"{hours} hours";
        }

        return codeLifetimeMinutes == 1 ? "1 minute" : $"{codeLifetimeMinutes} minutes";
    }
}
