using Repair.Frontend.Extensions;
using Repair.Frontend.Presentation.Core;
using Repair.Frontend.Presentation.Factory;
using Repair.Frontend.Presentation.Pieces;
using Repair.Frontend.Services;

namespace Repair.Frontend.Presentation.Pages;

internal sealed partial class OrdersPage
{
    private sealed class OrdersPageUi(OrdersPageLogic logic, OrdersPageViewModel viewModel)
        : BaseUi<OrdersPageLogic, OrdersPageViewModel>(logic, viewModel)
    {
        protected override void ConfigureGrid(Grid grid)
        {
            ConfigureDefaultPageGrid(grid);

            grid.DefineRows(GridLength.Auto, new GridLength(1, GridUnitType.Star));
        }

        protected override void AddControlsToGrid(Grid grid)
        {
            grid.Children.Add(CreateHeader().SetRow(0));
            grid.Children.Add(CreateButtonsGrid().SetRow(0));
            grid.Children.Add(CreateOrdersGrid().SetRow(1));
        }

        private Grid CreateButtonsGrid()
        {
            return SimplePieceFactory.CreateLeftButtonGrid("Create Order", Logic.CreateOrderClicked);
        }

        private FrameworkElement CreateHeader()
        {
            return TextBlockFactory.CreateHeader("Orders");
        }

        private OrdersGrid CreateOrdersGrid()
        {
            OrdersGrid.OrdersGridArguments arguments = Logic.GetArgumentsFactory().CreateOrderGridArguments($"{nameof(OrdersPage)}-1");

            ViewModel.OrdersGrid = new OrdersGrid(arguments);

            ViewModel.OrdersGrid.ViewModel.DataGrid.SelectionChanged += Logic.OrderClicked;

            return ViewModel.OrdersGrid;
        }
    }
}
