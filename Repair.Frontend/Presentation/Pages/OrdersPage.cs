using Repair.Frontend.Abstraction;
using Repair.Frontend.Presentation.Factory;

namespace Repair.Frontend.Presentation.Pages;

/// <summary>
///     Shows all orders and allows narrowing the list through search.
/// </summary>
internal sealed partial class OrdersPage : Border, INavigationRefreshable
{
    public OrdersPage(OrdersPageArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        this.ConfigurePageBorder();

        DataContext = new OrdersPageViewModel(arguments);
        var logic = new OrdersPageLogic(ViewModel);
        var ui = new OrdersPageUi(logic, ViewModel);

        Child = ui.CreateContentGrid();
    }

    private OrdersPageViewModel ViewModel => (OrdersPageViewModel) DataContext;

    /// <inheritdoc />
    public void RefreshAfterNavigation()
    {
        ViewModel.OrdersGrid.RefreshAfterNavigation();
    }

    internal sealed record OrdersPageArguments(INavigationService NavigationService);
}
