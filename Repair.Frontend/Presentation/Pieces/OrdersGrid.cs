using Repair.Frontend.Abstraction;
using Repair.Frontend.Presentation.Factory;
using Repair.Frontend.Settings;
using Repair.Models.Services.Caching;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class OrdersGrid : Border, INavigationRefreshable
{
    public OrdersGrid(OrdersGridArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        this.ConfigurePieceBorder();

        DataContext = new OrdersGridViewModel(arguments);

        Logic = new OrdersGridLogic(ViewModel);
        var ui = new OrdersGridUi(Logic, ViewModel);

        Child = ui.CreateContentGrid();
        Loaded += (_, _) => Logic.Activate();
        Unloaded += (_, _) => Logic.Deactivate();
    }

    internal OrdersGridViewModel ViewModel => (OrdersGridViewModel) DataContext;

    private OrdersGridLogic Logic { get; }

    /// <inheritdoc />
    public void RefreshAfterNavigation()
    {
        var logger = ViewModel.Arguments.LoggerFactory.CreateLogger<OrdersGrid>();
        logger.LogInformation("Refreshing Orders after Navigation");

        _ = Logic.RefreshOrders();
    }

    internal record OrdersGridArguments(
        IOrderCache OrderCache,
        IUiDispatcher UiDispatcher,
        ILoggerFactory LoggerFactory,
        string ViewIdentifier,
        int CustomerId = 0,
        int DebounceDelayMilliseconds = SearchSettings.DEFAULT_DEBOUNCE_DELAY_MILLISECONDS)
    {
    }
}
