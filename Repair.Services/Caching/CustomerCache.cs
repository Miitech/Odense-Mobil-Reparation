using Microsoft.Extensions.Logging;
using Repair.Abstractions.Services;
using Repair.Models.Api;
using Repair.Models.Dto.Add;
using Repair.Models.Dto.Get;
using Repair.Models.Dto.Update;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;
using Repair.Models.Services.Caching;

namespace Repair.Services.Caching;

public sealed class CustomerCache(ICustomerApi api, INotificationService notifications, ILogger<CustomerCache> logger)
    : EntityCache<SearchableCustomer, ComplexSearchableCustomer, AddCustomerDto, UpdateCustomerDto, GetCustomerDto>(api,
        logger), ICustomerCache
{
    public override async Task<GetCustomerDto> UpdateSingle(int id, UpdateCustomerDto dto)
    {
        GetCustomerDto result = await base.UpdateSingle(id, dto);
        await notifications.NotifyCustomerUpdated(id);
        return result;
    }

    public override async Task DeleteSingle(int id)
    {
        await base.DeleteSingle(id);
        await notifications.NotifyCustomerDeleted(id);
    }
}
