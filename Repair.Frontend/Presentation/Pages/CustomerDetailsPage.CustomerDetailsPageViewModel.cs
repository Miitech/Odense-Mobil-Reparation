using Repair.Frontend.Presentation.Core.Details;
using Repair.Frontend.Presentation.Pieces;
using Repair.Models.Dto.Get;

namespace Repair.Frontend.Presentation.Pages;

internal sealed partial class CustomerDetailsPage
{
    private sealed partial class CustomerDetailsPageViewModel(CustomerDetailsPageArguments arguments)
        : BaseDetailsPageViewModel
    {
        [ObservableProperty] private GetCustomerDto customer = null!;
        public CustomerDetailsPageArguments Arguments { get; } = arguments;

        public CustomerEditor CustomerEditor { get; set; } = null!;
        public OrdersGrid OrdersGrid { get; set; } = null!;
    }
}
