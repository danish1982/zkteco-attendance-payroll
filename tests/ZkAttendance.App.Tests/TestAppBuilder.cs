using Avalonia;
using Avalonia.Headless;
using ZkAttendance.App;

[assembly: AvaloniaTestApplication(typeof(ZkAttendance.App.Tests.TestAppBuilder))]

namespace ZkAttendance.App.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
