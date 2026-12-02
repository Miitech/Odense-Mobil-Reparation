using Repair.Models.Dto.Get;
using Repair.Frontend.Presentation.Factory;
using Repair.Frontend.Services;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class OrderEditor : Border
{
    internal OrderEditorViewModel ViewModel => (OrderEditorViewModel) DataContext;

    private OrderEditorLogic Logic { get; }
    private OrderEditorUi Ui { get; }

    public OrderEditor(OrderEditorArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        this.ConfigurePieceBorder();

        DataContext = new OrderEditorViewModel(arguments);

        Logic = new OrderEditorLogic(ViewModel);
        Ui = new OrderEditorUi(Logic, ViewModel);

        Child = Ui.CreateContentGrid();

        Logic.UpdateReadOnlyState();
    }

    internal sealed record OrderEditorArguments(string CustomerViewIdentifier, GetOrderDto? Order = null, int SelectedCustomerId = 0);
}
