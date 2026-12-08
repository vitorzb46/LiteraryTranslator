using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S4-1..6: provider configuration with the API key written to the Windows Credential Manager and
/// only a mask exposed afterwards; the key never reaches SQLite.
/// </summary>
public sealed class ProviderService
{
    public const string TargetPrefix = "LiteraryTranslator/";
    public const string Mask = "••••••";

    private readonly LlmProviderRepository _providers;
    private readonly ICredentialStore _credentials;

    public ProviderService(LlmProviderRepository providers, ICredentialStore credentials)
    {
        _providers = providers;
        _credentials = credentials;
    }

    public IReadOnlyList<LlmProvider> GetAll() => _providers.GetAll();

    public LlmProvider? GetActive() => _providers.GetActive();

    public LlmProvider? Get(long id) => _providers.Get(id);

    /// <summary>
    /// Saves the provider and, when an API key is supplied, writes it to the credential store. The
    /// key is not retained by the service or persisted in the database.
    /// </summary>
    public bool Save(LlmProvider provider, string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(provider.Name) ||
            string.IsNullOrWhiteSpace(provider.Endpoint) ||
            string.IsNullOrWhiteSpace(provider.Model))
        {
            return false;
        }

        provider.Name = provider.Name.Trim();
        provider.Endpoint = provider.Endpoint.Trim();
        provider.Model = provider.Model.Trim();

        var duplicate = _providers.GetByName(provider.Name);
        if (duplicate is not null && duplicate.Id != provider.Id)
        {
            return false;
        }

        // The Credential Manager target is case-insensitive: names differing only in case would
        // share (and overwrite/delete) the same key, so reject them.
        var caseDuplicate = _providers.GetAll().FirstOrDefault(other =>
            other.Id != provider.Id &&
            string.Equals(other.Name, provider.Name, StringComparison.OrdinalIgnoreCase));
        if (caseDuplicate is not null)
        {
            return false;
        }

        var existing = provider.Id == 0 ? null : _providers.Get(provider.Id);
        if (provider.Id == 0)
        {
            _providers.Create(provider);
        }
        else
        {
            _providers.Update(provider);
        }

        // Renaming the provider must move the credential, not orphan it under the old target.
        if (existing is not null &&
            !string.Equals(existing.Name, provider.Name, StringComparison.Ordinal) &&
            !string.Equals(existing.Name, provider.Name, StringComparison.OrdinalIgnoreCase))
        {
            var oldTarget = TargetPrefix + existing.Name;
            var oldKey = _credentials.Read(oldTarget);
            if (!string.IsNullOrEmpty(oldKey))
            {
                _credentials.Save(TargetPrefix + provider.Name, oldKey);
            }

            _credentials.Delete(oldTarget);
        }

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            _credentials.Save(TargetPrefix + provider.Name, apiKey);
        }

        if (provider.IsActive)
        {
            _providers.SetActive(provider.Id);
        }

        return true;
    }

    public void SetActive(long id) => _providers.SetActive(id);

    /// <summary>Used by the translation pipeline to call the provider; never shown in the UI.</summary>
    public string? GetApiKey(LlmProvider provider) => _credentials.Read(TargetPrefix + provider.Name);

    public bool HasKey(LlmProvider provider)
        => !string.IsNullOrEmpty(_credentials.Read(TargetPrefix + provider.Name));

    public string MaskedKey(LlmProvider provider) => HasKey(provider) ? Mask : string.Empty;

    public void Delete(LlmProvider provider)
    {
        // Use the persisted name: the in-memory object may have been renamed/stale.
        var stored = _providers.Get(provider.Id);
        _providers.Delete(provider.Id);
        _credentials.Delete(TargetPrefix + (stored?.Name ?? provider.Name));
    }
}
