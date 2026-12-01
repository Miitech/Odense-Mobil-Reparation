using Microsoft.Extensions.Logging;
using Repair.Abstractions.Services;
using Repair.Models.Api;
using Repair.Models.Dto.Add;
using Repair.Models.Dto.Get;
using Repair.Models.Dto.Update;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;
using Repair.Models.Services.Caching;
using Repair.Models.Extensions;

namespace Repair.Services.Caching;

public sealed class OrderCache : EntityCache<
    SearchableOrder, ComplexSearchableOrder, AddOrderDto, UpdateOrderDto, GetOrderDto>, IOrderCache, IDisposable
{
    private readonly INotificationService notifications;

    public OrderCache(IOrderApi api, INotificationService notifications, ILogger<OrderCache> logger)
        : base(api, logger)
    {
        this.notifications = notifications;
        notifications.CustomerUpdated += InvalidateCustomerOrders;
        notifications.CustomerDeleted += InvalidateCustomerOrders;
    }

    private Task InvalidateCustomerOrders(int id)
    {
        return InvalidateEntities(order => order.CustomerId == id);
    }

    public void Dispose()
    {
        notifications.CustomerUpdated -= InvalidateCustomerOrders;
        notifications.CustomerDeleted -= InvalidateCustomerOrders;
    }

    protected override bool HaveSameVersion(GetOrderDto current, GetOrderDto incoming)
        => base.HaveSameVersion(current, incoming) && current.Customer.HasSameVersion(incoming.Customer);

    /// <inheritdoc/>
    protected override int CompareFreshness(GetOrderDto current, GetOrderDto incoming)
    {
        int comparison = base.CompareFreshness(current, incoming);
        return comparison != 0
            ? comparison
            : incoming.Customer.UpdatedDateTime.CompareTo(current.Customer.UpdatedDateTime);
    }
}
