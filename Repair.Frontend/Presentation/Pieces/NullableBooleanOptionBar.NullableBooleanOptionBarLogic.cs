namespace Repair.Frontend.Presentation.Pieces;

internal sealed partial class NullableBooleanOptionBar
{
    internal sealed class NullableBooleanOptionBarLogic
    {
        public NullableBooleanOptionBarLogic(NullableBooleanOptionBarViewModel viewModel)
        {
            ViewModel = viewModel;
        }

        private NullableBooleanOptionBarViewModel ViewModel { get; }

        internal void YesClicked(object sender, RoutedEventArgs e)
        {
            ViewModel.SelectedValue = true;
        }

        internal void NoClicked(object sender, RoutedEventArgs e)
        {
            ViewModel.SelectedValue = false;
        }

        internal void AnyClicked(object sender, RoutedEventArgs e)
        {
            ViewModel.SelectedValue = null;
        }
    }
}
