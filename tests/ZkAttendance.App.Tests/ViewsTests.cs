using Avalonia.Headless.XUnit;
using ZkAttendance.App.ViewModels;
using ZkAttendance.App.Views;
using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.Tests;

/// <summary>Each view constructs and can be hosted in a window without
/// throwing - a compiled-binding typo or a missing xmlns would otherwise
/// only surface at runtime, so this is the cheapest real check that each
/// .axaml actually loads.</summary>
public class ViewsTests
{
    private static (EmployeeRepository, AttendancePunchRepository, HolidayDateRepository, RawAttendanceRecordRepository, AdvanceRepository) BuildRepositories()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        return (
            new EmployeeRepository(connection),
            new AttendancePunchRepository(connection),
            new HolidayDateRepository(connection),
            new RawAttendanceRecordRepository(connection),
            new AdvanceRepository(connection));
    }

    [AvaloniaFact]
    public void EmployeesView_Constructs_AndBindsWithoutThrowing()
    {
        var (employeeRepository, punchRepository, _, rawRecordRepository, _) = BuildRepositories();
        var view = new EmployeesView { DataContext = new EmployeesViewModel(employeeRepository, punchRepository, rawRecordRepository) };

        var window = new Avalonia.Controls.Window { Content = view };
        window.Show();

        Assert.NotNull(view.DataContext);
    }

    [AvaloniaFact]
    public void DeviceSyncView_Constructs_AndBindsWithoutThrowing()
    {
        var (employeeRepository, punchRepository, _, rawRecordRepository, _) = BuildRepositories();
        var view = new DeviceSyncView { DataContext = new DeviceSyncViewModel(punchRepository, employeeRepository, rawRecordRepository) };

        var window = new Avalonia.Controls.Window { Content = view };
        window.Show();

        Assert.NotNull(view.DataContext);
    }

    [AvaloniaFact]
    public void PayrollView_Constructs_AndBindsWithoutThrowing()
    {
        var (employeeRepository, punchRepository, holidayRepository, _, advanceRepository) = BuildRepositories();
        var view = new PayrollView { DataContext = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository, advanceRepository) };

        var window = new Avalonia.Controls.Window { Content = view };
        window.Show();

        Assert.NotNull(view.DataContext);
    }

    [AvaloniaFact]
    public void AttendanceDetailWindow_Constructs_AndBindsWithoutThrowing()
    {
        var employee = new Employee { Id = 1, Name = "Test", BaseMonthlySalary = 10000m };
        var days = new[]
        {
            new AttendanceDayDetail(new DateOnly(2026, 1, 1), false, true, null, null, 2, 660, true, 100m),
        };
        var window = new AttendanceDetailWindow
        {
            DataContext = new AttendanceDetailViewModel(employee, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1), days),
        };
        window.Show();

        Assert.NotNull(window.DataContext);
    }
}
