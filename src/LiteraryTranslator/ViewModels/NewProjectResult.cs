using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.ViewModels;

public sealed record NewProjectResult(
    string Name,
    string SourceLanguage,
    string TargetLanguage,
    SegmentationMode Segmentation,
    string FixedContext,
    long? ReuseGlossaryFromProjectId,
    long? ReuseTmFromProjectId,
    IReadOnlyList<string> ImportFiles);
