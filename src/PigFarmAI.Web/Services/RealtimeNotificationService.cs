using System.Collections.Concurrent;
using System.Threading.Channels;

namespace PigFarmAI.Web.Services;

public sealed record RealtimeNotificationEvent(
    string EventId,
    string Kind,
    string Title,
    string Message,
    string? Url,
    long? LoId,
    string ActorUserId,
    DateTime CreatedAtUtc,
    IReadOnlyCollection<string>? TargetUserIds = null,
    IReadOnlyCollection<string>? TargetRoles = null);

public interface IRealtimeNotificationService
{
    (Guid SubscriptionId, ChannelReader<RealtimeNotificationEvent> Reader) Subscribe(string userId, string role);
    void Unsubscribe(Guid subscriptionId);
    void Publish(RealtimeNotificationEvent notification);
}

public sealed class RealtimeNotificationService : IRealtimeNotificationService
{
    private sealed record Subscriber(string UserId, string Role, Channel<RealtimeNotificationEvent> Channel);

    private readonly ConcurrentDictionary<Guid, Subscriber> _subscribers = new();

    public (Guid SubscriptionId, ChannelReader<RealtimeNotificationEvent> Reader) Subscribe(string userId, string role)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<RealtimeNotificationEvent>(new BoundedChannelOptions(32)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });
        _subscribers[id] = new Subscriber(userId, role, channel);
        return (id, channel.Reader);
    }

    public void Unsubscribe(Guid subscriptionId)
    {
        if (_subscribers.TryRemove(subscriptionId, out var sub))
        {
            sub.Channel.Writer.TryComplete();
        }
    }

    public void Publish(RealtimeNotificationEvent notification)
    {
        if (_subscribers.IsEmpty) return;

        foreach (var kv in _subscribers)
        {
            var sub = kv.Value;
            if (string.Equals(sub.UserId, notification.ActorUserId, StringComparison.Ordinal))
                continue;

            bool matchesUser = notification.TargetUserIds != null
                && notification.TargetUserIds.Contains(sub.UserId, StringComparer.Ordinal);
            bool matchesRole = notification.TargetRoles != null
                && !string.IsNullOrEmpty(sub.Role)
                && notification.TargetRoles.Contains(sub.Role, StringComparer.OrdinalIgnoreCase);

            if (matchesUser || matchesRole)
            {
                sub.Channel.Writer.TryWrite(notification);
            }
        }
    }
}
