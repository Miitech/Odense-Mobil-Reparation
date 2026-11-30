using Repair.Frontend.Services;
using Repair.Models.Dto.Get;
using Repair.Models.Api;
using Repair.Frontend.Abstraction;
using Repair.Frontend.Extensions;
using Repair.Frontend.Presentation.Core;
using Repair.Frontend.Presentation.Factory;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;
using Repair.Models.Extensions;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class OrdersGrid
{
    internal sealed partial class OrdersGridLogic : BaseLogic<OrdersGridViewModel>
    {
        private readonly IOrderApi orderApi;
        private readonly Debouncer debouncer;
        private readonly IUiDispatcher uiDispatcher;
        private readonly ILogger<OrdersGridLogic> logger;

        public OrdersGridLogic(OrdersGridViewModel viewModel) : base(viewModel)
        {
            orderApi = ViewModel.Arguments.OrderApi;
            uiDispatcher = ViewModel.Arguments.UiDispatcher;
            logger = ViewModel.Arguments.LoggerFactory.CreateLogger<OrdersGridLogic>();

            debouncer = new Debouncer(ViewModel.Arguments.DebounceDelayMilliseconds);
            ViewModel.SearchChanged += SearchChanged;
            ViewModel.SearchTextChanged += SearchTextChanged;
        }

        internal async void SearchChanged(object? sender, EventArgs e)
        {
            await RefreshOrders();
        }

        private async void SearchTextChanged(object? sender, EventArgs e)
        {
            await debouncer.Run(SearchOrders, delayed: true);
        }

        public void CancelPendingRefresh() => debouncer.Cancel();

        public Task RefreshOrders() => debouncer.Run(SearchOrders, delayed: false);

        private async Task SearchOrders(CancellationToken cancellationToken)
        {
            try
            {
                ComplexSearchableOrder searchable = CreateSearchableOrder();

                List<GetOrderDto> orders = (await orderApi.SearchComplex(searchable)).ToList();
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                await ApplySearchResults(orders, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Exception caught during refresh of Orders");
            }
        }

        private Task ApplySearchResults(List<GetOrderDto> orders, CancellationToken cancellationToken)
        {
            logger.LogInformation(
                "Order search returned {OrderCount} orders. CustomerId filter: {CustomerId}, Fuzzy search: {UseFuzzySearch}",
                orders.Count, ViewModel.CustomerId, ViewModel.UseFuzzySearch);

            return uiDispatcher.Enqueue(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                UpdateOrdersCollection(orders);
            });
        }

        private void UpdateOrdersCollection(List<GetOrderDto> orders)
        {
            logger.LogDebug("Updating Orders collection. Existing count: {ExistingCount}", ViewModel.Orders.Count);

            int? selectedId = (ViewModel.DataGrid.SelectedItem as GetOrderDto)?.Id;
            orders = ViewModel.DataGrid.ApplyCurrentSort(orders).ToList();

            ViewModel.DataGrid.UpdateSelectionSafely(() =>
            {
                ViewModel.Orders.SynchronizeItems(orders, HaveSameCustomerVersion);

                ViewModel.DataGrid.SelectedItem = selectedId.HasValue
                    ? ViewModel.Orders.FirstOrDefault(x => x.Id == selectedId.Value)
                    : null;
            });

            logger.LogDebug("Orders collection updated. New count: {NewCount}", ViewModel.Orders.Count);
        }

        private bool HaveSameCustomerVersion(GetOrderDto current, GetOrderDto incoming)
        {
            return current.Customer.HasSameVersion(incoming.Customer);
        }

        private ComplexSearchableOrder CreateSearchableOrder()
        {
            var complex = new ComplexSearchableOrder
            {
                Searchable = new SearchableOrder
                {
                    CustomerId = ViewModel.CustomerId,
                },
                UseFuzzy = ViewModel.UseFuzzySearch,
                CustomerName = ViewModel.CustomerNameSearchText,
                IsOrderComplete = ViewModel.IsOrderComplete,
            };

            if (ViewModel.UseFuzzySearch)
            {
                complex.HandInWhat = ViewModel.HandInWhatSearchText;
                complex.RepairWhat = ViewModel.RepairWhatSearchText;
                complex.BorrowedDevice = ViewModel.BorrowedDeviceSearchText;
            }
            else
            {
                complex.Searchable.HandInWhat = ViewModel.HandInWhatSearchText;
                complex.Searchable.RepairWhat = ViewModel.RepairWhatSearchText;
                complex.Searchable.BorrowedDevice = ViewModel.BorrowedDeviceSearchText;
            }

            AddDateTimeFilters(complex);

            return complex;
        }

        private void AddDateTimeFilters(ComplexSearchableOrder complex)
        {
            if (ViewModel.UseHandInFromFilter)
            {
                complex.HandInFrom = ViewModel.HandInFromDateTimePicker.ViewModel.SelectedDateTime;
            }

            if (ViewModel.UseHandInToFilter)
            {
                complex.HandInTo = ViewModel.HandInToDateTimePicker.ViewModel.SelectedDateTime;
            }

            if (ViewModel.UseReturnedFromFilter)
            {
                complex.ReturnedFrom = ViewModel.ReturnedFromDateTimePicker.ViewModel.SelectedDateTime;
            }

            if (ViewModel.UseReturnedToFilter)
            {
                complex.ReturnedTo = ViewModel.ReturnedToDateTimePicker.ViewModel.SelectedDateTime;
            }
        }

        public void IsOrderCompleteSelectionChanged(object? sender, EventArgs e)
        {
            ViewModel.IsOrderComplete = ViewModel.IsOrderCompleteOptionBar.ViewModel.SelectedValue;
        }
    }
}
