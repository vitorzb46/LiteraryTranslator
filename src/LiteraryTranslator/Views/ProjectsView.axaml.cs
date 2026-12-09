using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class ProjectsView : UserControl
{
    public ProjectsView()
    {
        InitializeComponent();
        // Tunnel so the ListBox does not swallow Enter before the view sees it.
        AddHandler(KeyDownEvent, OnProjectsKeyDown, RoutingStrategies.Tunnel);
    }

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

    private void OnProjectsDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is ProjectsViewModel viewModel)
        {
            viewModel.OpenSelected();
        }
    }

    private void OnProjectsKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return
            && DataContext is ProjectsViewModel { SelectedProject: not null } viewModel)
        {
            viewModel.OpenSelected();
            e.Handled = true;
        }
    }

    private void OnProjectContextOpening(object? sender, CancelEventArgs e)
    {
        if (sender is ContextMenu { DataContext: Project project } && DataContext is ProjectsViewModel viewModel)
        {
            viewModel.SelectedProject = project;
        }
    }

    private async void OnEditProject(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectsViewModel viewModel)
        {
            return;
        }

        var project = (sender as MenuItem)?.DataContext as Project ?? viewModel.SelectedProject;
        if (project is null || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var window = new ProjectPreferencesWindow
        {
            DataContext = viewModel.CreateSettings(project),
            Title = "Editar projeto"
        };
        await window.ShowDialog(owner);
        viewModel.Reload();
    }

    private void OnDeleteProjectRequest(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectsViewModel viewModel)
        {
            return;
        }

        var project = (sender as MenuItem)?.DataContext as Project ?? viewModel.SelectedProject;
        if (project is not null)
        {
            viewModel.RequestDelete(project);
        }
    }
}
