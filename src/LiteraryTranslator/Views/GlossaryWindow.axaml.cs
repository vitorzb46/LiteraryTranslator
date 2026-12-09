using Avalonia.Controls;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class GlossaryWindow : Window
{
    public GlossaryWindow() => InitializeComponent();

    public GlossaryWindow(
        GlossaryRepository glossary,
        long projectId,
        string? source = null,
        string? target = null) : this()
    {
        var viewModel = new GlossaryViewModel(glossary, projectId);
        DataContext = viewModel;
        if (source is not null || target is not null)
        {
            viewModel.StartNew(source, target);
        }
    }
}
