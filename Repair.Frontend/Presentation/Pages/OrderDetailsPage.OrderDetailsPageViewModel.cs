using Repair.Frontend.Presentation.Core.Details;
using Repair.Frontend.Presentation.Pieces;
using Repair.Models.Dto.Get;

namespace Repair.Frontend.Presentation.Pages;

internal sealed partial class OrderDetailsPage
{
    internal sealed partial class OrderDetailsPageViewModel(OrderDetailsPageArguments arguments)
        : BaseDetailsPageViewModel
    {
        [ObservableProperty] private GetOrderDto order = null!;
        public OrderDetailsPageArguments Arguments { get; } = arguments;

        public OrderEditor OrderEditor { get; set; } = null!;
    }
}
