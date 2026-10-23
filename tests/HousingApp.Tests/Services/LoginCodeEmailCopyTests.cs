using HousingApp.Application.Services;
using HousingApp.Domain.Enums;

namespace HousingApp.Tests.Services;

public class LoginCodeEmailCopyTests
{
    [Fact]
    public void Login_purpose_uses_sign_in_wording_with_relative_expiry()
    {
        var (subject, body) = LoginCodeEmailCopy.For(EmailAuthPurpose.Login, "123456", codeLifetimeMinutes: 10);

        Assert.Equal("Your FindMyRA sign-in code", subject);
        Assert.Contains("sign-in code is 123456", body);
        Assert.Contains("This code expires in 10 minutes.", body);
        Assert.DoesNotContain("registration", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires at", body, StringComparison.OrdinalIgnoreCase);
        AssertNoRawTimestamp(body);
    }

    [Fact]
    public void Registration_purpose_uses_registration_wording_with_relative_expiry()
    {
        var (subject, body) = LoginCodeEmailCopy.For(EmailAuthPurpose.Registration, "654321", codeLifetimeMinutes: 10);

        Assert.Equal("Your FindMyRA registration code", subject);
        Assert.Contains("registration code is 654321", body);
        Assert.Contains("create your student account", body);
        Assert.Contains("This code expires in 10 minutes.", body);
        Assert.DoesNotContain("expires at", body, StringComparison.OrdinalIgnoreCase);
        AssertNoRawTimestamp(body);
    }

    [Theory]
    [InlineData(1, "This code expires in 1 minute.")]
    [InlineData(10, "This code expires in 10 minutes.")]
    [InlineData(60, "This code expires in 1 hour.")]
    [InlineData(120, "This code expires in 2 hours.")]
    [InlineData(90, "This code expires in 90 minutes.")]
    public void Formats_configured_lifetime_as_natural_relative_duration(int codeLifetimeMinutes, string expectedPhrase)
    {
        var (_, loginBody) = LoginCodeEmailCopy.For(EmailAuthPurpose.Login, "111111", codeLifetimeMinutes);
        var (_, registrationBody) = LoginCodeEmailCopy.For(EmailAuthPurpose.Registration, "222222", codeLifetimeMinutes);

        Assert.Contains(expectedPhrase, loginBody);
        Assert.Contains(expectedPhrase, registrationBody);
        AssertNoRawTimestamp(loginBody);
        AssertNoRawTimestamp(registrationBody);
    }

    private static void AssertNoRawTimestamp(string body) =>
        Assert.False(
            System.Text.RegularExpressions.Regex.IsMatch(body, @"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}"),
            "Email body must not include an ISO timestamp.");
}
