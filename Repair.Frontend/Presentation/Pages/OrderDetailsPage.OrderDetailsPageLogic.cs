using Repair.Models.Services.Caching;
using Repair.Frontend.Services;
using Repair.Models.Dto.Update;
using Repair.Models.Dto.Get;
using Microsoft.UI.Dispatching;
using Repair.Frontend.Abstraction;
using Repair.Frontend.Presentation.Core;
using Repair.Frontend.Presentation.Core.Details;
using Repair.Models.Entity.Searchable;

namespace Repair.Frontend.Presentation.Pages;

internal sealed partial class OrderDetailsPage
{
    internal sealed class OrderDetailsPageLogic : BaseDetailsPageLogic<OrderDetailsPageViewModel>
    {
        private readonly IOrderCache orderCache;
        private readonly IUiDispatcher uiDispatcher;
        private readonly ILogger<OrderDetailsPageLogic> logger;

        public OrderDetailsPageLogic(OrderDetailsPageViewModel viewModel) : base(viewModel)
        {
            orderCache = ViewModel.Arguments.OrderCache;
            uiDispatcher = ViewModel.Arguments.UiDispatcher;
            logger = ViewModel.Arguments.LoggerFactory.CreateLogger<OrderDetailsPageLogic>();
        }

        internal async Task RefreshOrder()
        {
            int id = ViewModel.Arguments.OrderId;
            GetOrderDto? cached = orderCache.GetCached(id);
            if (cached is not null)
            {
                ApplyOrder(cached);
            }

            GetOrderDto fresh = await orderCache.GetSingle(id);
            await uiDispatcher.Enqueue(() =>
            {
                if (!ViewModel.IsEditing && !ViewModel.HasChanges && !ReferenceEquals(ViewModel.Order, fresh))
                {
                    ApplyOrder(fresh);
                }
            });
        }

        private void ApplyOrder(GetOrderDto order)
        {
            ViewModel.Order = order;
            ApplyOrderToEditor();
            UpdateHasChanges();
        }

        internal void RegisterOrderEditorEvents()
        {
            ViewModel.OrderEditor.ViewModel.HandInWhenPicker.ViewModel.SelectedDateTimeChanged += OrderEditorChanged;
            ViewModel.OrderEditor.ViewModel.ReturnedWhenPicker.ViewModel.SelectedDateTimeChanged += OrderEditorChanged;
            ViewModel.OrderEditor.ViewModel.HandInWhatChanged += OrderEditorChanged;
            ViewModel.OrderEditor.ViewModel.RepairWhatChanged += OrderEditorChanged;
            ViewModel.OrderEditor.ViewModel.IsOrderCompleteChanged += OrderEditorChanged;
            ViewModel.OrderEditor.ViewModel.BorrowedDeviceChanged += OrderEditorChanged;
            ViewModel.OrderEditor.ViewModel.CustomersGrid.ViewModel.CustomerSelectionChanged += OrderEditorChanged;
        }

        private void OrderEditorChanged(object? sender, EventArgs e)
        {
            UpdateHasChanges();
        }

        protected internal override async void PrintClicked(object sender, RoutedEventArgs e)
        {
            try
            {
                if (ViewModel.IsPrinting)
                {
                    logger.LogDebug("Ignoring print request while another print is already running.");
                    return;
                }

                ViewModel.IsPrinting = true;
                ViewModel.PrintButtonText = "Printing...";

                var report = await ViewModel.Arguments.ReportApi.GenerateOrderReport(ViewModel.Order.Id);
                new ReportDownloadService().Download(report);
                logger.LogInformation("Generated order report for order {OrderId}.", ViewModel.Order.Id);
            }
            catch (Exception exe)
            {
                logger.LogError(exe, "Failed to generate report.");
            }
            finally
            {
                await Task.Delay(2000);

                ViewModel.IsPrinting = false;
                ViewModel.PrintButtonText = "Print";
            }
        }

        private UpdateOrderDto BuildUpdateOrder()
        {
            logger.LogDebug("Applying order changes. OrderId={OrderId}", ViewModel.Order.Id);

            logger.LogDebug("HandInWhen: '{OldValue}' -> '{NewValue}'", ViewModel.Order.HandInWhen,
                ViewModel.OrderEditor.ViewModel.HandInWhen);

            logger.LogDebug("ReturnedWhen: '{OldValue}' -> '{NewValue}'", ViewModel.Order.ReturnedWhen,
                ViewModel.OrderEditor.ViewModel.ReturnedWhen);

            logger.LogDebug("HandInWhat: '{OldValue}' -> '{NewValue}'", ViewModel.Order.HandInWhat,
                ViewModel.OrderEditor.ViewModel.HandInWhat);

            logger.LogDebug("RepairWhat: '{OldValue}' -> '{NewValue}'", ViewModel.Order.RepairWhat,
                ViewModel.OrderEditor.ViewModel.RepairWhat);

            logger.LogDebug("IsOrderComplete: '{OldValue}' -> '{NewValue}'", ViewModel.Order.IsOrderComplete,
                ViewModel.OrderEditor.ViewModel.IsOrderComplete);

            logger.LogDebug("BorrowedDevice: '{OldValue}' -> '{NewValue}'", ViewModel.Order.BorrowedDevice,
                ViewModel.OrderEditor.ViewModel.BorrowedDevice);

            logger.LogDebug("CustomerId: '{OldValue}' -> '{NewValue}'", ViewModel.Order.CustomerId,
                ViewModel.OrderEditor.ViewModel.CustomerId);

            return new UpdateOrderDto
            {
                Version = ViewModel.Order.Version,
                HandInWhen = ViewModel.OrderEditor.ViewModel.HandInWhen,
                ReturnedWhen = ViewModel.OrderEditor.ViewModel.ReturnedWhen,
                HandInWhat = ViewModel.OrderEditor.ViewModel.HandInWhat,
                RepairWhat = ViewModel.OrderEditor.ViewModel.RepairWhat,
                IsOrderComplete = ViewModel.OrderEditor.ViewModel.IsOrderComplete,
                BorrowedDevice = ViewModel.OrderEditor.ViewModel.BorrowedDevice,
                CustomerId = ViewModel.OrderEditor.ViewModel.CustomerId,
            };
        }

        private void ApplyOrderToEditor()
        {
            ViewModel.OrderEditor.ViewModel.HandInWhenPicker.ViewModel.SetSelectedDateTime(ViewModel.Order.HandInWhen);
            ViewModel.OrderEditor.ViewModel.ReturnedWhenPicker.ViewModel.SetSelectedDateTime(ViewModel.Order
                .ReturnedWhen);

            ViewModel.OrderEditor.ViewModel.HandInWhat = ViewModel.Order.HandInWhat;
            ViewModel.OrderEditor.ViewModel.RepairWhat = ViewModel.Order.RepairWhat;
            ViewModel.OrderEditor.ViewModel.IsOrderComplete = ViewModel.Order.IsOrderComplete;
            ViewModel.OrderEditor.ViewModel.BorrowedDevice = ViewModel.Order.BorrowedDevice ?? string.Empty;
            ViewModel.OrderEditor.ViewModel.CustomersGrid.ViewModel.SelectedCustomerId = ViewModel.Order.CustomerId;
        }

        internal override async Task DeleteClicked(object sender, RoutedEventArgs e)
        {
            ContentDialogResult result = await ShowDeleteConfirmation(
                "Delete order?", "This will permanently delete the current order.");

            if (result != ContentDialogResult.Primary)
            {
                return;
            }

            await orderCache.DeleteSingle(ViewModel.Order.Id);

            logger.LogInformation("Deleted order {OrderId}", ViewModel.Order.Id);

            NavigateBack();
        }

        protected override void SetEditorReadOnly(bool isReadOnly)
        {
            ViewModel.OrderEditor.ViewModel.IsReadOnly = isReadOnly;
        }

        protected override async Task SaveChanges()
        {
            ViewModel.Order = await orderCache.UpdateSingle(ViewModel.Order.Id, BuildUpdateOrder());
            logger.LogInformation("Saved changes to order {OrderId}.", ViewModel.Order.Id);
            logger.LogDebug(
                "Order changes saved to Db. Customer navigation after save: Id={CustomerId}, Name='{CustomerName}'",
                ViewModel.Order.Customer?.Id, ViewModel.Order.Customer?.Name);
        }

        protected override void ApplyEntityToEditor()
        {
            ApplyOrderToEditor();
        }

        protected override void UpdateHasChanges()
        {
            if (ViewModel.Order is null)
            {
                return;
            }

            ViewModel.HasChanges = ViewModel.OrderEditor.ViewModel.HandInWhen != ViewModel.Order.HandInWhen ||
                                   ViewModel.OrderEditor.ViewModel.ReturnedWhen != ViewModel.Order.ReturnedWhen ||
                                   ViewModel.OrderEditor.ViewModel.HandInWhat != ViewModel.Order.HandInWhat ||
                                   ViewModel.OrderEditor.ViewModel.RepairWhat != ViewModel.Order.RepairWhat ||
                                   ViewModel.OrderEditor.ViewModel.IsOrderComplete != ViewModel.Order.IsOrderComplete ||
                                   ViewModel.OrderEditor.ViewModel.BorrowedDevice !=
                                   (ViewModel.Order.BorrowedDevice ?? string.Empty) ||
                                   ViewModel.OrderEditor.ViewModel.CustomerId != ViewModel.Order.CustomerId;

            UpdateSaveAndCancelText();
        }

        protected override void NavigateBack()
        {
            ViewModel.Arguments.NavigationService.NavigateBack();
        }

        protected override void LogSaveError(Exception exception)
        {
            logger.LogError(exception, "Failed to save changes to the order.");
        }
    }
}
