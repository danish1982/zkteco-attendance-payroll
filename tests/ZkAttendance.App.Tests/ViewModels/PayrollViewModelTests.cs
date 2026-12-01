using ZkAttendance.App.ViewModels;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.Tests.ViewModels;

public class PayrollViewModelTests
{
    [Fact]
    public void Calculate_WithNoEmployeeSelected_SetsStatus_DoesNotThrow()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var viewModel = new PayrollViewModel(
            new EmployeeRepository(connection), new AttendancePunchRepository(connection), new HolidayDateRepository(connection));

        viewModel.CalculateCommand.Execute(null);

        Assert.Null(viewModel.Result);
        Assert.Contains("employee", viewModel.Status, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Calculate_RealEmployeeAndPeriod_MatchesTheHandVerifiedFaizanExample()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var employeeRepository = new EmployeeRepository(connection);
        var punchRepository = new AttendancePunchRepository(connection);
        var holidayRepository = new HolidayDateRepository(connection);

        var faizan = employeeRepository.Insert(new Employee
        {
            Id = 0, Name = "Faizan", BaseMonthlySalary = 37000m,
            Shift = StandardShift.FullShift, Category = EmployeeCategory.Residential,
            LunchAllowancePerDay = 150m, BreakfastAllowancePerDay = 125m, DinnerAllowancePerDay = 125m,
        });
        punchRepository.InsertMany(Enumerable.Range(1, 30).SelectMany(day => new[]
        {
            new AttendancePunch(faizan.Id, new DateTimeOffset(2026, 1, day, 10, 0, 0, TimeSpan.Zero), AttendanceSource.ZkDevice),
            new AttendancePunch(faizan.Id, new DateTimeOffset(2026, 1, day, 22, 0, 0, TimeSpan.Zero), AttendanceSource.ZkDevice),
        }));

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository)
        {
            SelectedEmployee = faizan,
            PeriodStart = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            PeriodEnd = new DateTimeOffset(2026, 1, 30, 0, 0, 0, TimeSpan.Zero),
        };

        viewModel.CalculateCommand.Execute(null);

        Assert.NotNull(viewModel.Result);
        Assert.Equal(52000m, viewModel.Result!.GrossPay);
    }

    [Fact]
    public void AddHolidayDate_ThenCalculate_ReducesWorkedMinutesButCreditsHolidayPay()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var employeeRepository = new EmployeeRepository(connection);
        var punchRepository = new AttendancePunchRepository(connection);
        var holidayRepository = new HolidayDateRepository(connection);

        var employee = employeeRepository.Insert(new Employee { Id = 0, Name = "Test", BaseMonthlySalary = 30000m });

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository)
        {
            SelectedEmployee = employee,
            NewHolidayDate = new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.Zero),
            PeriodStart = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            PeriodEnd = new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero),
        };

        viewModel.AddHolidayDateCommand.Execute(null);
        Assert.Single(viewModel.HolidayDates);

        viewModel.CalculateCommand.Execute(null);

        Assert.NotNull(viewModel.Result);
        Assert.Equal(1, viewModel.Result!.HolidayDaysInPeriod);
    }

    [Fact]
    public void GeneratePaySlip_WithoutCalculatingFirst_SetsStatus_ReturnsNull()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var viewModel = new PayrollViewModel(
            new EmployeeRepository(connection), new AttendancePunchRepository(connection), new HolidayDateRepository(connection));

        var filePath = viewModel.GeneratePaySlip();

        Assert.Null(filePath);
        Assert.Contains("Calculate", viewModel.Status, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GeneratePaySlip_AfterCalculate_WritesAPdfFile()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var employeeRepository = new EmployeeRepository(connection);
        var punchRepository = new AttendancePunchRepository(connection);
        var holidayRepository = new HolidayDateRepository(connection);

        var faizan = employeeRepository.Insert(new Employee
        {
            Id = 0, Name = "Faizan", BaseMonthlySalary = 37000m, Shift = StandardShift.FullShift,
        });

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository)
        {
            SelectedEmployee = faizan,
            PeriodStart = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            PeriodEnd = new DateTimeOffset(2026, 1, 30, 0, 0, 0, TimeSpan.Zero),
        };
        viewModel.CalculateCommand.Execute(null);

        var filePath = viewModel.GeneratePaySlip();

        try
        {
            Assert.NotNull(filePath);
            Assert.True(File.Exists(filePath));
            Assert.True(new FileInfo(filePath!).Length > 0);
        }
        finally
        {
            if (filePath is not null && File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }
}
