using CommunityToolkit.WinUI.UI.Controls;
using Repair.Frontend.Extensions;
using Repair.Models.Extensions;

namespace Repair.Frontend.Presentation.Factory;

internal static class DataGridFactory
{
    private static readonly HashSet<DataGrid> updatingGrids = [];

    public static bool IsUpdatingSelection(this DataGrid grid)
    {
        return updatingGrids.Contains(grid);
    }

    public static bool BeginSelectionUpdate(this DataGrid grid) => updatingGrids.Add(grid);

    public static void EndSelectionUpdate(this DataGrid grid) => updatingGrids.Remove(grid);

    public static void UpdateSelectionSafely(this DataGrid grid, Action update)
    {
        bool ownsUpdate = grid.BeginSelectionUpdate();
        try
        {
            update();
        }
        finally
        {
            if (ownsUpdate)
            {
                grid.EndSelectionUpdate();
            }
        }
    }

    private static DataGrid Create<TColumn>(
        IEnumerable<object> itemsSource, Func<TColumn, string> getBindingPath,
        Func<TColumn, IValueConverter?>? getColumnConverter, Action<DataGrid> sortItems) where TColumn : struct, Enum
    {
        var dataGrid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            ItemsSource = itemsSource,
            CanUserSortColumns = true,
            Foreground = new SolidColorBrush(Colors.Black),
        };

        dataGrid.Sorting += (sender, args) => SortColumnClicked(sender, args, sortItems);

        foreach (TColumn column in Enum.GetValues<TColumn>())
        {
            string header = column.ToColumnHeader();
            string bindingPath = getBindingPath(column);
            IValueConverter? converter = getColumnConverter?.Invoke(column);

            dataGrid.Columns.Add(CreateTextColumn(header, bindingPath, converter));
        }

        return dataGrid;
    }

    public static DataGrid Create<TColumn>(
        IEnumerable<object> itemsSource, Func<TColumn, string> getBindingPath,
        Func<TColumn, IValueConverter?>? getColumnConverter, Action<string?, bool?> sort) where TColumn : struct, Enum
    {
        return Create(itemsSource, getBindingPath, getColumnConverter, grid =>
        {
            DataGridColumn? column = grid.Columns.FirstOrDefault(x => x.SortDirection is not null);
            sort(column?.Tag as string, column?.SortDirection == DataGridSortDirection.Ascending);
        });
    }

    public static void ScrollToSelectedItem(this DataGrid grid)
    {
        if (grid.SelectedItem is not { } selectedItem)
        {
            return;
        }

        grid.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (grid.IsLoaded && ReferenceEquals(grid.SelectedItem, selectedItem))
            {
                grid.ScrollIntoView(selectedItem, null);
            }
        });
    }

    private static void SortColumnClicked(object? sender, DataGridColumnEventArgs e, Action<DataGrid> sortItems)
    {
        if (sender is not DataGrid dataGrid)
        {
            return;
        }

        e.Column.SortDirection = e.Column.SortDirection switch
        {
            null => DataGridSortDirection.Ascending,
            DataGridSortDirection.Ascending => DataGridSortDirection.Descending,
            var _ => null,
        };

        foreach (DataGridColumn column in dataGrid.Columns)
        {
            if (column != e.Column)
            {
                column.SortDirection = null;
            }
        }

        sortItems(dataGrid);
    }

    private static DataGridTextColumn CreateTextColumn(
        string header, string bindingPath, IValueConverter? converter = null)
    {
        return new DataGridTextColumn
        {
            Header = header,
            MaxWidth = 500,
            CanUserSort = true,
            Tag = bindingPath,
            Binding = new Binding
            {
                Path = new PropertyPath(bindingPath),
                Converter = converter,
            },
        };
    }
}
