using Avalonia.Headless.XUnit;

namespace ZkAttendance.App.Tests;

public class MainWindowTests
{
    [AvaloniaFact]
    public void Window_Constructs_WithoutThrowing()
    {
        var window = new MainWindow();
        window.Show();

        Assert.NotNull(window);
    }
}
