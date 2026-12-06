namespace LiteraryTranslator.Core.Services;

/// <summary>AD-003: API keys live in the Windows Credential Manager, never in SQLite.</summary>
public interface ICredentialStore
{
    void Save(string target, string secret);

    string? Read(string target);

    void Delete(string target);
}
