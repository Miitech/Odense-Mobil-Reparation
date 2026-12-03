using Repair.Frontend.Presentation.Pieces;

namespace Repair.Frontend.Presentation.Pages;

internal sealed partial class CustomersPage
{
    internal sealed class CustomersPageViewModel(CustomersPageArguments arguments) : ObservableObject
    {
        public CustomersPageArguments Arguments { get; } = arguments;

        public CustomersGrid CustomersGrid { get; set; } = null!;
    }
}
