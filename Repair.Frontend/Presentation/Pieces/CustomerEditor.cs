using Repair.Frontend.Presentation.Factory;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class CustomerEditor : Border
{
    public CustomerEditor(CustomerEditorArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        this.ConfigurePieceBorder();

        DataContext = new CustomerEditorViewModel(arguments);

        Logic = new CustomerEditorLogic(ViewModel);
        Ui = new CustomerEditorUi(Logic, ViewModel);

        Child = Ui.CreateContentGrid();
    }

    internal CustomerEditorViewModel ViewModel => (CustomerEditorViewModel) DataContext;

    private CustomerEditorLogic Logic { get; }
    private CustomerEditorUi Ui { get; }

    internal sealed record CustomerEditorArguments(bool IsSearchMode);
}
