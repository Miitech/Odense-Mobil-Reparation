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
    public class GetSingle
    {
        [Test]
        public async Task WithUnchangedVersion_RetainsReference()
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
        public async Task WithChangedVersion_ReplacesReference()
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
        public async Task WithChangedNestedCustomer_ReplacesOrderReference()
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
        public async Task WithUnchangedNestedCustomer_RetainsOrderReference()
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

    public class Search
    {
        [Test]
        public async Task WithMissingEntity_RetainsCanonicalReference()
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
        public async Task WithPreviouslyExecutedCriteria_StillCallsApiAndReplacesMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1);
            var criteria = new SearchableCustomer();
            api.SetupSequence(x => x.Search(criteria)).ReturnsAsync(new[] { first }).ReturnsAsync(new[] { second });
            var cache = new CustomerCache(api.Object);
            await cache.Search(criteria);

            // Act
            await cache.Search(new SearchableCustomer());

            // Assert
            cache.GetCached(criteria).Should().ContainSingle().Which.Should().BeSameAs(second);
            api.Verify(x => x.Search(It.IsAny<SearchableCustomer>()), Times.Exactly(2));
        }
    }

    public class SearchComplex
    {
        [Test]
        public async Task AfterGetAll_ReusesCanonicalReferencesInResultOrder()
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
    }

    public class GetCached
    {
        [Test]
        public void WithoutPreviousQueries_ReturnsNull()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            var cache = new CustomerCache(api.Object);

            // Act
            var all = cache.GetCached();
            var simple = cache.GetCached(new SearchableCustomer());
            var complex = cache.GetCached(new ComplexSearchableCustomer());

            // Assert
            all.Should().BeNull();
            simple.Should().BeNull();
            complex.Should().BeNull();
        }

        [Test]
        public async Task AfterEmptySearch_ReturnsEmptyCollection()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            api.Setup(x => x.Search(It.IsAny<SearchableCustomer>())).ReturnsAsync(Array.Empty<GetCustomerDto>());
            var cache = new CustomerCache(api.Object);
            await cache.Search(new SearchableCustomer());

            // Act
            var result = cache.GetCached(new SearchableCustomer());

            // Assert
            result.Should().NotBeNull().And.BeEmpty();
            api.Verify(x => x.Search(It.IsAny<SearchableCustomer>()), Times.Once);
        }

        [Test]
        public async Task AfterGetAll_PreservesResultOrderAndCanonicalReferences()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1);
            GetCustomerDto updated = DtoFactory.CreateGetCustomer(1, 2);
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] { second, first });
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(updated);
            var cache = new CustomerCache(api.Object);
            await cache.GetAll();
            await cache.GetSingle(1);

            // Act
            var result = cache.GetCached();

            // Assert
            result.Should().HaveCount(2);
            result![0].Should().BeSameAs(second);
            result[1].Should().BeSameAs(updated);
            api.Verify(x => x.GetAll(), Times.Once);
        }

        [Test]
        public async Task WithDifferentSimpleCriteria_RetainsIndependentMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Anna");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Peter");
            var anna = new SearchableCustomer { Name = "Anna" };
            var peter = new SearchableCustomer { Name = "Peter" };
            api.Setup(x => x.Search(anna)).ReturnsAsync(new[] { first });
            api.Setup(x => x.Search(peter)).ReturnsAsync(new[] { second });
            var cache = new CustomerCache(api.Object);
            await cache.Search(anna);
            await cache.Search(peter);

            // Act
            var firstResult = cache.GetCached(new SearchableCustomer { Name = "Anna" });
            var secondResult = cache.GetCached(new SearchableCustomer { Name = "Peter" });

            // Assert
            firstResult.Should().ContainSingle().Which.Should().BeSameAs(first);
            secondResult.Should().ContainSingle().Which.Should().BeSameAs(second);
            cache.GetCached().Should().BeNull();
        }

        [Test]
        public async Task AfterCriteriaMutation_RetainsOriginalComplexKey()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Anna");
            var criteria = new ComplexSearchableCustomer { Name = "Anna", Searchable = new() { Id = 1 } };
            api.Setup(x => x.SearchComplex(It.Is<ComplexSearchableCustomer>(q => q.Name == "Anna" && q.Searchable.Id == 1)))
                .ReturnsAsync(new[] { first });
            var cache = new CustomerCache(api.Object);
            await cache.SearchComplex(criteria);
            criteria.Name = "Peter";
            criteria.Searchable.Id = 2;

            // Act
            var result = cache.GetCached(new ComplexSearchableCustomer { Name = "Anna", Searchable = new() { Id = 1 } });
            var changed = cache.GetCached(criteria);

            // Assert
            result.Should().ContainSingle().Which.Should().BeSameAs(first);
            changed.Should().BeNull();
        }
    }
}
