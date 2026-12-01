namespace LiteraryTranslator.Core.Models;

public sealed class GlossaryEntry
{
    public long Id { get; set; }
    public long ProjectId { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
}
