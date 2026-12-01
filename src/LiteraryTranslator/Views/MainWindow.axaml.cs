using Avalonia.Controls;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (DataContext is MainWindowViewModel { CurrentView: EditorViewModel editor })
        {
            editor.FlushNow();
        }

        base.OnClosing(e);
    }
}
