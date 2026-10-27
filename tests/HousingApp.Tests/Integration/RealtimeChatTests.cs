using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HousingApp.Domain.Entities;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Tests.Integration;

public class RealtimeChatTests
{
    private static HubConnection Hub(CustomWebApplicationFactory factory, string? token) =>
        new HubConnectionBuilder().WithUrl("http://localhost/hubs/messaging", options =>
        {
            options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
            options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
            options.AccessTokenProvider = () => Task.FromResult(token);
        }).Build();

    [Fact]
    public async Task Real_signalr_client_receives_generic_committed_send_and_edit_including_sender_device()
    {
        using var factory = new CustomWebApplicationFactory();
        using var sender = factory.CreateClient();
        var senderToken = await TestAuthHelper.LoginAsync(sender, DevelopmentSeedIds.Student1Id);
        TestAuthHelper.SetBearerToken(sender, senderToken);
        using var recipient = factory.CreateClient();
        var recipientToken = await TestAuthHelper.LoginAsync(recipient, DevelopmentSeedIds.RaNorthAId);
        await using var senderHub = Hub(factory, senderToken);
        await using var recipientHub = Hub(factory, recipientToken);
        var senderEvents = System.Threading.Channels.Channel.CreateUnbounded<JsonElement>();
        var recipientEvents = System.Threading.Channels.Channel.CreateUnbounded<JsonElement>();
        senderHub.On<JsonElement>("ChatChanged", e => senderEvents.Writer.TryWrite(e));
        recipientHub.On<JsonElement>("ChatChanged", e => recipientEvents.Writer.TryWrite(e));
        await senderHub.StartAsync();
        await recipientHub.StartAsync();
        var conversationId = DevelopmentSeedIds.DirectConversationId;
        var send = await sender.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/messages", new { body = "private body" });
        Assert.Equal(HttpStatusCode.Created, send.StatusCode);
        var sent = await send.Content.ReadFromJsonAsync<JsonElement>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        foreach (var reader in new[] { senderEvents.Reader, recipientEvents.Reader })
        {
            var hint = await reader.ReadAsync(timeout.Token);
            Assert.Equal(new[] { "changeType", "conversationId", "messageId", "updatedAt" }, hint.EnumerateObject().Select(p => p.Name).Order().ToArray());
            Assert.Equal("created", hint.GetProperty("changeType").GetString());
            Assert.Equal(sent.GetProperty("id").GetGuid(), hint.GetProperty("messageId").GetGuid());
            using var scope = factory.Services.CreateScope();
            Assert.True(await scope.ServiceProvider.GetRequiredService<HousingDbContext>().Messages.AsNoTracking().AnyAsync(m => m.Id == hint.GetProperty("messageId").GetGuid()));
        }
        var edit = await sender.PutAsJsonAsync($"/api/v1/conversations/{conversationId}/messages/{sent.GetProperty("id").GetGuid()}", new { body = "edited private body" });
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var edited = await recipientEvents.Reader.ReadAsync(timeout.Token);
        Assert.Equal("edited", edited.GetProperty("changeType").GetString());
        Assert.Equal(sent.GetProperty("id").GetGuid(), edited.GetProperty("messageId").GetGuid());
    }

    [Fact]
    public async Task Hub_requires_authentication()
    {
        using var factory = new CustomWebApplicationFactory();
        await using var hub = Hub(factory, null);
        await Assert.ThrowsAsync<HttpRequestException>(() => hub.StartAsync());
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/hubs/messaging/negotiate?negotiateVersion=1", null)).StatusCode);
    }

    [Fact]
    public async Task Hub_rejects_unrelated_revoked_deactivated_and_removed_membership_without_cross_chat_events()
    {
        using var factory = new CustomWebApplicationFactory();
        using var sender = factory.CreateClient();
        var senderToken = await TestAuthHelper.LoginAsync(sender, DevelopmentSeedIds.Student1Id);
        TestAuthHelper.SetBearerToken(sender, senderToken);

        using var unrelated = factory.CreateClient();
        var unrelatedToken = await TestAuthHelper.LoginAsync(unrelated, DevelopmentSeedIds.Student4Id);
        await using var unrelatedHub = Hub(factory, unrelatedToken);
        var unrelatedEvents = System.Threading.Channels.Channel.CreateUnbounded<JsonElement>();
        unrelatedHub.On<JsonElement>("ChatChanged", e => unrelatedEvents.Writer.TryWrite(e));
        await unrelatedHub.StartAsync();

        using var member = factory.CreateClient();
        var memberToken = await TestAuthHelper.LoginAsync(member, DevelopmentSeedIds.Student2Id);
        await using var memberHub = Hub(factory, memberToken);
        var memberEvents = System.Threading.Channels.Channel.CreateUnbounded<JsonElement>();
        memberHub.On<JsonElement>("ChatChanged", e => memberEvents.Writer.TryWrite(e));
        await memberHub.StartAsync();

        var directId = DevelopmentSeedIds.DirectConversationId;
        var groupId = DevelopmentSeedIds.SectionGroupConversationId;
        var sendDirect = await sender.PostAsJsonAsync($"/api/v1/conversations/{directId}/messages", new { body = "direct only" });
        Assert.Equal(HttpStatusCode.Created, sendDirect.StatusCode);
        await Task.Delay(300);
        Assert.False(unrelatedEvents.Reader.TryRead(out _));
        Assert.False(memberEvents.Reader.TryRead(out _));

        var sendGroup = await sender.PostAsJsonAsync($"/api/v1/conversations/{groupId}/messages", new { body = "group body" });
        Assert.Equal(HttpStatusCode.Created, sendGroup.StatusCode);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var groupHint = await memberEvents.Reader.ReadAsync(timeout.Token);
        Assert.Equal(groupId, groupHint.GetProperty("conversationId").GetGuid());
        Assert.False(unrelatedEvents.Reader.TryRead(out _));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var membership = await db.ConversationMembersSet.SingleAsync(m =>
                m.ConversationId == groupId && m.UserId == DevelopmentSeedIds.Student2Id);
            membership.LeftAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }

        var afterRemoval = await sender.PostAsJsonAsync($"/api/v1/conversations/{groupId}/messages", new { body = "after removal" });
        Assert.Equal(HttpStatusCode.Created, afterRemoval.StatusCode);
        await Task.Delay(300);
        Assert.False(memberEvents.Reader.TryRead(out _));

        using var revoked = factory.CreateClient();
        var revokedToken = await TestAuthHelper.LoginAsync(revoked, DevelopmentSeedIds.Student3Id);
        await using var revokedHub = Hub(factory, revokedToken);
        await revokedHub.StartAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            foreach (var token in await db.RefreshTokensSet.Where(t => t.UserId == DevelopmentSeedIds.Student3Id).ToListAsync())
            {
                token.RevokedAt = DateTimeOffset.UtcNow;
            }
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new HubConnectionBuilder().WithUrl("http://localhost/hubs/messaging", options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(revokedToken);
            }).Build().StartAsync());

        using var deactivated = factory.CreateClient();
        var deactivatedToken = await TestAuthHelper.LoginAsync(deactivated, DevelopmentSeedIds.Student5Id);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var user = await db.UsersSet.SingleAsync(u => u.Id == DevelopmentSeedIds.Student5Id);
            user.IsActive = false;
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAnyAsync<Exception>(() => Hub(factory, deactivatedToken).StartAsync());
    }

    [Fact]
    public async Task Auth_before_limiter_preserves_anonymous_401_and_authenticated_hub_connect()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        // Auth runs before the global limiter; anonymous negotiate remains 401 (not silently allowed).
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync("/hubs/messaging/negotiate?negotiateVersion=1", null)).StatusCode);

        using var authed = factory.CreateClient();
        var token = await TestAuthHelper.LoginAsync(authed, DevelopmentSeedIds.Student1Id);
        await using var hub = Hub(factory, token);
        await hub.StartAsync();
        Assert.Equal(HubConnectionState.Connected, hub.State);
    }

    [Fact]
    public async Task Latest_history_and_tuple_cursor_cover_more_than_50_with_timestamp_ties_without_breaking_legacy_pages()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        TestAuthHelper.SetBearerToken(client, await TestAuthHelper.LoginAsync(client, DevelopmentSeedIds.Student1Id));
        var conversationId = DevelopmentSeedIds.DirectConversationId;
        var at = DateTimeOffset.UtcNow.AddMinutes(-1);
        var ids = Enumerable.Range(1, 75).Select(i => Guid.Parse($"00000000-0000-0000-0000-{i:D12}")).ToArray();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            db.Messages.RemoveRange(await db.Messages.Where(m => m.ConversationId == conversationId).ToListAsync());
            db.Messages.AddRange(ids.Select(id => new Message { Id = id, ConversationId = conversationId,
                SenderId = DevelopmentSeedIds.Student1Id, Body = "history", CreatedAt = at }));
            await db.SaveChangesAsync();
        }
        var latest = (await client.GetFromJsonAsync<JsonElement[]>($"/api/v1/conversations/{conversationId}/messages?latest=true"))!;
        Assert.Equal(ids.Skip(25), latest.Select(m => m.GetProperty("id").GetGuid()));
        var before = Uri.EscapeDataString(at.ToString("O"));
        var older = (await client.GetFromJsonAsync<JsonElement[]>($"/api/v1/conversations/{conversationId}/messages?latest=true&before={before}&beforeId={ids[25]}"))!;
        Assert.Equal(ids.Take(25), older.Select(m => m.GetProperty("id").GetGuid()));
        var legacy = (await client.GetFromJsonAsync<JsonElement[]>($"/api/v1/conversations/{conversationId}/messages?page=1&pageSize=50"))!;
        Assert.Equal(ids.Take(50), legacy.Select(m => m.GetProperty("id").GetGuid()));
    }
}
