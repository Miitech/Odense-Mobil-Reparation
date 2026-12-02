using Repair.Frontend.Settings;
using Repair.Models.Services.Caching;
using Microsoft.UI.Dispatching;
using Repair.Frontend.Abstraction;
using Repair.Frontend.Presentation.Factory;
using Repair.Models.Entity.Searchable;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class CustomersGrid : Border, INavigationRefreshable
{
    internal CustomersGridViewModel ViewModel => (CustomersGridViewModel) DataContext;

    public CustomersGrid(CustomersGridArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        this.ConfigurePieceBorder();

        DataContext = new CustomersGridViewModel(arguments);

        Logic = new CustomersGridLogic(ViewModel);
        var ui = new CustomersGridUi(Logic, ViewModel);

        Child = ui.CreateContentGrid();
        Loaded += (_, _) => Logic.Activate();
        Unloaded += (_, _) => Logic.Deactivate();
    }

    private CustomersGridLogic Logic { get; set; }

    internal record CustomersGridArguments(
        ICustomerCache CustomerCache,
        IUiDispatcher UiDispatcher,
        ILoggerFactory LoggerFactory,
        string ViewIdentifier,
        int SelectedCustomerId = 0,
        int DebounceDelayMilliseconds = SearchSettings.DEFAULT_DEBOUNCE_DELAY_MILLISECONDS)
    {
    }

    /// <inheritdoc />
    public void RefreshAfterNavigation()
    {
        var logger = ViewModel.Arguments.LoggerFactory.CreateLogger<CustomersGrid>();
        logger.LogInformation($"Refreshing Customers after Navigation");

        _ = Logic.RefreshCustomers();
    }
}
