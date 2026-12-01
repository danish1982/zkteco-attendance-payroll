using Avalonia.Controls;
using Microsoft.Data.Sqlite;
using ZkAttendance.App.ViewModels;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App;

public partial class MainWindow : Window
{
    /// <summary>Design-time/test-only constructor - a throwaway in-memory
    /// database, never touches disk. The real app always goes through the
    /// SqliteConnection overload below (see App.axaml.cs).</summary>
    public MainWindow() : this(ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:"))
    {
    }

    public MainWindow(SqliteConnection connection)
    {
        InitializeComponent();

        var employeeRepository = new EmployeeRepository(connection);
        var punchRepository = new AttendancePunchRepository(connection);
        var holidayRepository = new HolidayDateRepository(connection);
        var rawRecordRepository = new RawAttendanceRecordRepository(connection);
        var advanceRepository = new AdvanceRepository(connection);

        DataContext = new MainViewModel(employeeRepository, punchRepository, holidayRepository, rawRecordRepository, advanceRepository);
    }
}
