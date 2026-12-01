namespace Repair.Abstractions.Services;

public interface INotificationService
{
    event Func<int, Task>? CustomerUpdated;
    event Func<int, Task>? CustomerDeleted;

    Task NotifyCustomerUpdated(int id);
    Task NotifyCustomerDeleted(int id);
}
