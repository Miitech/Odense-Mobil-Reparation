using Repair.Frontend.Presentation.Factory;

namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class NullableBooleanOptionBar : Border
{
    public NullableBooleanOptionBar(NullableBooleanOptionBarArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        this.ConfigurePieceBorder();

        DataContext = new NullableBooleanOptionBarViewModel(arguments);

        Logic = new NullableBooleanOptionBarLogic(ViewModel);
        Ui = new NullableBooleanOptionBarUi(Logic, ViewModel);

        Child = Ui.CreateContentGrid();
    }

    internal NullableBooleanOptionBarViewModel ViewModel =>
        (NullableBooleanOptionBarViewModel) DataContext;

    private NullableBooleanOptionBarUi Ui { get; }
    private NullableBooleanOptionBarLogic Logic { get; }

    internal sealed record NullableBooleanOptionBarArguments(string Header);
}
