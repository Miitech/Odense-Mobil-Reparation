using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Repair.Models.Api;
using Repair.Models.Dto.Add;
using Repair.Models.Dto.Get;
using Repair.Models.Dto.Update;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;
using Repair.Services;
using Repair.Services.Caching;
using Repair.Tests.Shared.Factory;

namespace Repair.Tests.CacheTests;

public class EntityCacheTests
{
    public class GetSingle
    {
        [Test]
        public async Task WithOlderRequestCompletingLast_RetainsNewerResponse()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(1, 2);

            second.UpdatedDateTime = first.UpdatedDateTime;

            var pending = new TaskCompletionSource<GetCustomerDto>(TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetSingle(1)).Returns(pending.Task).ReturnsAsync(second);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var older = cache.GetSingle(1);

            // Act
            await cache.GetSingle(1);
            pending.SetResult(first);
            GetCustomerDto result = await older;

            // Assert
            result.Should().BeSameAs(second);
        }

        [Test]
        public async Task WithNewerTimestampFromOlderRequest_AcceptsNewerTimestamp()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(1, 2);
            first.UpdatedDateTime = new DateTime(2026, 12, 1, 12, 0, 0);
            second.UpdatedDateTime = first.UpdatedDateTime.AddMinutes(-1);

            var pending = new TaskCompletionSource<GetCustomerDto>(TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetSingle(1)).Returns(pending.Task).ReturnsAsync(second);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var older = cache.GetSingle(1);

            // Act
            await cache.GetSingle(1);
            pending.SetResult(first);
            GetCustomerDto result = await older;

            // Assert
            result.Should().BeSameAs(first);
        }

        [Test]
        public async Task WithOlderTimestampFromNewerRequest_RetainsNewerTimestamp()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(1, 2);
            first.UpdatedDateTime = new DateTime(2026, 12, 1, 12, 0, 0);
            second.UpdatedDateTime = first.UpdatedDateTime.AddMinutes(-1);

            var pending = new TaskCompletionSource<GetCustomerDto>(TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetSingle(1)).Returns(pending.Task).ReturnsAsync(second);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var older = cache.GetSingle(1);

            // Act
            pending.SetResult(first);
            await older;
            GetCustomerDto result = await cache.GetSingle(1);

            // Assert
            result.Should().BeSameAs(first);
        }

        [Test]
        public async Task WithUnchangedVersion_AdvancesRequestSequence()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto stale = DtoFactory.CreateGetCustomer(1, 2);
            GetCustomerDto unchanged = DtoFactory.CreateGetCustomer(1, 1);
            stale.UpdatedDateTime = first.UpdatedDateTime;
            unchanged.UpdatedDateTime = first.UpdatedDateTime;

            var pending = new TaskCompletionSource<GetCustomerDto>(TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).Returns(pending.Task).ReturnsAsync(unchanged);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetSingle(1);
            var older = cache.GetSingle(1);

            // Act
            await cache.GetSingle(1);
            pending.SetResult(stale);
            GetCustomerDto result = await older;

            // Assert
            result.Should().BeSameAs(first);
        }

        [Test]
        public async Task WithNewerNestedCustomer_AcceptsOlderRequest()
        {
            // Arrange
            var api = new Mock<IOrderApi>(MockBehavior.Strict);
            GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 1));
            GetOrderDto second = DtoFactory.CreateGetOrder(1, 2, DtoFactory.CreateGetCustomer(2, 2));
            second.UpdatedDateTime = first.UpdatedDateTime;
            first.Customer.UpdatedDateTime = new DateTime(2026, 12, 1);
            second.Customer.UpdatedDateTime = first.Customer.UpdatedDateTime.AddMinutes(-1);

            var pending = new TaskCompletionSource<GetOrderDto>(TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetSingle(1)).Returns(pending.Task).ReturnsAsync(second);
            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);
            var older = cache.GetSingle(1);

            // Act
            await cache.GetSingle(1);
            pending.SetResult(first);
            GetOrderDto result = await older;

            // Assert
            result.Should().BeSameAs(first);
        }

        [Test]
        public async Task WithNewerOrder_PrioritizesOrderTimestamp()
        {
            // Arrange
            var api = new Mock<IOrderApi>(MockBehavior.Strict);
            GetOrderDto first = DtoFactory.CreateGetOrder(1, 1, DtoFactory.CreateGetCustomer(2, 1));
            GetOrderDto second = DtoFactory.CreateGetOrder(1, 2, DtoFactory.CreateGetCustomer(2, 2));
            first.UpdatedDateTime = new DateTime(2026, 12, 1);
            second.UpdatedDateTime = first.UpdatedDateTime.AddMinutes(-1);
            second.Customer.UpdatedDateTime = new DateTime(2026, 12, 1);
            first.Customer.UpdatedDateTime = second.Customer.UpdatedDateTime.AddMinutes(-1);

            var pending = new TaskCompletionSource<GetOrderDto>(TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetSingle(1)).Returns(pending.Task).ReturnsAsync(second);
            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);
            var older = cache.GetSingle(1);

            // Act
            await cache.GetSingle(1);
            pending.SetResult(first);
            GetOrderDto result = await older;

            // Assert
            result.Should().BeSameAs(first);
        }

        [Test]
        public async Task WithUnchangedVersion_RetainsReference()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(1, 1);
            second.UpdatedDateTime = first.UpdatedDateTime;

            api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);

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
            second.UpdatedDateTime = first.UpdatedDateTime;

            api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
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
            second.UpdatedDateTime = first.UpdatedDateTime;
            second.Customer.UpdatedDateTime = first.Customer.UpdatedDateTime;

            api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);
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
            second.UpdatedDateTime = first.UpdatedDateTime;
            second.Customer.UpdatedDateTime = first.Customer.UpdatedDateTime;

            api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(second);
            var cache = new OrderCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<OrderCache>.Instance);
            await cache.GetSingle(1);

            // Act
            GetOrderDto result = await cache.GetSingle(1);

            // Assert
            result.Should().BeSameAs(first);
        }
    }

    public class GetAll
    {
        [Test]
        public async Task WithNewerFailedRequest_AcceptsOlderSuccessfulResponse()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetAll()).Returns(pending.Task)
                .ThrowsAsync(new Exception("Simulated API retrieval failure"));
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var older = cache.GetAll();

            // Act
            Func<Task> failed = async () => await cache.GetAll();
            await failed.Should().ThrowExactlyAsync<Exception>();
            pending.SetResult(new[] {first,});
            await older;

            // Assert
            cache.GetCached().Should().ContainSingle().Which.Should().BeSameAs(first);
        }

        [Test]
        public async Task WithOlderResponseCompletingLast_RetainsNewerMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1);

            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetAll()).Returns(pending.Task).ReturnsAsync(new[] {second,});
            GetCustomerDto unchanged = DtoFactory.CreateGetCustomer(1, 1);
            unchanged.UpdatedDateTime = first.UpdatedDateTime;
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(unchanged);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var older = cache.GetAll();

            // Act
            await cache.GetAll();
            pending.SetResult(new[] {first,});
            var result = await older;
            GetCustomerDto retained = await cache.GetSingle(1);

            // Assert
            result.Should().ContainSingle().Which.Should().BeSameAs(second);
            cache.GetCached().Should().ContainSingle().Which.Should().BeSameAs(second);
            retained.Should().BeSameAs(first);
        }
    }

    public class Search
    {
        [Test]
        public async Task WithDifferentCriteriaCompletingOutOfOrder_RetainsIndependentMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            var anna = new SearchableCustomer {Name = "Anna",};
            var peter = new SearchableCustomer {Name = "Peter",};
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1, "Anna");
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1, "Peter");
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.Setup(x => x.Search(anna)).Returns(pending.Task);
            api.Setup(x => x.Search(peter)).ReturnsAsync(new[] {second,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var older = cache.Search(anna);

            // Act
            await cache.Search(peter);
            pending.SetResult(new[] {first,});
            await older;

            // Assert
            cache.GetCached(anna).Should().ContainSingle().Which.Should().BeSameAs(first);
            cache.GetCached(peter).Should().ContainSingle().Which.Should().BeSameAs(second);
        }

        [Test]
        public async Task WithOlderResponseCompletingLast_RetainsNewerMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1);
            var criteria = new SearchableCustomer();
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.Search(criteria)).Returns(pending.Task).ReturnsAsync(new[] {second,});
            GetCustomerDto unchanged = DtoFactory.CreateGetCustomer(1, 1);
            unchanged.UpdatedDateTime = first.UpdatedDateTime;
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(unchanged);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var older = cache.Search(criteria);

            // Act
            await cache.Search(criteria);
            pending.SetResult(new[] {first,});
            var result = await older;
            GetCustomerDto retained = await cache.GetSingle(1);

            // Assert
            result.Should().ContainSingle().Which.Should().BeSameAs(second);
            cache.GetCached(criteria).Should().ContainSingle().Which.Should().BeSameAs(second);
            retained.Should().BeSameAs(first);
        }

        [Test]
        public async Task WithMissingEntity_RetainsCanonicalReference()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto unchanged = DtoFactory.CreateGetCustomer(1, 1);
            unchanged.UpdatedDateTime = first.UpdatedDateTime;
            var searchable = new SearchableCustomer();
            api.SetupSequence(x => x.GetSingle(1)).ReturnsAsync(first).ReturnsAsync(unchanged);
            api.Setup(x => x.Search(searchable)).ReturnsAsync(Array.Empty<GetCustomerDto>());
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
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
            api.SetupSequence(x => x.Search(criteria)).ReturnsAsync(new[] {first,}).ReturnsAsync(new[] {second,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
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
        public async Task WithOlderResponseCompletingLast_RetainsNewerMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1);
            var criteria = new ComplexSearchableCustomer();
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.SearchComplex(criteria)).Returns(pending.Task).ReturnsAsync(new[] {second,});
            GetCustomerDto unchanged = DtoFactory.CreateGetCustomer(1, 1);
            unchanged.UpdatedDateTime = first.UpdatedDateTime;
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(unchanged);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var older = cache.SearchComplex(criteria);

            // Act
            await cache.SearchComplex(criteria);
            pending.SetResult(new[] {first,});
            var result = await older;
            GetCustomerDto retained = await cache.GetSingle(1);

            // Assert
            result.Should().ContainSingle().Which.Should().BeSameAs(second);
            cache.GetCached(criteria).Should().ContainSingle().Which.Should().BeSameAs(second);
            retained.Should().BeSameAs(first);
        }

        [Test]
        public async Task AfterGetAll_ReusesCanonicalReferencesInResultOrder()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1);
            GetCustomerDto unchangedFirst = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto unchangedSecond = DtoFactory.CreateGetCustomer(2, 1);
            unchangedFirst.UpdatedDateTime = first.UpdatedDateTime;
            unchangedSecond.UpdatedDateTime = second.UpdatedDateTime;
            var searchable = new ComplexSearchableCustomer();
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            api.Setup(x => x.SearchComplex(searchable)).ReturnsAsync(new[]
            {
                unchangedSecond, unchangedFirst,
            });
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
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
        public void WithUnknownId_ReturnsNull()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);

            // Act
            GetCustomerDto? result = cache.GetCached(1);

            // Assert
            result.Should().BeNull();
        }

        [Test]
        public async Task WithKnownId_ReturnsCanonicalInstance()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto customer = DtoFactory.CreateGetCustomer(1, 1);
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {customer,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetAll();

            // Act
            GetCustomerDto? result = cache.GetCached(1);

            // Assert
            result.Should().BeSameAs(customer);
        }

        [Test]
        public async Task AfterDeletion_ReturnsNull()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(DtoFactory.CreateGetCustomer(1, 1));
            api.Setup(x => x.DeleteSingle(1)).Returns(Task.CompletedTask);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetSingle(1);
            await cache.DeleteSingle(1);

            // Act
            GetCustomerDto? result = cache.GetCached(1);

            // Assert
            result.Should().BeNull();
        }

        [Test]
        public void WithoutPreviousQueries_ReturnsNull()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);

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
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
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
            updated.UpdatedDateTime = first.UpdatedDateTime.AddMinutes(1);
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {second, first,});
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(updated);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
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
            var anna = new SearchableCustomer {Name = "Anna",};
            var peter = new SearchableCustomer {Name = "Peter",};
            api.Setup(x => x.Search(anna)).ReturnsAsync(new[] {first,});
            api.Setup(x => x.Search(peter)).ReturnsAsync(new[] {second,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.Search(anna);
            await cache.Search(peter);

            // Act
            var firstResult = cache.GetCached(new SearchableCustomer {Name = "Anna",});
            var secondResult = cache.GetCached(new SearchableCustomer {Name = "Peter",});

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
            var criteria = new ComplexSearchableCustomer
                {Name = "Anna", Searchable = new SearchableCustomer {Id = 1,},};
            api.Setup(x =>
                    x.SearchComplex(It.Is<ComplexSearchableCustomer>(q => q.Name == "Anna" && q.Searchable.Id == 1)))
                .ReturnsAsync(new[] {first,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.SearchComplex(criteria);
            criteria.Name = "Peter";
            criteria.Searchable.Id = 2;

            // Act
            var result = cache.GetCached(new ComplexSearchableCustomer
                {Name = "Anna", Searchable = new SearchableCustomer {Id = 1,},});
            var changed = cache.GetCached(criteria);

            // Assert
            result.Should().ContainSingle().Which.Should().BeSameAs(first);
            changed.Should().BeNull();
        }
    }

    public class AddSingle
    {
        [Test]
        public async Task InvalidatesAllQueryMembershipAndStoresCanonicalEntity()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            var dto = new AddCustomerDto();
            GetCustomerDto created = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto unchanged = DtoFactory.CreateGetCustomer(1, 1);
            unchanged.UpdatedDateTime = created.UpdatedDateTime;
            api.Setup(x => x.GetAll()).ReturnsAsync(Array.Empty<GetCustomerDto>());
            api.Setup(x => x.Search(It.IsAny<SearchableCustomer>())).ReturnsAsync(Array.Empty<GetCustomerDto>());
            api.Setup(x => x.SearchComplex(It.IsAny<ComplexSearchableCustomer>()))
                .ReturnsAsync(Array.Empty<GetCustomerDto>());
            api.Setup(x => x.AddSingle(dto)).ReturnsAsync(created);
            api.Setup(x => x.GetSingle(1)).ReturnsAsync(unchanged);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetAll();
            await cache.Search(new SearchableCustomer());
            await cache.SearchComplex(new ComplexSearchableCustomer());

            // Act
            GetCustomerDto result = await cache.AddSingle(dto);

            // Assert
            result.Should().BeSameAs(created);
            cache.GetCached().Should().BeNull();
            cache.GetCached(new SearchableCustomer()).Should().BeNull();
            cache.GetCached(new ComplexSearchableCustomer()).Should().BeNull();
            (await cache.GetSingle(1)).Should().BeSameAs(created);
        }
    }

    public class AddMultiple
    {
        [Test]
        public async Task StoresAllReturnedEntities()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            AddCustomerDto[] dtos = [new(), new(),];
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            GetCustomerDto second = DtoFactory.CreateGetCustomer(2, 1);
            api.Setup(x => x.AddMultiple(dtos)).ReturnsAsync(new[] {first, second,});
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first, second,});
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetAll();

            // Act
            var result = (await cache.AddMultiple(dtos)).ToArray();

            // Assert
            result[0].Should().BeSameAs(first);
            result[1].Should().BeSameAs(second);
            cache.GetCached().Should().BeNull();
        }
    }

    public class UpdateSingle
    {
        [Test]
        public async Task FailedMutation_RetainsMembership()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto first = DtoFactory.CreateGetCustomer(1, 1);
            var dto = new UpdateCustomerDto();
            api.Setup(x => x.GetAll()).ReturnsAsync(new[] {first,});
            api.Setup(x => x.UpdateSingle(1, dto)).ThrowsAsync(new Exception("Simulated API update failure"));
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            await cache.GetAll();

            // Act
            Func<Task> update = () => cache.UpdateSingle(1, dto);

            // Assert
            await update.Should().ThrowExactlyAsync<Exception>();
            cache.GetCached().Should().ContainSingle().Which.Should().BeSameAs(first);
        }
    }

    public class DeleteSingle
    {
        [Test]
        public async Task PendingQuery_RetriesAfterDeletion()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto deleted = DtoFactory.CreateGetCustomer(1, 1);
            var pending =
                new TaskCompletionSource<IEnumerable<GetCustomerDto>>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetAll()).Returns(pending.Task).ReturnsAsync(Array.Empty<GetCustomerDto>());
            api.Setup(x => x.DeleteSingle(1)).Returns(Task.CompletedTask);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var request = cache.GetAll();

            // Act
            await cache.DeleteSingle(1);
            pending.SetResult(new[] {deleted,});
            var result = await request;

            // Assert
            result.Should().BeEmpty();
            cache.GetCached().Should().NotBeNull().And.BeEmpty();
            api.Verify(x => x.GetAll(), Times.Exactly(2));
        }

        [Test]
        public async Task PendingSingleRead_RetriesAfterDeletion()
        {
            // Arrange
            var api = new Mock<ICustomerApi>(MockBehavior.Strict);
            GetCustomerDto deleted = DtoFactory.CreateGetCustomer(1, 1);
            var pending = new TaskCompletionSource<GetCustomerDto>(TaskCreationOptions.RunContinuationsAsynchronously);
            api.SetupSequence(x => x.GetSingle(1)).Returns(pending.Task)
                .ThrowsAsync(new Exception("Requested entity no longer exists"));
            api.Setup(x => x.DeleteSingle(1)).Returns(Task.CompletedTask);
            var cache = new CustomerCache(api.Object, new NotificationService(NullLogger<NotificationService>.Instance),
                NullLogger<CustomerCache>.Instance);
            var request = cache.GetSingle(1);

            // Act
            await cache.DeleteSingle(1);
            pending.SetResult(deleted);
            Func<Task> complete = () => request;

            // Assert
            await complete.Should().ThrowExactlyAsync<Exception>();
            api.Verify(x => x.GetSingle(1), Times.Exactly(2));
        }
    }
}
