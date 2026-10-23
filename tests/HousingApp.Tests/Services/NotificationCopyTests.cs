using HousingApp.Application.Services;

namespace HousingApp.Tests.Services;

public class NotificationCopyTests
{
    [Fact]
    public void Chat_copy_is_exact_generic_privacy_safe_wording()
    {
        var conversationId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var (title, body, deepLink) = NotificationCopy.ForChatMessage(conversationId);

        Assert.Equal("New message", title);
        Assert.Equal("You have new message", body);
        Assert.Equal($"/communication/{conversationId:D}", deepLink);
        AssertNoSensitiveLeak(title, body);
    }

    [Fact]
    public void Supply_submitted_copy_is_exact_generic_privacy_safe_wording()
    {
        var requestId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var (title, body, deepLink) = NotificationCopy.ForSupplySubmitted(requestId);

        Assert.Equal("New request", title);
        Assert.Equal("you have a new request", body);
        Assert.Equal($"/requests/{requestId:D}", deepLink);
        AssertNoSensitiveLeak(title, body);
        Assert.DoesNotContain("student", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("section", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Supply_fulfilled_copy_is_exact_generic_privacy_safe_wording()
    {
        var requestId = Guid.Parse("99999999-8888-7777-6666-555555555555");
        var (title, body, deepLink) = NotificationCopy.ForSupplyFulfilled(requestId);

        Assert.Equal("Request update", title);
        Assert.Equal("Your request was fulfilled", body);
        Assert.Equal($"/requests/{requestId:D}", deepLink);
        AssertNoSensitiveLeak(title, body);
    }

    private static void AssertNoSensitiveLeak(string title, string body)
    {
        foreach (var fragment in new[]
                 {
                     "@", "http://", "https://", "secret", "password", "code ",
                     "Room", "Hall", "North", "email"
                 })
        {
            Assert.DoesNotContain(fragment, title, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(fragment, body, StringComparison.OrdinalIgnoreCase);
        }
    }
}
