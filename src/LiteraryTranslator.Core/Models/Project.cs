namespace LiteraryTranslator.Core.Models;

public sealed class Project
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SourceLanguage { get; set; } = string.Empty;
    public string TargetLanguage { get; set; } = string.Empty;
    public SegmentationMode Segmentation { get; set; } = SegmentationMode.Paragraphs;
    public string FixedContext { get; set; } = string.Empty;
    public int AutoSaveDebounceMs { get; set; } = 1500;
    public string Theme { get; set; } = "System";
    public double TmThreshold { get; set; } = 0.70;
    public double GlossaryThreshold { get; set; } = 0.85;
    public string CurrencySymbol { get; set; } = string.Empty;
    public long LastChapterId { get; set; }
    public long LastSegmentId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
