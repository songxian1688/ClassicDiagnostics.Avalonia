namespace ClassicDiagnostics.Avalonia.Views.Controls;

/// <summary>
///     Version-neutral placeholder text for <see cref="TextBox"/>.
///     Avalonia 11 uses <c>TextBox.Watermark</c>; Avalonia 12 renamed it to
///     <c>PlaceholderText</c> and marked <c>Watermark</c> obsolete. Shared XAML
///     uses this attached property so neither build needs a conditional.
/// </summary>
internal sealed class TextBoxCompat
{
    public static readonly AttachedProperty<string?> PlaceholderProperty =
        AvaloniaProperty.RegisterAttached<TextBoxCompat, TextBox, string?>("Placeholder");

    static TextBoxCompat()
    {
        PlaceholderProperty.Changed.AddClassHandler<TextBox>(HandlePlaceholderChanged);
    }

    public static string? GetPlaceholder(TextBox textBox) => textBox.GetValue(PlaceholderProperty);

    public static void SetPlaceholder(TextBox textBox, string? value) => textBox.SetValue(PlaceholderProperty, value);

    private static void HandlePlaceholderChanged(TextBox textBox, AvaloniaPropertyChangedEventArgs e)
    {
        var value = e.GetNewValue<string?>();
#if AVALONIA11
        textBox.Watermark = value;
#else
        textBox.PlaceholderText = value;
#endif
    }
}
