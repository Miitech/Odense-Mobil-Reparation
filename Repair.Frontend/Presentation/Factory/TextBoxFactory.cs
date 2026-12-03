using Repair.Frontend.Extensions;
using Repair.Frontend.Presentation.Converters;

namespace Repair.Frontend.Presentation.Factory;

internal static class TextBoxFactory
{
    public static TextBox CreateSearchBox(string header, string placeholderText, string bindingPath)
    {
        var textBox = new TextBox
        {
            Header = header,
            PlaceholderText = placeholderText,
            Foreground = new SolidColorBrush(Colors.Black),
            PlaceholderForeground = new SolidColorBrush(Colors.Gray),
            Background = new SolidColorBrush(Colors.White),
            BorderBrush = new SolidColorBrush(Colors.Black),
            Margin = new Thickness(4),
            MinHeight = 56,
            VerticalAlignment = VerticalAlignment.Center,
        };

        TextBoxMarkup.Template(textBox, () => CreateLightTextBoxTemplate(textBox));

        textBox.SetBinding(TextBox.TextProperty, new Binding
        {
            Path = new PropertyPath(bindingPath),
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
        });

        return textBox;
    }

    public static TextBox CreateMultilineTextBox(string header, string placeholderText, string bindingPath)
    {
        TextBox textBox = CreateSearchBox(header, placeholderText, bindingPath);

        textBox.AcceptsReturn = true;
        textBox.TextWrapping = TextWrapping.Wrap;
        textBox.MinHeight = 120;

        return textBox;
    }

    private static Grid CreateLightTextBoxTemplate(TextBox textBox)
    {
        Grid grid = CreateTemplateGrid();
        TextBlock header = CreateHeaderTextBlock(textBox);
        Border border = CreateInputBorder(textBox);

        border.Child = CreateInputGrid(textBox);

        grid.Children.Add(header);
        grid.Children.Add(border.SetRow(1));

        return grid;
    }

    private static Grid CreateTemplateGrid()
    {
        Grid grid = GridFactory.CreateDefaultGrid();

        grid.DefineRows(GridLength.Auto, new GridLength(1, GridUnitType.Star));

        return grid;
    }

    private static TextBlock CreateHeaderTextBlock(TextBox textBox)
    {
        TextBlock header = TextBlockFactory.CreateBlackText().SetRow(0);

        header.Margin = new Thickness(6, 4, 8, 0);

        header.SetBinding(TextBlock.TextProperty, CreateTemplateBinding(textBox, nameof(TextBox.Header)));

        return header;
    }

    private static Grid CreateInputGrid(TextBox textBox)
    {
        Grid inputGrid = GridFactory.CreateDefaultGrid();

        inputGrid.ColumnDefinitions.Add(new ColumnDefinition {Width = new GridLength(1, GridUnitType.Star),});
        inputGrid.ColumnDefinitions.Add(new ColumnDefinition {Width = GridLength.Auto,});

        inputGrid.Children.Add(CreatePlaceholderTextBlock(textBox));
        inputGrid.Children.Add(CreateContentElement());
        inputGrid.Children.Add(CreateClearButton(textBox));

        return inputGrid;
    }

    private static Button CreateClearButton(TextBox textBox)
    {
        Button button = ButtonFactory.CreateClearButton();

        Grid.SetColumn(button, 1);
        button.SetBinding(UIElement.VisibilityProperty, CreateClearButtonVisibilityBinding(textBox));
        button.SetBinding(Control.IsEnabledProperty, CreateClearButtonEnabledBinding(textBox));
        button.Click += (_, _) => ClearText(textBox);

        return button;
    }

    private static void ClearText(TextBox textBox)
    {
        if (!textBox.IsEnabled || textBox.IsReadOnly)
        {
            return;
        }

        textBox.Text = string.Empty;
        textBox.Focus(FocusState.Programmatic);
    }

    private static Binding CreateClearButtonVisibilityBinding(TextBox textBox)
    {
        Binding binding = CreateTemplateBinding(textBox, nameof(TextBox.Text));
        binding.Converter = new NonEmptyTextToVisibilityConverter();

        return binding;
    }

    private static Binding CreateClearButtonEnabledBinding(TextBox textBox)
    {
        Binding binding = CreateTemplateBinding(textBox, nameof(TextBox.IsReadOnly));
        binding.Converter = new ReadOnlyToEnabledConverter();

        return binding;
    }

    private static TextBlock CreatePlaceholderTextBlock(TextBox textBox)
    {
        TextBlock placeholder = TextBlockFactory.CreateBlackText();

        placeholder.Foreground = new SolidColorBrush(Colors.Gray);
        placeholder.VerticalAlignment = VerticalAlignment.Center;
        placeholder.IsHitTestVisible = false;

        placeholder.SetBinding(TextBlock.TextProperty, CreateTemplateBinding(textBox, nameof(TextBox.PlaceholderText)));
        placeholder.SetBinding(UIElement.VisibilityProperty, CreatePlaceholderVisibilityBinding(textBox));

        return placeholder;
    }

    private static ScrollViewer CreateContentElement()
    {
        return new ScrollViewer
        {
            Name = "ContentElement",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            IsTabStop = false,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    private static Border CreateInputBorder(TextBox textBox)
    {
        Border border = new()
        {
            Background = new SolidColorBrush(Colors.White),
            BorderBrush = new SolidColorBrush(Colors.Black),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 0, 8, 0),
        };

        border.SetBinding(Border.BorderBrushProperty, CreateFocusedBorderBrushBinding(textBox));

        return border;
    }

    private static Binding CreateFocusedBorderBrushBinding(TextBox textBox)
    {
        Binding binding = CreateTemplateBinding(textBox, nameof(TextBox.FocusState));
        binding.Converter = new FocusStateToBorderBrushConverter();

        return binding;
    }

    private static Binding CreateTemplateBinding(TextBox textBox, string propertyName)
    {
        return new Binding
        {
            Source = textBox,
            Path = new PropertyPath(propertyName),
            Mode = BindingMode.OneWay,
        };
    }

    private static Binding CreatePlaceholderVisibilityBinding(TextBox textBox)
    {
        Binding binding = CreateTemplateBinding(textBox, nameof(TextBox.Text));
        binding.Converter = new EmptyTextToVisibilityConverter();

        return binding;
    }
}
