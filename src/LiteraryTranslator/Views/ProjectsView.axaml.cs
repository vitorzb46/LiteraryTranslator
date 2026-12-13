using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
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

        var dialog = new NewProjectWindow(viewModel.GetOtherProjects(), viewModel.Dictionaries);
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

    private async void OnImportDictionary(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectsViewModel viewModel)
        {
            return;
        }

        var tag = viewModel.DictionaryLanguageTag;
        if (string.IsNullOrWhiteSpace(tag))
        {
            viewModel.DictionaryMessage = "Crie um projeto para escolher o idioma do dicionário.";
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Importar dicionário Hunspell",
            AllowMultiple = true,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Dicionário Hunspell (.dic/.aff)")
                {
                    Patterns = new[] { "*.dic", "*.aff" }
                }
            }
        });

        string? dicPath = null;
        string? affPath = null;
        foreach (var file in files)
        {
            var path = file.TryGetLocalPath();
            if (path is null)
            {
                continue;
            }

            if (path.EndsWith(".dic", StringComparison.OrdinalIgnoreCase))
            {
                dicPath ??= path;
            }
            else if (path.EndsWith(".aff", StringComparison.OrdinalIgnoreCase))
            {
                affPath ??= path;
            }
        }

        if (dicPath is null || affPath is null)
        {
            viewModel.DictionaryMessage = "Selecione um arquivo .dic e um arquivo .aff.";
            viewModel.CanRetryDictionary = false;
            return;
        }

        viewModel.ImportDictionary(tag, dicPath, affPath);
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
        if (DataContext is not ProjectsViewModel viewModel)
        {
            return;
        }

        if (viewModel.IsConfirmingDelete)
        {
            if (e.Key is Key.Enter or Key.Return)
            {
                // The confirmation overlay owns Enter; confirming must not open the project.
                viewModel.ConfirmDeleteCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                viewModel.CancelDeleteCommand.Execute(null);
                e.Handled = true;
            }

            return;
        }

        if (viewModel.SelectedProject is null)
        {
            return;
        }

        if (e.Key is Key.Enter or Key.Return)
        {
            viewModel.OpenSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Delete)
        {
            // Delete asks for confirmation instead of removing the project immediately.
            viewModel.RequestDelete(viewModel.SelectedProject);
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
