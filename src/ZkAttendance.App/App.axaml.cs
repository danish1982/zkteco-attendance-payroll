using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // A real, persistent file next to the executable - everything
            // the UI shows comes from this database, not an in-memory one
            // (that's only ever used by tests/the designer, via
            // MainWindow's parameterless constructor).
            var dbPath = Path.Combine(AppContext.BaseDirectory, "attendance.db");
            var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(dbPath);
            desktop.MainWindow = new MainWindow(connection);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
