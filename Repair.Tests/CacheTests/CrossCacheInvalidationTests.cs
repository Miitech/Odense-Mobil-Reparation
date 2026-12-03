using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Repair.Models.Api;
using Repair.Models.Dto.Get;
using Repair.Models.Dto.Update;
using Repair.Services;
using Repair.Services.Caching;
using Repair.Tests.Shared.Factory;

namespace Repair.Tests.CacheTests;

public class CrossCacheInvalidationTests
{
    [Test]
    public async Task CustomerUpdate_InvalidatesAssociatedOrders()
    {
        // Arrange
        var notifications = new NotificationService(NullLogger<NotificationService>.Instance);
        var customers = new Mock<ICustomerApi>(MockBehavior.Strict);
        var orders = new Mock<IOrderApi>(MockBehavior.Strict);
        GetCustomerDto customer = DtoFactory.CreateGetCustomer(1, 1);
        GetOrderDto affected = DtoFactory.CreateGetOrder(1, 1, customer);
        GetOrderDto unaffected = DtoFactory.CreateGetOrder(2, 1, DtoFactory.CreateGetCustomer(2, 1));
        affected.CustomerId = 1;
        unaffected.CustomerId = 2;
        var dto = new UpdateCustomerDto();
        customers.Setup(x => x.UpdateSingle(1, dto)).ReturnsAsync(customer);
        orders.Setup(x => x.GetAll()).ReturnsAsync(new[] {affected, unaffected,});
        var customerCache = new CustomerCache(customers.Object, notifications, NullLogger<CustomerCache>.Instance);
        using var orderCache = new OrderCache(orders.Object, notifications, NullLogger<OrderCache>.Instance);
        using var view = orderCache.GetOrCreateView("view-1", action =>
        {
            action();
            return Task.CompletedTask;
        });
        await view.Refresh();

        // Act
        await customerCache.UpdateSingle(1, dto);

        // Assert
        orderCache.GetCached().Should().BeNull();
        view.Items.Should().ContainSingle().Which.Should().BeSameAs(unaffected);
    }

    [Test]
    public async Task CustomerDelete_InvalidatesPendingOrderRead()
    {
        // Arrange
        var notifications = new NotificationService(NullLogger<NotificationService>.Instance);
        var customers = new Mock<ICustomerApi>(MockBehavior.Strict);
        var orders = new Mock<IOrderApi>(MockBehavior.Strict);
        GetOrderDto affected = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(1, 1));
        affected.CustomerId = 1;
        var pending =
            new TaskCompletionSource<IEnumerable<GetOrderDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        orders.SetupSequence(x => x.GetAll()).Returns(pending.Task).ReturnsAsync(Array.Empty<GetOrderDto>());
        customers.Setup(x => x.DeleteSingle(1)).Returns(Task.CompletedTask);
        var customerCache = new CustomerCache(customers.Object, notifications, NullLogger<CustomerCache>.Instance);
        using var orderCache = new OrderCache(orders.Object, notifications, NullLogger<OrderCache>.Instance);
        var read = orderCache.GetAll();

        // Act
        await customerCache.DeleteSingle(1);
        pending.SetResult(new[] {affected,});
        var result = await read;

        // Assert
        result.Should().BeEmpty();
        orderCache.GetCached().Should().BeEmpty();
        orders.Verify(x => x.GetAll(), Times.Exactly(2));
    }
}
