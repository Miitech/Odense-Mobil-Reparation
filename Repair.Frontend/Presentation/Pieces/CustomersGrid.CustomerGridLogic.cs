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

internal sealed partial class CustomersGrid
{
    internal sealed partial class CustomersGridLogic : BaseLogic<CustomersGridViewModel>
    {
        private readonly ICustomerApi customerApi;
        private readonly Debouncer debouncer;
        private readonly IUiDispatcher uiDispatcher;
        private readonly ILogger<CustomersGridLogic> logger;

        public CustomersGridLogic(CustomersGridViewModel viewModel) : base(viewModel)
        {
            customerApi = ViewModel.Arguments.CustomerApi;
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
            await debouncer.Run(SearchCustomers, delayed: true);
        }

        public void CancelPendingRefresh() => debouncer.Cancel();

        public Task RefreshCustomers() => debouncer.Run(SearchCustomers, delayed: false);

        private async Task SearchCustomers(CancellationToken cancellationToken)
        {
            try
            {
                ComplexSearchableCustomer searchable = CreateSearchableCustomer();

                List<GetCustomerDto> customers = (await customerApi.SearchComplex(searchable)).ToList();
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                await ApplySearchResults(customers, cancellationToken);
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

        private Task ApplySearchResults(List<GetCustomerDto> customers, CancellationToken cancellationToken)
        {
            logger.LogInformation("Customer search returned {CustomerCount} customers. Fuzzy search: {UseFuzzySearch}",
                customers.Count, ViewModel.UseFuzzySearch);

            return uiDispatcher.Enqueue(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                UpdateCustomersCollection(customers);
            });
        }

        private void UpdateCustomersCollection(List<GetCustomerDto> customers)
        {
            logger.LogDebug("Updating Customers collection. Existing count: {ExistingCount}",
                ViewModel.Customers.Count);

            customers = ViewModel.DataGrid.ApplyCurrentSort(customers).ToList();
            ViewModel.DataGrid.UpdateSelectionSafely(() =>
            {
                ViewModel.Customers.SynchronizeItems(customers);
                ViewModel.RestoreCustomerSelection();
            });

            logger.LogDebug("Customers collection updated. New count: {NewCount}", ViewModel.Customers.Count);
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
