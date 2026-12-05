using Avalonia.Controls;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class GlossaryWindow : Window
{
    public GlossaryWindow() => InitializeComponent();

    public GlossaryWindow(GlossaryRepository glossary, long projectId) : this()
    {
        DataContext = new GlossaryViewModel(glossary, projectId);
    }
}
