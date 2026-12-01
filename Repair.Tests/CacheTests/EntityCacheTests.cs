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
        // Arrange
        var api = new Mock<ICustomerApi>(MockBehavior.Strict);
        GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
        GetCustomerDto second = DtoFactory.CreateGetCustomer(1, 1);
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
        var cache = new CustomerCache(api.Object);

        // Act
        GetCustomerDto initial = await cache.GetSingle(1);
        GetCustomerDto result = await cache.GetSingle(1);

        // Assert
        initial.Should().BeSameAs(first);
        result.Should().BeSameAs(first);
    }

    [Test]
    public async Task GetSingle_WithChangedVersion_ReplacesReference()
    {
        // Arrange
        var api = new Mock<ICustomerApi>(MockBehavior.Strict);
        GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
        GetCustomerDto second = DtoFactory.CreateGetCustomer(1, 2);
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
        var cache = new CustomerCache(api.Object);
        await cache.GetSingle(1);

        // Act
        GetCustomerDto result = await cache.GetSingle(1);

        // Assert
        result.Should().BeSameAs(second);
    }

    [Test]
    public async Task Search_WithMissingEntity_RetainsCanonicalReference()
    {
        // Arrange
        var api = new Mock<ICustomerApi>(MockBehavior.Strict);
        GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
        var searchable = new SearchableCustomer();
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first)
            .ReturnsAsync(DtoFactory.CreateGetCustomer(1, 1));
        api.Setup(x => x.Search(searchable)).ReturnsAsync(Array.Empty<GetCustomerDto>());
        var cache = new CustomerCache(api.Object);
        await cache.GetSingle(1);

        // Act
        var results = await cache.Search(searchable);
        GetCustomerDto result = await cache.GetSingle(1);

        // Assert
        results.Should().BeEmpty();
        result.Should().BeSameAs(first);
    }

    [Test]
    public async Task SearchComplex_AfterGetAll_ReusesCanonicalReferencesInResultOrder()
    {
        // Arrange
        var api = new Mock<ICustomerApi>(MockBehavior.Strict);
        GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
        GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1);
        var searchable = new ComplexSearchableCustomer();
        api.Setup(x => x.GetAll()).ReturnsAsync(new[] { first, second });
        api.Setup(x => x.SearchComplex(searchable)).ReturnsAsync(new[]
        {
            DtoFactory.CreateGetCustomer(2, 1), DtoFactory.CreateGetCustomer(1, 1),
        });
        var cache = new CustomerCache(api.Object);
        await cache.GetAll();

        // Act
        var result = (await cache.SearchComplex(searchable)).ToList();

        // Assert
        result.Should().HaveCount(2);
        result[0].Should().BeSameAs(second);
        result[1].Should().BeSameAs(first);
    }

    [Test]
    public async Task GetSingle_WithChangedNestedCustomer_ReplacesOrderReference()
    {
        // Arrange
        var api = new Mock<IOrderApi>(MockBehavior.Strict);
        GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 1));
        GetOrderDto second = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 2));
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
        var cache = new OrderCache(api.Object);
        await cache.GetSingle(1);

        // Act
        GetOrderDto result = await cache.GetSingle(1);

        // Assert
        result.Should().BeSameAs(second);
    }

    [Test]
    public async Task GetSingle_WithUnchangedNestedCustomer_RetainsOrderReference()
    {
        // Arrange
        var api = new Mock<IOrderApi>(MockBehavior.Strict);
        GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 1));
        GetOrderDto second = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 1));
        api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
        var cache = new OrderCache(api.Object);
        await cache.GetSingle(1);

        // Act
        GetOrderDto result = await cache.GetSingle(1);

        // Assert
        result.Should().BeSameAs(first);
    }
}
