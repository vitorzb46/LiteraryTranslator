using Avalonia.Controls;
using Avalonia.Interactivity;

namespace LiteraryTranslator.Views;

public partial class ProjectPreferencesWindow : Window
{
    public ProjectPreferencesWindow() => InitializeComponent();

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
