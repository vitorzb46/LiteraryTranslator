using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using LiteraryTranslator;

[assembly: AvaloniaTestApplication(typeof(LiteraryTranslator.HeadlessTests.TestAppBuilder))]

namespace LiteraryTranslator.HeadlessTests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
