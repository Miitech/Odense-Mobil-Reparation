using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Repair.Models.Api;
using Repair.Models.Dto.Get;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;
using Repair.Services.Caching;
using Repair.Tests.Shared.Factory;

namespace Repair.Tests.CacheTests;

public class EntityCacheTests
{
    [Test]
    public async Task GetSingle_WithUnchangedVersion_RetainsReference()
    {
        var api = new Mock<ICustomerApi>(MockBehavior.Strict);
        var first = DtoFactory.CreateGetCustomer(1, 1);
        var second = DtoFactory.CreateGetCustomer(1, 1);
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
        var cache = new CustomerCache(api.Object);

        (await cache.GetSingle(1)).Should().BeSameAs(first);
        (await cache.GetSingle(1)).Should().BeSameAs(first);
    }

    [Test]
    public async Task GetSingle_WithChangedVersion_ReplacesReference()
    {
        var api = new Mock<ICustomerApi>(MockBehavior.Strict);
        var first = DtoFactory.CreateGetCustomer(1, 1);
        var second = DtoFactory.CreateGetCustomer(1, 2);
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
        var cache = new CustomerCache(api.Object);

        await cache.GetSingle(1);
        (await cache.GetSingle(1)).Should().BeSameAs(second);
    }

    [Test]
    public async Task Search_WithMissingEntity_RetainsCanonicalReference()
    {
        var api = new Mock<ICustomerApi>(MockBehavior.Strict);
        var first = DtoFactory.CreateGetCustomer(1, 1);
        var searchable = new SearchableCustomer();
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first)
            .ReturnsAsync(DtoFactory.CreateGetCustomer(1, 1));
        api.Setup(x => x.Search(searchable)).ReturnsAsync(Array.Empty<GetCustomerDto>());
        var cache = new CustomerCache(api.Object);

        await cache.GetSingle(1);
        (await cache.Search(searchable)).Should().BeEmpty();
        (await cache.GetSingle(1)).Should().BeSameAs(first);
    }

    [Test]
    public async Task SearchComplex_AfterGetAll_ReusesCanonicalReferencesInResultOrder()
    {
        var api = new Mock<ICustomerApi>(MockBehavior.Strict);
        var first = DtoFactory.CreateGetCustomer(1, 1);
        var second = DtoFactory.CreateGetCustomer(2, 1);
        var searchable = new ComplexSearchableCustomer();
        api.Setup(x => x.GetAll()).ReturnsAsync(new[] { first, second });
        api.Setup(x => x.SearchComplex(searchable)).ReturnsAsync(new[]
        {
            DtoFactory.CreateGetCustomer(2, 1), DtoFactory.CreateGetCustomer(1, 1),
        });
        var cache = new CustomerCache(api.Object);

        await cache.GetAll();
        var result = (await cache.SearchComplex(searchable)).ToList();
        result.Should().HaveCount(2);
        result[0].Should().BeSameAs(second);
        result[1].Should().BeSameAs(first);
    }

    [Test]
    public async Task GetSingle_WithChangedNestedCustomer_ReplacesOrderReference()
    {
        var api = new Mock<IOrderApi>(MockBehavior.Strict);
        var first = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 1));
        var second = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 2));
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
        var cache = new OrderCache(api.Object);

        await cache.GetSingle(1);
        (await cache.GetSingle(1)).Should().BeSameAs(second);
    }

    [Test]
    public async Task GetSingle_WithUnchangedNestedCustomer_RetainsOrderReference()
    {
        var api = new Mock<IOrderApi>(MockBehavior.Strict);
        var first = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 1));
        var second = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 1));
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
        var cache = new OrderCache(api.Object);

        await cache.GetSingle(1);
        (await cache.GetSingle(1)).Should().BeSameAs(first);
    }
}
