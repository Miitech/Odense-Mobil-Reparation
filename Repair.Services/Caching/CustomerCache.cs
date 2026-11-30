using Repair.Models.Api;
using Repair.Models.Dto.Add;
using Repair.Models.Dto.Get;
using Repair.Models.Dto.Update;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;
using Repair.Models.Services.Caching;

namespace Repair.Services.Caching;

public sealed class CustomerCache(ICustomerApi api) : EntityCache<
    SearchableCustomer, ComplexSearchableCustomer, AddCustomerDto, UpdateCustomerDto, GetCustomerDto>(api), ICustomerCache
{
}
