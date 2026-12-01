using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Repair.Models.Api;
using Repair.Models.Dto.Get;
using Repair.Models.Entity.Searchable;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Services.Caching;
using Repair.Tests.Shared.Factory;

namespace Repair.Tests.CacheTests;

public class EntityCacheViewTests
{
    public class Refresh
    {
        [Test]
        public async Task WithoutSort_OrdersById()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {second, first,});
            var cache = new CustomerCache(api.Object);
            using var left = cache.CreateView(Dispatch);

            // Act
            await left.Refresh();

            // Assert
            left.Items.Select(x => x.Id).Should().Equal(1, 2);
        }

        [Test]
        public async Task ReplacesCanonicalReferenceAndReappliesSort()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Anna");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Peter");
            GetCustomerDto updated = DtoFactory.CreateGetCustomer(1, 2, "Zoe");
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(updated);
            var cache = new CustomerCache(api.Object);
            using var view = cache.CreateView(Dispatch);
            await view.Refresh();
            await view.Sort(nameof(GetCustomerDto.Name), true);

            // Act
            await cache.GetSingle(1);

            // Assert
            view.Items.Select(x => x.Id).Should().Equal(2, 1);
            view.Items[1].Should().BeSameAs(updated);
        }

        [Test]
        public async Task WithChangedNestedCustomer_ReplacesOrderAndSorts()
        {
            // Arrange
            var api = new Mock<IOrderApi>(MockBehavior.Strict);
            GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(1, 1, "Anna"));
            GetOrderDto second = DtoFactory.CreateGetOrder(2, 1, DtoFactory.CreateGetCustomer(2, 1, "Peter"));
            GetOrderDto updated = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(1, 2, "Zoe"));
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(updated);
            var cache = new OrderCache(api.Object);
            using var view = cache.CreateView(Dispatch);
            await view.Refresh();
            await view.Sort($"{nameof(GetOrderDto.Customer)}.{nameof(GetCustomerDto.Name)}", true);

            // Act
            await cache.GetSingle(1);

            // Assert
            view.Items.Select(x => x.Id).Should().Equal(2, 1);
            view.Items[1].Should().BeSameAs(updated);
        }

        [Test]
        public async Task RetainsComplexCriteria()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Anna");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Peter");
            api.Setup(x => x.SearchComplex(It.Is<ComplexSearchableCustomer>(q =>
                q.Name == "Anna" && q.Searchable.Id == 1))).ReturnsAsync(new[] {first,});
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            var cache = new CustomerCache(api.Object);
            using var view = cache.CreateView(Dispatch);
            var criteria = new ComplexSearchableCustomer
                {Name = "Anna", Searchable = new SearchableCustomer {Id = 1,},};
            await view.Filter(criteria);
            criteria.Name = "Peter";
            criteria.Searchable.Id = 2;

            // Act
            await view.Refresh();

            // Assert
            view.Items.Should().ContainSingle().Which.Should().BeSameAs(first);
            api.Verify(x => x.SearchComplex(It.IsAny<ComplexSearchableCustomer>()), Times.Exactly(2));
        }
    }

    public class Sort
    {
        [Test]
        public async Task MaintainsIndependentViewOrdering()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {second, first,});
            var cache = new CustomerCache(api.Object);
            using var left = cache.CreateView(Dispatch);
            using var right = cache.CreateView(Dispatch);
            await left.Refresh();
            await right.Refresh();

            // Act
            await left.Sort(nameof(GetCustomerDto.Name));
            await right.Sort(nameof(GetCustomerDto.Name), false);

            // Assert
            left.Items.Select(x => x.Id).Should().Equal(2, 1);
            right.Items.Select(x => x.Id).Should().Equal(1, 2);
        }

        [Test]
        public async Task WithoutPropertyPath_RestoresIdOrdering()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {second, first,});
            var cache = new CustomerCache(api.Object);
            using var left = cache.CreateView(Dispatch);
            await left.Refresh();
            await left.Sort(nameof(GetCustomerDto.Name));

            // Act
            await left.Sort();

            // Assert
            left.Items.Select(x => x.Id).Should().Equal(1, 2);
        }

        [Test]
        public async Task WithNullableProperty_HandlesNullValues()
        {
            // Arrange
            var api = new Mock<IOrderApi>(MockBehavior.Strict);
            GetCustomerDto customer = DtoFactory.CreateGetCustomer(1, 1);
            GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, customer);
            GetOrderDto second = DtoFactory.CreateGetOrder(2, 1, customer);
            first.BorrowedDevice = "Phone";
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            var cache = new OrderCache(api.Object);
            using var view = cache.CreateView(Dispatch);
            await view.Refresh();

            // Act
            await view.Sort(nameof(GetOrderDto.BorrowedDevice));

            // Assert
            view.Items.Select(x => x.Id).Should().Equal(2, 1);
        }
    }

    public class Filter
    {
        [Test]
        public async Task MaintainsIndependentViewMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {second, first,});
            api.Setup(x => x.Search(It.Is<SearchableCustomer>(q => q.Name == "Anna"))).ReturnsAsync(new[] {second,});
            var cache = new CustomerCache(api.Object);
            using var left = cache.CreateView(Dispatch);
            using var right = cache.CreateView(Dispatch);
            await left.Refresh();
            await right.Refresh();
            await left.Sort(nameof(GetCustomerDto.Name));
            await right.Sort(nameof(GetCustomerDto.Name), false);

            // Act
            await right.Filter(new SearchableCustomer {Name = "Anna",});

            // Assert
            right.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
            left.Items.Should().HaveCount(2);
        }
    }

    public class Dispose
    {
        [Test]
        public async Task DisposedView_IsNotRefreshed()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto updated = DtoFactory.CreateGetCustomer(1, 2);
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first,});
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(updated);
            var cache = new CustomerCache(api.Object);
            using var view = cache.CreateView(Dispatch);
            await view.Refresh();
            view.Dispose();

            // Act
            await cache.GetSingle(1);

            // Assert
            view.Items[0].Should().BeSameAs(first);
        }
    }

    public class ClearFilter
    {
        [Test]
        public async Task RestoresAllEntities()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Anna");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Peter");
            api.Setup(x => x.SearchComplex(It.Is<ComplexSearchableCustomer>(q =>
                q.Name == "Anna" && q.Searchable.Id == 1))).ReturnsAsync(new[] {first,});
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            var cache = new CustomerCache(api.Object);
            using var view = cache.CreateView(Dispatch);
            var criteria = new ComplexSearchableCustomer
                {Name = "Anna", Searchable = new SearchableCustomer {Id = 1,},};
            await view.Filter(criteria);

            // Act
            await view.ClearFilter();

            // Assert
            view.Items.Should().HaveCount(2);
        }
    }

    private static Task Dispatch(Action action)
    {
        action();
        return Task.CompletedTask;
    }
}
