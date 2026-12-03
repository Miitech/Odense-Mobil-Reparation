using CommunityToolkit.WinUI.UI.Controls;
using Repair.Frontend.Abstraction;
using Repair.Frontend.Presentation.Core;
using Repair.Frontend.Presentation.Factory;
using Repair.Frontend.Presentation.Pages;
using Repair.Frontend.Services;
using Repair.Models.Dto.Get;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;
using Repair.Models.Services.Caching;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class OrdersGrid
{
    internal sealed class OrdersGridLogic : BaseLogic<OrdersGridViewModel>
    {
        private readonly Debouncer debouncer;
        private readonly ILogger<OrdersGridLogic> logger;
        private readonly IOrderCache orderCache;
        private readonly IUiDispatcher uiDispatcher;
        private bool ownsSelectionUpdate;

        public OrdersGridLogic(OrdersGridViewModel viewModel) : base(viewModel)
        {
            orderCache = ViewModel.Arguments.OrderCache;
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
            await debouncer.Run(SearchOrders, true);
        }

        public void Activate()
        {
            if (ViewModel.CacheView is not null)
            {
                return;
            }

            var view = orderCache.GetOrCreateView(ViewModel.Arguments.ViewIdentifier, uiDispatcher.Enqueue);
            ViewModel.CacheView = view;
            view.Synchronizing += CacheSynchronizing;
            view.Synchronized += CacheSynchronized;
            ViewModel.DataGrid.UpdateSelectionSafely(() =>
            {
                ViewModel.DataGrid.ItemsSource = ViewModel.CacheView.Items;
                ViewModel.RestoreOrderSelection();
            });
            _ = RestoreSortAndRefresh();
        }

        public void Deactivate()
        {
            debouncer.Cancel();
            if (ViewModel.CacheView is { } view)
            {
                view.Synchronizing -= CacheSynchronizing;
                view.Synchronized -= CacheSynchronized;
            }

            ViewModel.CacheView = null;
            if (ViewModel.Arguments.ViewIdentifier != $"{nameof(OrdersPage)}-1")
            {
                ViewModel.DataGrid.UpdateSelectionSafely(() => ViewModel.DataGrid.ItemsSource = null);
            }
        }

        private void CacheSynchronizing(object? sender, EventArgs e)
        {
            ownsSelectionUpdate = ViewModel.DataGrid.BeginSelectionUpdate();
            ViewModel.DataGrid.SelectedItem = null;
        }

        private void CacheSynchronized(object? sender, EventArgs e)
        {
            try
            {
                ViewModel.RestoreOrderSelection();
            }
            finally
            {
                if (ownsSelectionUpdate)
                {
                    ViewModel.DataGrid.EndSelectionUpdate();
                    ownsSelectionUpdate = false;
                }
            }
        }

        private async Task RestoreSortAndRefresh()
        {
            DataGridColumn? column = ViewModel.DataGrid.Columns.FirstOrDefault(x => x.SortDirection is not null);
            await ApplySort(column?.Tag as string, column?.SortDirection == DataGridSortDirection.Ascending);
            await RefreshOrders();
        }

        public async void SortOrders(string? propertyPath, bool? ascending)
        {
            await ApplySort(propertyPath, ascending);
        }

        private async Task ApplySort(string? propertyPath, bool? ascending)
        {
            try
            {
                if (ViewModel.CacheView is { } view)
                {
                    await view.Sort(propertyPath, ascending);
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Exception caught during sorting of Orders");
            }
        }

        public Task RefreshOrders()
        {
            return debouncer.Run(SearchOrders, false);
        }

        private async Task SearchOrders(CancellationToken cancellationToken)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (ViewModel.CacheView is { } view)
                {
                    await view.Filter(CreateSearchableOrder());
                }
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

        internal void OrderSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ViewModel.DataGrid.IsUpdatingSelection())
            {
                return;
            }

            ViewModel.SelectedOrder = ViewModel.DataGrid.SelectedItem as GetOrderDto;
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
