using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Repair.Abstractions.Api;
using Repair.Models.Api;
using Repair.Frontend.Abstraction;
using Repair.Frontend.Presentation.Pages;
using Repair.Models.Entity.Model;
using Repair.Models.Services.Caching;
using MockFactory = Repair.Tests.Frontend.Core.MockFactory;

namespace Repair.Tests.Frontend.Harness;

internal sealed class OrderDetailsPageHarness
{
    private OrderDetailsPageHarness(
        OrderDetailsPage.OrderDetailsPageArguments arguments, OrderDetailsPage.OrderDetailsPageViewModel viewModel,
        OrderDetailsPage.OrderDetailsPageLogic logic, OrderDetailsPage.OrderDetailsPageUi ui,
        Mock<IOrderCache> orderCacheMock, Mock<INavigationService> navigationServiceMock,
        Mock<IReportApi> reportServiceMock, Mock<IUiDispatcher> uiDispatcherMock)
    {
        Arguments = arguments;
        ViewModel = viewModel;
        Logic = logic;
        Ui = ui;
        OrderCacheMock = orderCacheMock;
        NavigationServiceMock = navigationServiceMock;
        ReportServiceMock = reportServiceMock;
        UiDispatcherMock = uiDispatcherMock;
    }

    internal OrderDetailsPage.OrderDetailsPageArguments Arguments { get; }
    internal OrderDetailsPage.OrderDetailsPageViewModel ViewModel { get; }
    internal OrderDetailsPage.OrderDetailsPageLogic Logic { get; }
    internal OrderDetailsPage.OrderDetailsPageUi Ui { get; }

    internal Mock<IOrderCache> OrderCacheMock { get; }
    internal Mock<INavigationService> NavigationServiceMock { get; }
    internal Mock<IReportApi> ReportServiceMock { get; }
    internal Mock<IUiDispatcher> UiDispatcherMock { get; }

    internal static OrderDetailsPageHarness Create(Order order)
    {
        Mock<IOrderCache> orderCacheMock = new();
        Mock<INavigationService> navigationServiceMock = MockFactory.CreateNavigationService();
        Mock<IReportApi> reportServiceMock = new();
        Mock<IUiDispatcher> uiDispatcherMock = MockFactory.CreateUiDispatcher();

        OrderDetailsPage.OrderDetailsPageArguments arguments = new(order.Id, orderCacheMock.Object,
            uiDispatcherMock.Object, NullLoggerFactory.Instance, navigationServiceMock.Object,
            reportServiceMock.Object);

        OrderDetailsPage.OrderDetailsPageViewModel viewModel = new(arguments);
        OrderDetailsPage.OrderDetailsPageLogic logic = new(viewModel);
        OrderDetailsPage.OrderDetailsPageUi ui = new(logic, viewModel);

        ui.CreateContentGrid();

        return new OrderDetailsPageHarness(arguments, viewModel, logic, ui, orderCacheMock, navigationServiceMock,
            reportServiceMock, uiDispatcherMock);
    }
}
