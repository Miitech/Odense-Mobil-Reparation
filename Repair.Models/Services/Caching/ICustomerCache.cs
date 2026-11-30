using Repair.Abstractions.Services.Caching;
using Repair.Models.Dto.Add;
using Repair.Models.Dto.Get;
using Repair.Models.Dto.Update;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;

namespace Repair.Models.Services.Caching;

public interface ICustomerCache : IEntityCache<
    SearchableCustomer, ComplexSearchableCustomer, AddCustomerDto, UpdateCustomerDto, GetCustomerDto>;
