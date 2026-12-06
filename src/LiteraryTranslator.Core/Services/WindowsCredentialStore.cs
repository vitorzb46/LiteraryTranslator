using Meziantou.Framework.Win32;

// The desktop app is Windows-only (AD-003); the credential API is guarded by the OS itself.
#pragma warning disable CA1416

namespace LiteraryTranslator.Core.Services;

public sealed class WindowsCredentialStore : ICredentialStore
{
    public void Save(string target, string secret)
        => CredentialManager.WriteCredential(target, "api-key", secret, CredentialPersistence.LocalMachine);

    public string? Read(string target)
    {
        try
        {
            return CredentialManager.ReadCredential(target)?.Password;
        }
        catch
        {
            // Win32Exception when the target does not exist; no key is the normal first-run state.
            return null;
        }
    }

    public void Delete(string target) => CredentialManager.TryDeleteCredential(target);
}
