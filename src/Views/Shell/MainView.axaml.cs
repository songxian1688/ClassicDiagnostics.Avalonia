using Avalonia.Interactivity;
using ClassicDiagnostics.Avalonia.Shell;

namespace ClassicDiagnostics.Avalonia.Views.Shell;

internal partial class MainView : ReactiveUserControl<MainViewModel>
{
    public MainView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Hides the VS Code jump info bar for this session.
    /// </summary>
    private void HandleDismissVSCodeJumpHint(object? sender, RoutedEventArgs e)
    {
        ViewModel?.DismissVSCodeJumpHint();
        e.Handled = true;
    }
}
