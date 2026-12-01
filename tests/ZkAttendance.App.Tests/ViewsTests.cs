using Avalonia.Headless.XUnit;
using ZkAttendance.App.ViewModels;
using ZkAttendance.App.Views;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.Tests;

/// <summary>Each view constructs and can be hosted in a window without
/// throwing - a compiled-binding typo or a missing xmlns would otherwise
/// only surface at runtime, so this is the cheapest real check that each
/// .axaml actually loads.</summary>
public class ViewsTests
{
    private static (EmployeeRepository, AttendancePunchRepository, HolidayDateRepository) BuildRepositories()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        return (new EmployeeRepository(connection), new AttendancePunchRepository(connection), new HolidayDateRepository(connection));
    }

    [AvaloniaFact]
    public void EmployeesView_Constructs_AndBindsWithoutThrowing()
    {
        var (employeeRepository, _, _) = BuildRepositories();
        var view = new EmployeesView { DataContext = new EmployeesViewModel(employeeRepository) };

        var window = new Avalonia.Controls.Window { Content = view };
        window.Show();

        Assert.NotNull(view.DataContext);
    }

    [AvaloniaFact]
    public void DeviceSyncView_Constructs_AndBindsWithoutThrowing()
    {
        var (employeeRepository, punchRepository, _) = BuildRepositories();
        var view = new DeviceSyncView { DataContext = new DeviceSyncViewModel(punchRepository, employeeRepository) };

        var window = new Avalonia.Controls.Window { Content = view };
        window.Show();

        Assert.NotNull(view.DataContext);
    }

    [AvaloniaFact]
    public void PayrollView_Constructs_AndBindsWithoutThrowing()
    {
        var (employeeRepository, punchRepository, holidayRepository) = BuildRepositories();
        var view = new PayrollView { DataContext = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository) };

        var window = new Avalonia.Controls.Window { Content = view };
        window.Show();

        Assert.NotNull(view.DataContext);
    }
}
