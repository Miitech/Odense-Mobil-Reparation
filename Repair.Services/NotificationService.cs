using Microsoft.Extensions.Logging;
using Repair.Abstractions.Services;

namespace Repair.Services;

public sealed class NotificationService(ILogger<NotificationService> logger) : INotificationService
{
    public event Func<int, Task>? CustomerUpdated;
    public event Func<int, Task>? CustomerDeleted;

    public Task NotifyCustomerUpdated(int id)
    {
        return Notify(CustomerUpdated, id, nameof(CustomerUpdated));
    }

    public Task NotifyCustomerDeleted(int id)
    {
        return Notify(CustomerDeleted, id, nameof(CustomerDeleted));
    }

    /// <summary>Awaits every subscriber rather than only the last multicast delegate result.</summary>
    private async Task Notify(Func<int, Task>? handlers, int id, string notification)
    {
        logger.LogDebug("Publishing {Notification} for customer {EntityId}.", notification, id);
        if (handlers is null)
        {
            return;
        }

        await Task.WhenAll(handlers.GetInvocationList().Cast<Func<int, Task>>()
            .Select(async handler => await handler(id)));
    }
}
