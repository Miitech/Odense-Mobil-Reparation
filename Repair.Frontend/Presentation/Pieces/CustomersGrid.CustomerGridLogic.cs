using CommunityToolkit.WinUI.UI.Controls;
using Repair.Frontend.Abstraction;
using Repair.Frontend.Presentation.Core;
using Repair.Frontend.Presentation.Factory;
using Repair.Frontend.Presentation.Pages;
using Repair.Frontend.Services;
using Repair.Models.Dto.Get;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Services.Caching;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class CustomersGrid
{
    internal sealed class CustomersGridLogic : BaseLogic<CustomersGridViewModel>
    {
        private readonly ICustomerCache customerCache;
        private readonly Debouncer debouncer;
        private readonly ILogger<CustomersGridLogic> logger;
        private readonly IUiDispatcher uiDispatcher;
        private bool ownsSelectionUpdate;

        public CustomersGridLogic(CustomersGridViewModel viewModel) : base(viewModel)
        {
            customerCache = ViewModel.Arguments.CustomerCache;
            uiDispatcher = ViewModel.Arguments.UiDispatcher;
            logger = ViewModel.Arguments.LoggerFactory.CreateLogger<CustomersGridLogic>();

            debouncer = new Debouncer(ViewModel.Arguments.DebounceDelayMilliseconds);
            ViewModel.SearchChanged += SearchChanged;
            ViewModel.SearchTextChanged += SearchTextChanged;
        }

        private async void SearchChanged(object? sender, EventArgs e)
        {
            await RefreshCustomers();
        }

        private async void SearchTextChanged(object? sender, EventArgs e)
        {
            await debouncer.Run(SearchCustomers, true);
        }

        public void Activate()
        {
            if (ViewModel.CacheView is not null)
            {
                return;
            }

            var view = customerCache.GetOrCreateView(ViewModel.Arguments.ViewIdentifier, uiDispatcher.Enqueue);
            ViewModel.CacheView = view;
            view.Synchronizing += CacheSynchronizing;
            view.Synchronized += CacheSynchronized;
            ViewModel.DataGrid.UpdateSelectionSafely(() =>
            {
                ViewModel.DataGrid.ItemsSource = ViewModel.CacheView.Items;
                ViewModel.RestoreCustomerSelection();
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
            if (ViewModel.Arguments.ViewIdentifier != $"{nameof(CustomersPage)}-1")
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
                ViewModel.RestoreCustomerSelection();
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
            await RefreshCustomers();
        }

        public async void SortCustomers(string? propertyPath, bool? ascending)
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
                logger.LogError(exception, "Exception caught during sorting of Customers");
            }
        }

        public Task RefreshCustomers()
        {
            return debouncer.Run(SearchCustomers, false);
        }

        private async Task SearchCustomers(CancellationToken cancellationToken)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (ViewModel.CacheView is { } view)
                {
                    await view.Filter(CreateSearchableCustomer());
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Exception caught during refresh of Customers");
            }
        }

        internal void CustomerSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ViewModel.DataGrid.IsUpdatingSelection())
            {
                return;
            }

            ViewModel.SelectedCustomer = ViewModel.DataGrid.SelectedItem as GetCustomerDto;
        }

        private ComplexSearchableCustomer CreateSearchableCustomer()
        {
            var complex = new ComplexSearchableCustomer();

            if (ViewModel.UseFuzzySearch)
            {
                complex.Name = ViewModel.CustomerEditor.ViewModel.Name;
                complex.Phone = ViewModel.CustomerEditor.ViewModel.Phone;
                complex.Email = ViewModel.CustomerEditor.ViewModel.Email;
            }
            else
            {
                complex.Searchable.Name = ViewModel.CustomerEditor.ViewModel.Name;
                complex.Searchable.Phone = ViewModel.CustomerEditor.ViewModel.Phone;
                complex.Searchable.Email = ViewModel.CustomerEditor.ViewModel.Email;
            }

            return complex;
        }
    }
}
