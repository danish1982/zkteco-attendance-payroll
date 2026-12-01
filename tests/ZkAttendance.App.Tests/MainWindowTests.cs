using Avalonia.Headless.XUnit;
using ZkAttendance.App.ViewModels;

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

    [AvaloniaFact]
    public void Window_HasThreeTabs_EachWithANonNullDataContext()
    {
        var window = new MainWindow();
        window.Show();

        var viewModel = Assert.IsType<MainViewModel>(window.DataContext);
        Assert.NotNull(viewModel.Employees);
        Assert.NotNull(viewModel.DeviceSync);
        Assert.NotNull(viewModel.Payroll);
    }
}
