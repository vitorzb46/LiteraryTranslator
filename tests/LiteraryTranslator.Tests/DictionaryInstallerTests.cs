using System.Net;
using System.Security.Cryptography;
using System.Text;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class DictionaryInstallerTests : IDisposable
{
    private const string DicUrl = "https://example.test/pt_BR.dic";
    private const string AffUrl = "https://example.test/pt_BR.aff";

    private static readonly byte[] DicBytes = Encoding.UTF8.GetBytes("2\ncasa\nmundo\n");
    private static readonly byte[] AffBytes = Encoding.UTF8.GetBytes("SET UTF-8\n");

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "lt-dict-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    [Fact]
    public async Task InstallAsync_WritesBothVerifiedFilesAndReportsProgress()
    {
        var handler = Stub();
        using var http = new HttpClient(handler);
        var installer = new DictionaryInstaller(_directory, http, new[] { Entry() });
        var progress = new ListProgress();

        var result = await installer.InstallAsync("pt_BR", progress);

        Assert.True(result.Success, result.Error);
        Assert.Equal(DicBytes, await File.ReadAllBytesAsync(Path.Combine(_directory, "pt-BR.dic")));
        Assert.Equal(AffBytes, await File.ReadAllBytesAsync(Path.Combine(_directory, "pt-BR.aff")));
        Assert.Equal(DictionaryStatus.Installed, installer.GetStatus("pt"));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
        Assert.Equal(2, handler.Requests);
        Assert.Contains(1d, progress.Values);
        Assert.All(progress.Values, value => Assert.InRange(value, 0d, 1d));
    }

    [Fact]
    public async Task InstallAsync_WithHashMismatch_FailsAndCleansEverything()
    {
        var handler = Stub();
        using var http = new HttpClient(handler);
        var installer = new DictionaryInstaller(
            _directory, http, new[] { Entry(dicSha: new string('0', 64)) });

        var result = await installer.InstallAsync("pt-BR");

        Assert.False(result.Success);
        Assert.Contains("SHA-256", result.Error!);
        Assert.False(File.Exists(Path.Combine(_directory, "pt-BR.dic")));
        Assert.False(File.Exists(Path.Combine(_directory, "pt-BR.aff")));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
        Assert.Equal(DictionaryStatus.Available, installer.GetStatus("pt-BR"));
    }

    [Fact]
    public async Task InstallAsync_WithWrongSize_FailsAndCleansEverything()
    {
        var handler = Stub();
        using var http = new HttpClient(handler);
        var installer = new DictionaryInstaller(
            _directory, http, new[] { Entry(dicSize: DicBytes.Length + 1) });

        var result = await installer.InstallAsync("pt-BR");

        Assert.False(result.Success);
        Assert.Contains("tamanho", result.Error!);
        Assert.False(File.Exists(Path.Combine(_directory, "pt-BR.dic")));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void GetStatus_ReportsInstalledAvailableAndUnavailable()
    {
        using var http = new HttpClient(Stub());
        var installer = new DictionaryInstaller(_directory, http, new[] { Entry() });

        Assert.Equal(DictionaryStatus.Available, installer.GetStatus("pt_BR"));
        Assert.Equal(DictionaryStatus.Unavailable, installer.GetStatus("fr-FR"));

        Directory.CreateDirectory(_directory);
        File.WriteAllBytes(Path.Combine(_directory, "pt_BR.dic"), DicBytes);
        File.WriteAllBytes(Path.Combine(_directory, "pt_BR.aff"), AffBytes);

        Assert.Equal(DictionaryStatus.Installed, installer.GetStatus("pt"));
    }

    [Fact]
    public void Import_CopiesAValidPairToTheCanonicalNames()
    {
        Directory.CreateDirectory(_directory);
        var dicPath = Path.Combine(_directory, "incoming.dic");
        var affPath = Path.Combine(_directory, "incoming.aff");
        File.WriteAllBytes(dicPath, DicBytes);
        File.WriteAllBytes(affPath, AffBytes);

        using var http = new HttpClient(Stub());
        var installer = new DictionaryInstaller(_directory, http, new[] { Entry() });

        var result = installer.Import("pt_BR", dicPath, affPath);

        Assert.True(result.Success, result.Error);
        Assert.Equal(DicBytes, File.ReadAllBytes(Path.Combine(_directory, "pt-BR.dic")));
        Assert.Equal(AffBytes, File.ReadAllBytes(Path.Combine(_directory, "pt-BR.aff")));
        Assert.Equal(DictionaryStatus.Installed, installer.GetStatus("pt-BR"));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void Import_RejectsMissingAndEmptyFiles()
    {
        Directory.CreateDirectory(_directory);
        var emptyDic = Path.Combine(_directory, "empty.dic");
        var validAff = Path.Combine(_directory, "valid.aff");
        File.WriteAllBytes(emptyDic, Array.Empty<byte>());
        File.WriteAllBytes(validAff, AffBytes);

        using var http = new HttpClient(Stub());
        var installer = new DictionaryInstaller(_directory, http, new[] { Entry() });

        var missing = installer.Import("pt-BR", Path.Combine(_directory, "missing.dic"), validAff);
        var empty = installer.Import("pt-BR", emptyDic, validAff);

        Assert.False(missing.Success);
        Assert.Contains("não encontrado", missing.Error!);
        Assert.False(empty.Success);
        Assert.Contains("vazio", empty.Error!);
        Assert.False(File.Exists(Path.Combine(_directory, "pt-BR.dic")));
        Assert.False(File.Exists(Path.Combine(_directory, "pt-BR.aff")));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    private static StubHandler Stub() => new(new Dictionary<string, byte[]>
    {
        [DicUrl] = DicBytes,
        [AffUrl] = AffBytes
    });

    private static DictionaryEntry Entry(string? dicSha = null, long? dicSize = null) => new(
        "pt-BR",
        DicUrl,
        AffUrl,
        dicSha ?? Sha(DicBytes),
        Sha(AffBytes),
        dicSize ?? DicBytes.Length,
        AffBytes.Length,
        "test",
        "test",
        "https://example.test/license");

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private sealed class ListProgress : IProgress<double>
    {
        public List<double> Values { get; } = new();

        public void Report(double value) => Values.Add(value);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly IReadOnlyDictionary<string, byte[]> _responses;

        public StubHandler(IReadOnlyDictionary<string, byte[]> responses) => _responses = responses;

        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests++;
            var url = request.RequestUri?.AbsoluteUri ?? string.Empty;
            var response = new HttpResponseMessage(
                _responses.ContainsKey(url) ? HttpStatusCode.OK : HttpStatusCode.NotFound)
            {
                RequestMessage = request
            };

            if (response.IsSuccessStatusCode)
            {
                response.Content = new ByteArrayContent(_responses[url]);
            }

            return Task.FromResult(response);
        }
    }
}
