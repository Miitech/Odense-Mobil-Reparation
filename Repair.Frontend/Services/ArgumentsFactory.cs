using Repair.Frontend.Settings;
using Repair.Models.Dto.Get;
using Repair.Abstractions.Api;
using Repair.Models.Api;
using Repair.Models.Services.Caching;
using Microsoft.UI.Dispatching;
using Repair.Frontend.Abstraction;
using Repair.Frontend.Presentation.Pages;
using Repair.Frontend.Presentation.Pieces;
using Repair.Models.Entity.Searchable;

namespace Repair.Frontend.Services;

internal class ArgumentsFactory(
    ICustomerApi customerApi,
    ICustomerCache customerCache,
    IOrderApi orderApi,
    IOrderCache orderCache,
    IUiDispatcher uiDispatcher,
    ILoggerFactory loggerFactory,
    INavigationService navigationService,
    IReportApi reportApi,
    SearchSettings searchSettings)
{
    internal CustomerDetailsPage.CustomerDetailsPageArguments CreateCustomerDetailsPageArguments(int customerId)
    {
        return new CustomerDetailsPage.CustomerDetailsPageArguments(customerId, customerApi, uiDispatcher,
            loggerFactory, navigationService, reportApi);
    }

    internal OrdersGrid.OrdersGridArguments CreateOrderGridArguments(string viewIdentifier, int customerId = 0)
    {
        return new OrdersGrid.OrdersGridArguments(orderCache, uiDispatcher, loggerFactory, viewIdentifier, customerId, searchSettings.DebounceDelayMilliseconds);
    }

    internal CustomersPage.CustomersPageArguments CreateCustomersPageArguments()
    {
        return new CustomersPage.CustomersPageArguments(navigationService);
    }

    internal OrdersPage.OrdersPageArguments CreateOrdersPageArguments()
    {
        return new OrdersPage.OrdersPageArguments(navigationService);
    }

    internal CustomerCreationPage.CustomerCreationPageArguments CreateCustomerCreationPageArguments()
    {
        return new CustomerCreationPage.CustomerCreationPageArguments(customerApi, navigationService,
            loggerFactory);
    }

    internal CustomerEditor.CustomerEditorArguments CreateCustomerEditorArguments(bool isSearchMode = false)
    {
        return new CustomerEditor.CustomerEditorArguments(isSearchMode);
    }

    internal NullableBooleanOptionBar.NullableBooleanOptionBarArguments CreateNullableBooleanOptionBarArguments(
        string header)
    {
        return new NullableBooleanOptionBar.NullableBooleanOptionBarArguments(header);
    }

    internal OrderCreationPage.OrderCreationPageArguments CreateOrderCreationPageArguments(int selectedCustomerId = 0)
    {
        return new OrderCreationPage.OrderCreationPageArguments(orderApi, navigationService, loggerFactory,
            selectedCustomerId);
    }

    internal DateTimePicker.DateTimePickerArguments CreateDateTimePickerArguments(
        string header, DateTime? initialValue = null, int minuteIncrement = 5, bool allowClear = false)
    {
        return new DateTimePicker.DateTimePickerArguments(header, loggerFactory, initialValue, minuteIncrement, allowClear);
    }

    internal CustomersGrid.CustomersGridArguments CreateCustomersGridArguments(string viewIdentifier, int selectedCustomerId = 0)
    {
        return new CustomersGrid.CustomersGridArguments(customerCache, uiDispatcher, loggerFactory,
            viewIdentifier, selectedCustomerId, searchSettings.DebounceDelayMilliseconds);
    }

    internal OrderEditor.OrderEditorArguments CreateOrderEditorArguments(
        string customerViewIdentifier, GetOrderDto? order = null, int selectedCustomerId = 0)
    {
        return new OrderEditor.OrderEditorArguments(customerViewIdentifier, order, selectedCustomerId);
    }

    internal OrderDetailsPage.OrderDetailsPageArguments CreateOrderDetailsPageArguments(int orderId)
    {
        return new OrderDetailsPage.OrderDetailsPageArguments(orderId, orderApi, uiDispatcher, loggerFactory,
            navigationService, reportApi);
    }
}
    
