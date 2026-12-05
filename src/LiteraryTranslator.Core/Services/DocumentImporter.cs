namespace LiteraryTranslator.Core.Services;

public sealed record ImportResult(bool Success, string? Text, string? Error)
{
    public static ImportResult Ok(string text) => new(true, text, null);

    public static ImportResult Fail(string error) => new(false, null, error);
}

public static class DocumentImporter
{
    /// <summary>Dispatches by extension: .txt is plain text, .docx converts runs to inline tags.</summary>
    public static ImportResult Read(string path)
    {
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".txt" => ReadTxt(path),
            ".docx" => DocxImporter.ReadDocx(path),
            _ => ImportResult.Fail("Formato não suportado. Use .txt ou .docx.")
        };
    }

    public static ImportResult ReadTxt(string path)
    {
        if (!File.Exists(path))
        {
            return ImportResult.Fail("Arquivo não encontrado.");
        }

        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception exception)
        {
            return ImportResult.Fail($"Não foi possível ler o arquivo: {exception.Message}");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return ImportResult.Fail("O arquivo está vazio.");
        }

        // A .txt is plain text: literal angle brackets must not become tags downstream.
        return ImportResult.Ok(InlineTags.Escape(text));
    }
}
