using System.Net;
using System.Text;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class MyMemoryTests : IDisposable
{
    private sealed class StubHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        public string Json { get; set; } = """{"responseData":{"translatedText":"Olá"},"responseStatus":200}""";

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public Uri? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastRequest = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(Status)
            {
                Content = new StringContent(Json, Encoding.UTF8, "application/json")
            });
        }
    }

    private readonly TestDatabase _test = new();
    private readonly AppSettingsRepository _settings;
    private DateTimeOffset _now = new(2026, 12, 6, 23, 0, 0, TimeSpan.FromHours(-3));

    public MyMemoryTests()
    {
        _settings = new AppSettingsRepository(_test.Db);
    }

    public void Dispose() => _test.Dispose();

    private MyMemoryQuota Quota() => new(_settings, () => _now);

    [Fact]
    public void Quota_UsesTheLimitForTheEmailPresence()
    {
        var quota = Quota();

        Assert.Equal(5_000, quota.LimitFor(null));
        Assert.Equal(50_000, quota.LimitFor("me@example.com"));
    }

    [Fact]
    public void Quota_ResetsAtLocalMidnight()
    {
        var quota = Quota();

        Assert.True(quota.TryConsume(null, 4_999, out _));
        Assert.False(quota.TryConsume(null, 2, out var error));
        Assert.Contains("Limite", error);

        _now = new DateTimeOffset(2026, 12, 7, 0, 1, 0, TimeSpan.FromHours(-3));
        Assert.Equal(5_000, quota.Remaining(null));
        Assert.True(quota.TryConsume(null, 1, out _));
    }

    [Fact]
    public void Quota_WarnsAtEightyPercent()
    {
        var quota = Quota();

        Assert.True(quota.TryConsume(null, 4_000, out _));
        Assert.True(quota.IsWarning(null));
        Assert.False(quota.IsWarning("me@example.com"));
    }

    [Fact]
    public async Task Client_SendsTheQueryAndParsesTheTranslation()
    {
        var handler = new StubHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.mymemory.translated.net/") };
        var client = new MyMemoryClient(http, Quota(), () => "me@example.com", "en", "pt-BR");

        var result = await client.TranslateAsync("Hello world.");

        Assert.True(result.Success);
        Assert.Equal("Olá", result.Target);
        var query = Uri.UnescapeDataString(handler.LastRequest!.Query);
        Assert.Contains("q=Hello world.", query);
        Assert.Contains("langpair=en|pt-BR", query);
        Assert.Contains("de=me@example.com", query);
    }

    [Fact]
    public async Task Client_RejectsQueriesOver500BytesWithoutCallingTheServer()
    {
        var handler = new StubHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.mymemory.translated.net/") };
        var quota = Quota();
        var client = new MyMemoryClient(http, quota, () => null, "en", "pt-BR");

        var result = await client.TranslateAsync(string.Concat(Enumerable.Repeat("ção", 200)));

        Assert.False(result.Success);
        Assert.Contains("500 bytes", result.Error);
        Assert.Equal(0, handler.Calls);
        Assert.Equal(0, quota.UsedToday());
    }

    [Fact]
    public async Task Client_RefundsTheQuotaWhenTheServerFails()
    {
        var handler = new StubHandler { Status = HttpStatusCode.InternalServerError };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.mymemory.translated.net/") };
        var quota = Quota();
        var client = new MyMemoryClient(http, quota, () => null, "en", "pt-BR");

        var result = await client.TranslateAsync("Hello world.");

        Assert.False(result.Success);
        Assert.Equal(0, quota.UsedToday());
    }

    [Fact]
    public void Quota_RefundDecreasesTheUsedCharacters()
    {
        var quota = Quota();
        Assert.True(quota.TryConsume(null, 100, out _));

        quota.Refund(100);

        Assert.Equal(0, quota.UsedToday());
    }

    [Fact]
    public async Task Client_ChargesCharactersNotBytes()
    {
        var handler = new StubHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.mymemory.translated.net/") };
        var quota = Quota();
        var client = new MyMemoryClient(http, quota, () => null, "en", "pt-BR");

        await client.TranslateAsync(string.Concat(Enumerable.Repeat("ção", 100)));

        Assert.Equal(300, quota.UsedToday());
    }

    [Fact]
    public async Task Client_DoesNotCallHttpWhenTheQuotaIsExhausted()
    {
        var quota = Quota();
        Assert.True(quota.TryConsume(null, 5_000, out _));

        var handler = new StubHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.mymemory.translated.net/") };
        var client = new MyMemoryClient(http, quota, () => null, "en", "pt-BR");

        var result = await client.TranslateAsync("Hello.");

        Assert.False(result.Success);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Client_ReportsHttpFailure()
    {
        var handler = new StubHandler { Status = HttpStatusCode.BadGateway };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.mymemory.translated.net/") };
        var client = new MyMemoryClient(http, Quota(), () => null, "en", "pt-BR");

        var result = await client.TranslateAsync("Hello.");

        Assert.False(result.Success);
        Assert.Equal("MyMemory respondeu HTTP 502.", result.Error);
    }
}
