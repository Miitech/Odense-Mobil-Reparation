using Repair.Abstractions.Services;
using Repair.Models.Services;

namespace Repair.Services;

public sealed class NotificationService : INotificationService
{
    public event Func<int, Task>? CustomerUpdated;
    public event Func<int, Task>? CustomerDeleted;

    public Task NotifyCustomerUpdated(int id) => Notify(CustomerUpdated, id);
    public Task NotifyCustomerDeleted(int id) => Notify(CustomerDeleted, id);

    /// <summary>Awaits every subscriber rather than only the last multicast delegate result.</summary>
    private async Task Notify(Func<int, Task>? handlers, int id)
    {
        if (handlers is null)
        {
            return;
        }

        await Task.WhenAll(handlers.GetInvocationList().Cast<Func<int, Task>>()
            .Select(async handler => await handler(id)));
    }
}
