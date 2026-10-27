using System.Collections.Concurrent;
using System.Security.Claims;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Api.Messaging;

/// <summary>Connection-specific registry only — never a conversation membership cache.</summary>
public sealed class MessagingConnections
{
    private readonly ConcurrentDictionary<string, ConnectionEntry> _connections = new();

    public void Add(string id, ClaimsPrincipal principal, Action abort) =>
        _connections[id] = new ConnectionEntry(principal, abort);

    public void Remove(string id) => _connections.TryRemove(id, out _);

    public KeyValuePair<string, ConnectionEntry>[] Snapshot() => _connections.ToArray();

    public sealed record ConnectionEntry(ClaimsPrincipal Principal, Action Abort);
}

[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public sealed class MessagingHub(MessagingConnections connections) : Hub
{
    public override Task OnConnectedAsync()
    {
        connections.Add(Context.ConnectionId, Context.User!, Context.Abort);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    // Intentionally no client-callable methods, joins, or supplied scopes.
}

public sealed record ChatChanged(Guid ConversationId, Guid MessageId, string ChangeType, DateTimeOffset UpdatedAt);

public interface IChatChangePublisher
{
    Task PublishAsync(ChatChanged change, CancellationToken cancellationToken = default);
}

public sealed class ChatChangePublisher(
    HousingDbContext db,
    IAssignmentAuthorizationService authorization,
    MessagingConnections connections,
    IHubContext<MessagingHub> hub,
    TimeProvider clock) : IChatChangePublisher
{
    public async Task PublishAsync(ChatChanged change, CancellationToken cancellationToken = default)
    {
        foreach (var (connectionId, entry) in connections.Snapshot())
        {
            var principal = entry.Principal;
            if (!TryUserId(principal, out var userId) ||
                !Guid.TryParse(principal.FindFirstValue("sid"), out var sessionId) ||
                !Enum.TryParse<HousingApp.Domain.Enums.UserRole>(principal.FindFirstValue(ClaimTypes.Role), out var role))
            {
                continue;
            }

            var now = clock.GetUtcNow();
            // Access-token expiration uses wall time, as does existing JWT issuance/validation.
            if (!long.TryParse(principal.FindFirstValue("exp"), out var expiry) ||
                DateTimeOffset.FromUnixTimeSeconds(expiry) <= DateTimeOffset.UtcNow)
            {
                Close(connectionId, entry);
                continue;
            }

            if (!await db.UsersSet.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsActive && u.Role == role &&
                    (!u.IsOwner || principal.HasClaim("auth_method", "otp")), cancellationToken) ||
                !await db.RefreshTokensSet.AsNoTracking().AnyAsync(t => t.Id == sessionId && t.UserId == userId &&
                    t.RevokedAt == null && t.ExpiresAt > now, cancellationToken))
            {
                Close(connectionId, entry);
                continue;
            }

            if (!await authorization.CanAccessConversationAsync(userId, role, change.ConversationId, cancellationToken))
            {
                continue;
            }

            await hub.Clients.Client(connectionId).SendAsync("ChatChanged", change, cancellationToken);
        }
    }

    private void Close(string connectionId, MessagingConnections.ConnectionEntry entry)
    {
        connections.Remove(connectionId);
        try
        {
            entry.Abort();
        }
        catch
        {
            // Connection may already be gone.
        }
    }

    private static bool TryUserId(ClaimsPrincipal principal, out Guid userId) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId) ||
        Guid.TryParse(principal.FindFirstValue("sub"), out userId);
}
