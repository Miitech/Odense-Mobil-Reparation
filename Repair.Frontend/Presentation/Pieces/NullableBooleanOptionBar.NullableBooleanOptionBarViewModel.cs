namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class NullableBooleanOptionBar
{
    internal sealed partial class NullableBooleanOptionBarViewModel : ObservableObject
    {
        [ObservableProperty] private string header = string.Empty;

        [ObservableProperty] private bool? selectedValue;

        public NullableBooleanOptionBarViewModel(NullableBooleanOptionBarArguments arguments)
        {
            Arguments = arguments;
            Header = arguments.Header;
        }

        public NullableBooleanOptionBarArguments Arguments { get; }

        public RadioButton YesButton { get; set; } = null!;

        public RadioButton NoButton { get; set; } = null!;

        public RadioButton AnyButton { get; set; } = null!;
        internal event EventHandler? SelectionChanged;

        partial void OnSelectedValueChanged(bool? value)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
