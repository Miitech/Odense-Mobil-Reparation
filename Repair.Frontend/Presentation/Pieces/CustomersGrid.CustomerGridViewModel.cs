using CommunityToolkit.WinUI.UI.Controls;
using Repair.Abstractions.Services.Caching;
using Repair.Frontend.Presentation.Factory;
using Repair.Models.Dto.Get;
using Repair.Models.Entity.ComplexSearchable;
using Repair.Models.Entity.Searchable;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class CustomersGrid
{
    internal sealed partial class CustomersGridViewModel(CustomersGridArguments arguments) : ObservableObject
    {
        [ObservableProperty] private GetCustomerDto? selectedCustomer;

        [ObservableProperty] private int selectedCustomerId = arguments.SelectedCustomerId;

        [ObservableProperty] [NotifyPropertyChangedFor(nameof(SearchModeText))]
        private bool useFuzzySearch = true;

        public CustomersGridArguments Arguments { get; } = arguments;

        internal DataGrid DataGrid { get; set; } = null!;
        internal CustomerEditor CustomerEditor { get; set; } = null!;
        internal CheckBox FuzzySearchToggle { get; set; } = null!;

        internal IEntityCacheView<SearchableCustomer, ComplexSearchableCustomer, GetCustomerDto>? CacheView
        {
            get;
            set;
        }

        public IEnumerable<GetCustomerDto> Customers =>
            CacheView?.Items ?? (IEnumerable<GetCustomerDto>) Array.Empty<GetCustomerDto>();

        public string SearchModeText =>
            UseFuzzySearch ? "Fuzzy search" : "Exact search";

        public event EventHandler? SearchChanged;
        public event EventHandler? SearchTextChanged;
        public event EventHandler? CustomerSelectionChanged;

        public void ConnectCustomerEditor(CustomerEditor editor)
        {
            CustomerEditor = editor;

            CustomerEditor.ViewModel.NameChanged += CustomerEditorSearchChanged;
            CustomerEditor.ViewModel.PhoneChanged += CustomerEditorSearchChanged;
            CustomerEditor.ViewModel.EmailChanged += CustomerEditorSearchChanged;
        }

        private void CustomerEditorSearchChanged(object? sender, EventArgs e)
        {
            SearchTextChanged?.Invoke(this, EventArgs.Empty);
        }

        partial void OnUseFuzzySearchChanged(bool value) => FireSearchChanged();

        private void FireSearchChanged()
        {
            SearchChanged?.Invoke(this, EventArgs.Empty);
        }

        partial void OnSelectedCustomerIdChanged(int value)
        {
            RestoreCustomerSelection();
            CustomerSelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        partial void OnSelectedCustomerChanged(GetCustomerDto? value)
        {
            if (DataGrid is not null && DataGrid.IsUpdatingSelection())
            {
                return;
            }

            SelectedCustomerId = value?.Id ?? 0;
        }

        internal void RestoreCustomerSelection()
        {
            if (DataGrid is null)
            {
                return;
            }

            DataGrid.UpdateSelectionSafely(() =>
            {
                GetCustomerDto? visible = Customers.FirstOrDefault(x => x.Id == SelectedCustomerId);
                if (visible is not null || SelectedCustomer?.Id != SelectedCustomerId)
                {
                    SelectedCustomer = visible;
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
