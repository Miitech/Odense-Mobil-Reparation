using CommunityToolkit.WinUI.UI.Controls;
using Repair.Abstractions.Services.Caching;
using Repair.Frontend.Presentation.Factory;
using Repair.Models.Dto.Get;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class OrdersGrid
{
    internal sealed partial class OrdersGridViewModel(OrdersGridArguments arguments) : ObservableObject
    {
        [ObservableProperty] private string borrowedDeviceSearchText = string.Empty;
        [ObservableProperty] private string customerNameSearchText = string.Empty;

        [ObservableProperty] private string handInWhatSearchText = string.Empty;

        [ObservableProperty] private bool? isOrderComplete;
        [ObservableProperty] private string repairWhatSearchText = string.Empty;
        [ObservableProperty] private GetOrderDto? selectedOrder;

        [ObservableProperty] private int selectedOrderId;

        [ObservableProperty] [NotifyPropertyChangedFor(nameof(SearchModeText))]
        private bool useFuzzySearch = true;

        [ObservableProperty] private bool useHandInFromFilter;
        [ObservableProperty] private bool useHandInToFilter;
        [ObservableProperty] private bool useReturnedFromFilter;
        [ObservableProperty] private bool useReturnedToFilter;
        public OrdersGridArguments Arguments { get; } = arguments;

        internal DataGrid DataGrid { get; set; } = null!;
        internal TextBox HandInWhatSearchBox { get; set; } = null!;
        internal TextBox RepairWhatSearchBox { get; set; } = null!;
        internal CheckBox FuzzySearchToggle { get; set; } = null!;
        internal TextBox CustomerNameSearchBox { get; set; } = null!;
        internal NullableBooleanOptionBar IsOrderCompleteOptionBar { get; set; } = null!;
        internal TextBox BorrowedDeviceSearchBox { get; set; } = null!;
        internal CheckBox UseHandInFromFilterCheckBox { get; set; } = null!;
        internal CheckBox UseHandInToFilterCheckBox { get; set; } = null!;
        internal CheckBox UseReturnedFromFilterCheckBox { get; set; } = null!;
        internal CheckBox UseReturnedToFilterCheckBox { get; set; } = null!;
        internal DateTimePicker HandInFromDateTimePicker { get; set; } = null!;
        internal DateTimePicker HandInToDateTimePicker { get; set; } = null!;
        internal DateTimePicker ReturnedFromDateTimePicker { get; set; } = null!;
        internal DateTimePicker ReturnedToDateTimePicker { get; set; } = null!;

        public int CustomerId
        {
            get => Arguments.CustomerId;
        }

        internal IEntityCacheView<SearchableOrder, ComplexSearchableOrder, GetOrderDto>? CacheView { get; set; }

        public IEnumerable<GetOrderDto> Orders =>
            CacheView?.Items ?? (IEnumerable<GetOrderDto>) Array.Empty<GetOrderDto>();

        public string SearchModeText =>
            UseFuzzySearch ? "Fuzzy search" : "Exact search";

        public event EventHandler? SearchChanged;
        public event EventHandler? SearchTextChanged;

        partial void OnHandInWhatSearchTextChanged(string value)
        {
            SearchTextChanged?.Invoke(this, EventArgs.Empty);
        }

        partial void OnRepairWhatSearchTextChanged(string value)
        {
            SearchTextChanged?.Invoke(this, EventArgs.Empty);
        }

        partial void OnCustomerNameSearchTextChanged(string value)
        {
            SearchTextChanged?.Invoke(this, EventArgs.Empty);
        }

        partial void OnIsOrderCompleteChanged(bool? value)
        {
            FireSearchChanged();
        }

        partial void OnBorrowedDeviceSearchTextChanged(string value)
        {
            SearchTextChanged?.Invoke(this, EventArgs.Empty);
        }

        partial void OnUseFuzzySearchChanged(bool value)
        {
            FireSearchChanged();
        }

        partial void OnUseHandInFromFilterChanged(bool value) => FireSearchChanged();
        partial void OnUseHandInToFilterChanged(bool value) => FireSearchChanged();
        partial void OnUseReturnedFromFilterChanged(bool value) => FireSearchChanged();
        partial void OnUseReturnedToFilterChanged(bool value) => FireSearchChanged();

        private void FireSearchChanged()
        {
            SearchChanged?.Invoke(this, EventArgs.Empty);
        }

        partial void OnSelectedOrderIdChanged(int value)
        {
            RestoreOrderSelection();
        }

        partial void OnSelectedOrderChanged(GetOrderDto? value)
        {
            if (DataGrid is not null && DataGrid.IsUpdatingSelection())
            {
                return;
            }

            SelectedOrderId = value?.Id ?? 0;
        }

        internal void RestoreOrderSelection()
        {
            if (DataGrid is null)
            {
                return;
            }

            DataGrid.UpdateSelectionSafely(() =>
            {
                GetOrderDto? visible = Orders.FirstOrDefault(x => x.Id == SelectedOrderId);
                if (visible is not null || SelectedOrder?.Id != SelectedOrderId)
                {
                    SelectedOrder = visible;
                }

                bool selectionChanged = !ReferenceEquals(DataGrid.SelectedItem, visible);
                DataGrid.SelectedItem = visible;

                if (selectionChanged)
                {
                    DataGrid.ScrollToSelectedItem();
                }
            });
        }
    }
}
