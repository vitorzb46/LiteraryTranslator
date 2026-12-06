namespace LiteraryTranslator.Core.Models;

public sealed class LlmProvider
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public double InputPricePerMillion { get; set; }
    public double OutputPricePerMillion { get; set; }
}
