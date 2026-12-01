using Avalonia.Controls;
using Avalonia.Interactivity;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class ProjectsView : UserControl
{
    public ProjectsView() => InitializeComponent();

    private async void OnNewProjectClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectsViewModel viewModel)
        {
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var dialog = new NewProjectWindow(viewModel.GetOtherProjects());
        var result = await dialog.ShowDialog<NewProjectResult?>(owner);
        if (result is not null)
        {
            viewModel.CreateProject(result);
        }
    }

    private void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectsViewModel viewModel)
        {
            viewModel.OpenSelected();
        }
    }
}
