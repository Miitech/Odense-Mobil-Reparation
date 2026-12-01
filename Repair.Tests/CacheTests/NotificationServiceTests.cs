using Microsoft.Extensions.Logging.Abstractions;
using System.Threading.Tasks;
using FluentAssertions;
using Repair.Services;

namespace Repair.Tests.CacheTests;

public class NotificationServiceTests
{
    [Test]
    public async Task NotifyCustomerUpdated_AwaitsAllSubscribers()
    {
        // Arrange
        var service = new NotificationService(NullLogger<NotificationService>.Instance);
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int received = 0;
        service.CustomerUpdated += _ => pending.Task;
        service.CustomerUpdated += id => { received = id; return Task.CompletedTask; };

        // Act
        Task notification = service.NotifyCustomerUpdated(42);
        bool completedEarly = notification.IsCompleted;
        pending.SetResult();
        await notification;

        // Assert
        completedEarly.Should().BeFalse();
        received.Should().Be(42);
    }
}
