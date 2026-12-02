using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Repair.Models.Api;
using Repair.Models.Dto.Get;
using Repair.Models.Dto.Add;
using Repair.Models.Dto.Update;
using Repair.Models.Entity.Searchable;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Services.Caching;
using Repair.Services;
using Repair.Tests.Shared.Factory;

namespace Repair.Tests.CacheTests;

public class EntityCacheViewTests
{
    public class Refresh
    {
        [Test]
        public async Task WithCachedResults_DisplaysBeforeApiCompletes()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetAll()).ReturnsAsync(new[] {first, second,}).Returns(pending.Task);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetAll();
            using var view = cache.GetOrCreateView("view-1", Dispatch);

            // Act
            Task request = view.Refresh();

            // Assert
            try
            {
                request.IsCompleted.Should().BeFalse();
                view.Items.Select(x => x.Id).Should().Equal(1, 2);
            }
            finally
            {
                pending.SetResult(new[] {second,});
                await request;
            }

            view.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
        }

        [Test]
        public async Task WithoutCachedResults_WaitsForApi()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.Setup(x => x.GetAll()).Returns(pending.Task);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);

            // Act
            Task request = view.Refresh();

            // Assert
            try
            {
                request.IsCompleted.Should().BeFalse();
                view.Items.Should().BeEmpty();
            }
            finally
            {
                pending.SetResult(new[] {second,});
                await request;
            }

            view.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
        }

        [Test]
        public async Task WithCachedResults_PreservesSorting()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetAll()).ReturnsAsync(new[] {first, second,}).Returns(pending.Task);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetAll();
            using var view = cache.GetOrCreateView("view-1", Dispatch);
            await view.Sort(nameof(GetCustomerDto.Name));

            // Act
            Task request = view.Refresh();

            // Assert
            try
            {
                request.IsCompleted.Should().BeFalse();
                view.Items.Select(x => x.Id).Should().Equal(2, 1);
            }
            finally
            {
                pending.SetResult(new[] {second,});
                await request;
            }

            view.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
        }

        [Test]
        public async Task WithFailedApiRequest_RetainsCachedResults()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetAll()).ReturnsAsync(new[] {first, second,}).Returns(pending.Task);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetAll();
            using var view = cache.GetOrCreateView("view-1", Dispatch);

            // Act
            Task request = view.Refresh();

            // Assert
            try
            {
                request.IsCompleted.Should().BeFalse();
                view.Items.Select(x => x.Id).Should().Equal(1, 2);
            }
            finally
            {
                pending.SetException(new Exception("Simulated API refresh failure"));
                Func<Task> complete = () => request;
                await complete.Should().ThrowExactlyAsync<Exception>();
            }

            view.Items.Select(x => x.Id).Should().Equal(1, 2);
        }

        [Test]
        public async Task WithoutSort_OrdersById()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {second, first,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var left = cache.GetOrCreateView("left-1", Dispatch);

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
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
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
            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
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
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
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
        public async Task WithMixedCaseStrings_SortsIgnoringCase()
        {
            // Arrange
            var api = new Mock<IOrderApi>(MockBehavior.Strict);
            GetCustomerDto customer = DtoFactory.CreateGetCustomer(1, 1);

            GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, customer);
            GetOrderDto second = DtoFactory.CreateGetOrder(2, 1, customer);
            GetOrderDto third = DtoFactory.CreateGetOrder(3, 1, customer);

            first.HandInWhat = "Samsung S23";
            second.HandInWhat = "aaaaa";
            third.HandInWhat = "Google Pixel 9";

            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second, third,});

            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);

            using var view = cache.GetOrCreateView("OrdersPage-1", Dispatch);
            await view.Refresh();

            // Act
            await view.Sort(nameof(GetOrderDto.HandInWhat), true);

            // Assert
            view.Items.Select(x => x.HandInWhat).Should().Equal("aaaaa", "Google Pixel 9", "Samsung S23");
        }

        [Test]
        public async Task MaintainsIndependentViewOrdering()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {second, first,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var left = cache.GetOrCreateView("left-1", Dispatch);
            using var right = cache.GetOrCreateView("right-1", Dispatch);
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
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var left = cache.GetOrCreateView("left-1", Dispatch);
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
            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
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
        public async Task WithCachedSimpleCriteria_DisplaysBeforeApiCompletes()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            var criteria = new SearchableCustomer {Name = "Zoe",};
            api.SetupSequence(x => x.Search(It.IsAny<SearchableCustomer>())).ReturnsAsync(new[] {first,})
                .Returns(pending.Task);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.Search(criteria);
            using var view = cache.GetOrCreateView("view-1", Dispatch);

            // Act
            Task request = view.Filter(criteria);

            // Assert
            try
            {
                request.IsCompleted.Should().BeFalse();
                view.Items.Should().ContainSingle().Which.Should().BeSameAs(first);
            }
            finally
            {
                pending.SetResult(new[] {second,});
                await request;
            }

            view.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
        }

        [Test]
        public async Task WithCachedComplexCriteria_DisplaysBeforeApiCompletes()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            var criteria = new ComplexSearchableCustomer {Name = "Zoe",};
            api.SetupSequence(x => x.SearchComplex(It.IsAny<ComplexSearchableCustomer>())).ReturnsAsync(new[] {first,})
                .Returns(pending.Task);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.SearchComplex(criteria);
            using var view = cache.GetOrCreateView("view-1", Dispatch);

            // Act
            Task request = view.Filter(criteria);

            // Assert
            try
            {
                request.IsCompleted.Should().BeFalse();
                view.Items.Should().ContainSingle().Which.Should().BeSameAs(first);
            }
            finally
            {
                pending.SetResult(new[] {second,});
                await request;
            }

            view.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
        }

        [Test]
        public async Task WithUncachedCriteria_ClearsPreviousMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            var criteria = new SearchableCustomer {Name = "Anna",};
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            api.Setup(x => x.Search(It.IsAny<SearchableCustomer>())).Returns(pending.Task);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
            await view.Refresh();

            // Act
            Task request = view.Filter(criteria);

            // Assert
            try
            {
                request.IsCompleted.Should().BeFalse();
                view.Items.Should().BeEmpty();
            }
            finally
            {
                pending.SetResult(new[] {second,});
                await request;
            }

            view.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
        }

        [Test]
        public async Task WithCachedEmptyResults_ClearsPreviousMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            var criteria = new SearchableCustomer {Name = "Anna",};
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            api.SetupSequence(x => x.Search(It.IsAny<SearchableCustomer>())).ReturnsAsync(Array.Empty<GetCustomerDto>())
                .Returns(pending.Task);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.Search(criteria);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
            await view.Refresh();

            // Act
            Task request = view.Filter(criteria);

            // Assert
            try
            {
                request.IsCompleted.Should().BeFalse();
                view.Items.Should().BeEmpty();
            }
            finally
            {
                pending.SetResult(new[] {second,});
                await request;
            }

            view.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
        }

        [Test]
        public async Task MaintainsIndependentViewMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {second, first,});
            api.Setup(x => x.Search(It.Is<SearchableCustomer>(q => q.Name == "Anna"))).ReturnsAsync(new[] {second,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var left = cache.GetOrCreateView("left-1", Dispatch);
            using var right = cache.GetOrCreateView("right-1", Dispatch);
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
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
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
        public async Task WithCachedResults_DisplaysBeforeApiCompletes()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetAll()).ReturnsAsync(new[] {first, second,}).Returns(pending.Task);
            api.Setup(x => x.Search(It.IsAny<SearchableCustomer>())).ReturnsAsync(new[] {first,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetAll();
            using var view = cache.GetOrCreateView("view-1", Dispatch);
            await view.Filter(new SearchableCustomer {Name = "Zoe",});

            // Act
            Task request = view.ClearFilter();

            // Assert
            try
            {
                request.IsCompleted.Should().BeFalse();
                view.Items.Select(x => x.Id).Should().Equal(1, 2);
            }
            finally
            {
                pending.SetResult(new[] {second,});
                await request;
            }

            view.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
        }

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
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
            var criteria = new ComplexSearchableCustomer
                {Name = "Anna", Searchable = new SearchableCustomer {Id = 1,},};
            await view.Filter(criteria);

            // Act
            await view.ClearFilter();

            // Assert
            view.Items.Should().HaveCount(2);
        }
    }

    public class Mutations
    {
        [Test]
        public async Task Create_WithAscendingOrderSort_InsertsAtCorrectPositionAfterRefresh()
        {
            // Arrange
            var api = new Mock<IOrderApi>(MockBehavior.Strict);
            GetCustomerDto customer = DtoFactory.CreateGetCustomer(1, 1);
            GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, customer);
            GetOrderDto second = DtoFactory.CreateGetOrder(2, 1, customer);
            GetOrderDto created = DtoFactory.CreateGetOrder(3, 1, customer);
            first.HandInWhat = "Beta";
            second.HandInWhat = "Samsung";
            created.HandInWhat = "Alpha";
            var dto = new AddOrderDto();
            api.SetupSequence(x => x.SearchComplex(It.IsAny<ComplexSearchableOrder>()))
                .ReturnsAsync(new[] {first, second,}).ReturnsAsync(new[] {first, second, created,});
            api.Setup(x => x.AddSingle(dto)).ReturnsAsync(created);
            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);
            using var view = cache.GetOrCreateView("OrdersPage-1", Dispatch);
            var criteria = new ComplexSearchableOrder();
            await view.Filter(criteria);
            await view.Sort(nameof(GetOrderDto.HandInWhat), true);

            // Act
            await cache.AddSingle(dto);
            await view.Filter(criteria);

            // Assert
            view.Items.Select(x => x.Id).Should().Equal(3, 1, 2);
            view.Items[0].Should().BeSameAs(created);
        }

        [Test]
        public async Task Create_WithDescendingOrderSort_InsertsAtCorrectPositionAfterRefresh()
        {
            // Arrange
            var api = new Mock<IOrderApi>(MockBehavior.Strict);
            GetCustomerDto customer = DtoFactory.CreateGetCustomer(1, 1);
            GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, customer);
            GetOrderDto second = DtoFactory.CreateGetOrder(2, 1, customer);
            GetOrderDto created = DtoFactory.CreateGetOrder(3, 1, customer);
            first.HandInWhat = "Beta";
            second.HandInWhat = "Samsung";
            created.HandInWhat = "Zulu";
            var dto = new AddOrderDto();
            api.SetupSequence(x => x.SearchComplex(It.IsAny<ComplexSearchableOrder>()))
                .ReturnsAsync(new[] {first, second,}).ReturnsAsync(new[] {first, second, created,});
            api.Setup(x => x.AddSingle(dto)).ReturnsAsync(created);
            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);
            using var view = cache.GetOrCreateView("OrdersPage-1", Dispatch);
            var criteria = new ComplexSearchableOrder();
            await view.Filter(criteria);
            await view.Sort(nameof(GetOrderDto.HandInWhat), false);

            // Act
            await cache.AddSingle(dto);
            await view.Filter(criteria);

            // Assert
            view.Items.Select(x => x.Id).Should().Equal(3, 2, 1);
            view.Items[0].Should().BeSameAs(created);
        }

        [Test]
        public async Task Update_WithChangedOrderSortProperty_RepositionsAfterMutationAndRefresh()
        {
            // Arrange
            var api = new Mock<IOrderApi>(MockBehavior.Strict);
            GetCustomerDto customer = DtoFactory.CreateGetCustomer(1, 1);
            GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, customer);
            GetOrderDto second = DtoFactory.CreateGetOrder(2, 1, customer);
            GetOrderDto updated = DtoFactory.CreateGetOrder(2, 2, customer);
            first.HandInWhat = "Beta";
            second.HandInWhat = "Samsung";
            updated.HandInWhat = "Alpha";
            updated.UpdatedDateTime = second.UpdatedDateTime.AddMinutes(1);
            var dto = new UpdateOrderDto();
            api.SetupSequence(x => x.SearchComplex(It.IsAny<ComplexSearchableOrder>()))
                .ReturnsAsync(new[] {first, second,}).ReturnsAsync(new[] {first, updated,});
            api.Setup(x => x.UpdateSingle(2, dto)).ReturnsAsync(updated);
            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);
            using var view = cache.GetOrCreateView("OrdersPage-1", Dispatch);
            var criteria = new ComplexSearchableOrder();
            await view.Filter(criteria);
            await view.Sort(nameof(GetOrderDto.HandInWhat), true);

            // Act
            await cache.UpdateSingle(2, dto);
            int[] afterMutation = view.Items.Select(x => x.Id).ToArray();
            await view.Filter(criteria);

            // Assert
            afterMutation.Should().Equal(2, 1);
            view.Items.Select(x => x.Id).Should().Equal(2, 1);
            view.Items[0].Should().BeSameAs(updated);
        }

        [Test]
        public async Task Update_ReplacesDisplayedReferenceAndInvalidatesMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto updated = DtoFactory.CreateGetCustomer(1, 2);
            updated.UpdatedDateTime = first.UpdatedDateTime.AddMinutes(1);
            var dto = new UpdateCustomerDto();
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first,});
            api.Setup(x => x.UpdateSingle(1, dto)).ReturnsAsync(updated);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
            await view.Refresh();

            // Act
            await cache.UpdateSingle(1, dto);

            // Assert
            view.Items.Should().ContainSingle().Which.Should().BeSameAs(updated);
            cache.GetCached().Should().BeNull();
        }

        [Test]
        public async Task Delete_RemovesDisplayedEntityAndRetainsOtherReferences()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1);
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            api.Setup(x => x.DeleteSingle(1)).Returns(Task.CompletedTask);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("view-1", Dispatch);
            await view.Refresh();

            // Act
            await cache.DeleteSingle(1);

            // Assert
            view.Items.Should().ContainSingle().Which.Should().BeSameAs(second);
            cache.GetCached().Should().BeNull();
        }
    }


    public class GetOrCreateView
    {
        [Test]
        public async Task WithSynchronizationSubscribers_NotifiesBeforeAndAfterCollectionChanges()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {DtoFactory.CreateGetCustomer(1, 1),});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("CustomersPage-1", Dispatch);
            var observations = new List<string>();
            EventHandler before = (_, _) => observations.Add($"Before: {view.Items.Count}");
            EventHandler after = (_, _) => observations.Add($"After: {view.Items.Count}");
            view.Synchronizing += before;
            view.Synchronized += after;

            // Act
            await view.Refresh();
            view.Synchronizing -= before;
            view.Synchronized -= after;
            int count = observations.Count;
            await view.Refresh();

            // Assert
            observations.Should().ContainInOrder("Before: 0", "After: 1");
            observations.Should().HaveCount(count);
        }

        [Test]
        public void WithSameIdentifier_ReturnsSameView()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var first = cache.GetOrCreateView("CustomersPage-1", Dispatch);

            // Act
            var second = cache.GetOrCreateView("CustomersPage-1", Dispatch);

            // Assert
            second.Should().BeSameAs(first);
        }

        [Test]
        public void WithDifferentIdentifiers_ReturnsIndependentViews()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var first = cache.GetOrCreateView("CustomersPage-1", Dispatch);

            // Act
            using var second = cache.GetOrCreateView("CustomersPage-2", Dispatch);

            // Assert
            second.Should().NotBeSameAs(first);
            second.Items.Should().NotBeSameAs(first.Items);
        }

        [Test]
        public async Task WithExistingView_RetainsCollectionFilterAndSort()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Zoe");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Anna");
            api.Setup(x => x.Search(It.Is<SearchableCustomer>(q => q.Name == "A")))
                .ReturnsAsync(new[] {first, second,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var view = cache.GetOrCreateView("CustomersPage-1", Dispatch);
            await view.Filter(new SearchableCustomer {Name = "A",});
            await view.Sort(nameof(GetCustomerDto.Name));
            var items = view.Items;

            // Act
            var reused = cache.GetOrCreateView("CustomersPage-1", Dispatch);

            // Assert
            reused.Items.Should().BeSameAs(items);
            reused.Items.Select(x => x.Id).Should().Equal(2, 1);
            api.Verify(x => x.Search(It.IsAny<SearchableCustomer>()), Times.Once);
            await reused.Refresh();
            reused.Items.Select(x => x.Id).Should().Equal(2, 1);
            api.Verify(x => x.Search(It.Is<SearchableCustomer>(q => q.Name == "A")), Times.Exactly(2));
        }

        [Test]
        public void AfterDisposal_CreatesNewView()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var first = cache.GetOrCreateView("CustomersPage-1", Dispatch);
            first.Dispose();

            // Act
            using var second = cache.GetOrCreateView("CustomersPage-1", Dispatch);
            first.Dispose();

            // Assert
            second.Should().NotBeSameAs(first);
            cache.GetOrCreateView("CustomersPage-1", Dispatch).Should().BeSameAs(second);
        }

        [Test]
        public async Task WithConcurrentRequests_ReturnsSameView()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var requests = Enumerable.Range(0, 8).Select(async _ =>
            {
                await start.Task;
                return cache.GetOrCreateView("CustomersPage-1", Dispatch);
            }).ToArray();

            // Act
            start.SetResult();
            var views = await Task.WhenAll(requests);

            // Assert
            using var first = views[0];
            views.Should().OnlyContain(view => ReferenceEquals(view, first));
        }

        [Test]
        public async Task WithExistingView_RetainsOriginalDispatcher()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            api.Setup(x => x.GetAll()).ReturnsAsync(Array.Empty<GetCustomerDto>());
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            int dispatches = 0;
            using var first = cache.GetOrCreateView("CustomersPage-1", action =>
            {
                dispatches++;
                return Dispatch(action);
            });

            // Act
            var reused = cache.GetOrCreateView("CustomersPage-1",
                _ => throw new Exception("Replacement dispatcher must not be used"));
            await reused.Refresh();

            // Assert
            dispatches.Should().BeGreaterThan(0);
        }

        [Test]
        public async Task WithMultipleRegisteredViews_MutationSynchronizesBoth()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto updated = DtoFactory.CreateGetCustomer(1, 2);
            updated.UpdatedDateTime = first.UpdatedDateTime.AddMinutes(1);
            var dto = new UpdateCustomerDto();
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first,});
            api.Setup(x => x.UpdateSingle(1, dto)).ReturnsAsync(updated);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            using var left = cache.GetOrCreateView("CustomersPage-1", Dispatch);
            using var right = cache.GetOrCreateView("OrderDetailsPage-1", Dispatch);
            await left.Refresh();
            await right.Refresh();

            // Act
            await cache.UpdateSingle(1, dto);

            // Assert
            left.Items.Should().ContainSingle().Which.Should().BeSameAs(updated);
            right.Items.Should().ContainSingle().Which.Should().BeSameAs(updated);
        }
    }

    private static Task Dispatch(Action action)
    {
        action();
        return Task.CompletedTask;
    }
}
