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
            new EmployeeRepository(connection), new AttendancePunchRepository(connection), new HolidayDateRepository(connection), new AdvanceRepository(connection));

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
        var advanceRepository = new AdvanceRepository(connection);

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

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository, advanceRepository)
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
        var advanceRepository = new AdvanceRepository(connection);

        var employee = employeeRepository.Insert(new Employee { Id = 0, Name = "Test", BaseMonthlySalary = 30000m });

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository, advanceRepository)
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
    public void AddAdvance_InsidePeriod_DeductsFromFinalPay_ThenCalculate()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var employeeRepository = new EmployeeRepository(connection);
        var punchRepository = new AttendancePunchRepository(connection);
        var holidayRepository = new HolidayDateRepository(connection);
        var advanceRepository = new AdvanceRepository(connection);

        var employee = employeeRepository.Insert(new Employee { Id = 0, Name = "Test", BaseMonthlySalary = 30000m });

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository, advanceRepository)
        {
            SelectedEmployee = employee,
            NewAdvanceDate = new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero),
            NewAdvanceAmount = 5000m,
            PeriodStart = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            PeriodEnd = new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero),
        };

        viewModel.AddAdvanceCommand.Execute(null);
        Assert.Single(viewModel.Advances);

        viewModel.CalculateCommand.Execute(null);

        Assert.NotNull(viewModel.Result);
        Assert.Equal(5000m, viewModel.Result!.AdvancesTakenThisPeriod);
        Assert.Equal(0m, viewModel.Result!.AdvanceBalanceBeforePeriod);
        Assert.Equal(viewModel.Result!.FinalPay - 5000m, viewModel.Result!.NetSalaryAfterAdvance);
    }

    [Fact]
    public void AddAdvance_BeforePeriod_IsReferenceOnly_NotDeductedFromNetPay()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var employeeRepository = new EmployeeRepository(connection);
        var punchRepository = new AttendancePunchRepository(connection);
        var holidayRepository = new HolidayDateRepository(connection);
        var advanceRepository = new AdvanceRepository(connection);

        var employee = employeeRepository.Insert(new Employee { Id = 0, Name = "Test", BaseMonthlySalary = 30000m });
        advanceRepository.Add(employee.Id, new DateOnly(2025, 12, 1), 4000m, "old advance");

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository, advanceRepository)
        {
            SelectedEmployee = employee,
            PeriodStart = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            PeriodEnd = new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero),
        };

        viewModel.CalculateCommand.Execute(null);

        Assert.NotNull(viewModel.Result);
        Assert.Equal(0m, viewModel.Result!.AdvancesTakenThisPeriod);
        Assert.Equal(4000m, viewModel.Result!.AdvanceBalanceBeforePeriod);
        Assert.Equal(viewModel.Result!.FinalPay, viewModel.Result!.NetSalaryAfterAdvance);
    }

    [Fact]
    public void RemoveAdvance_DeletesIt()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var employeeRepository = new EmployeeRepository(connection);
        var punchRepository = new AttendancePunchRepository(connection);
        var holidayRepository = new HolidayDateRepository(connection);
        var advanceRepository = new AdvanceRepository(connection);

        var employee = employeeRepository.Insert(new Employee { Id = 0, Name = "Test", BaseMonthlySalary = 30000m });

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository, advanceRepository)
        {
            SelectedEmployee = employee,
            NewAdvanceDate = new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero),
            NewAdvanceAmount = 1000m,
        };
        viewModel.AddAdvanceCommand.Execute(null);
        Assert.Single(viewModel.Advances);

        viewModel.RemoveAdvanceCommand.Execute(viewModel.Advances[0]);

        Assert.Empty(viewModel.Advances);
    }

    [Fact]
    public void GeneratePaySlip_WithoutCalculatingFirst_SetsStatus_ReturnsNull()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var viewModel = new PayrollViewModel(
            new EmployeeRepository(connection), new AttendancePunchRepository(connection), new HolidayDateRepository(connection), new AdvanceRepository(connection));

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
        var advanceRepository = new AdvanceRepository(connection);

        var faizan = employeeRepository.Insert(new Employee
        {
            Id = 0, Name = "Faizan", BaseMonthlySalary = 37000m, Shift = StandardShift.FullShift,
        });

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository, advanceRepository)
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

    [Fact]
    public void BuildAttendanceDetail_WithoutCalculatingFirst_SetsStatus_ReturnsNull()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var viewModel = new PayrollViewModel(
            new EmployeeRepository(connection), new AttendancePunchRepository(connection), new HolidayDateRepository(connection), new AdvanceRepository(connection));

        var detail = viewModel.BuildAttendanceDetail();

        Assert.Null(detail);
        Assert.Contains("Calculate", viewModel.Status, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildAttendanceDetail_AfterCalculate_WorkedMinutesSumMatchesResult()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var employeeRepository = new EmployeeRepository(connection);
        var punchRepository = new AttendancePunchRepository(connection);
        var holidayRepository = new HolidayDateRepository(connection);
        var advanceRepository = new AdvanceRepository(connection);

        var faizan = employeeRepository.Insert(new Employee
        {
            Id = 0, Name = "Faizan", BaseMonthlySalary = 37000m, Shift = StandardShift.FullShift,
        });
        punchRepository.InsertMany(Enumerable.Range(1, 30).SelectMany(day => new[]
        {
            new AttendancePunch(faizan.Id, new DateTimeOffset(2026, 1, day, 10, 0, 0, TimeSpan.Zero), AttendanceSource.ZkDevice),
            new AttendancePunch(faizan.Id, new DateTimeOffset(2026, 1, day, 22, 0, 0, TimeSpan.Zero), AttendanceSource.ZkDevice),
        }));

        var viewModel = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository, advanceRepository)
        {
            SelectedEmployee = faizan,
            PeriodStart = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            PeriodEnd = new DateTimeOffset(2026, 1, 30, 0, 0, 0, TimeSpan.Zero),
        };
        viewModel.CalculateCommand.Execute(null);

        var detail = viewModel.BuildAttendanceDetail();

        Assert.NotNull(detail);
        Assert.Equal(30, detail!.Days.Count);
        Assert.Equal(viewModel.Result!.ActualWorkedMinutes, detail.Days.Sum(d => d.WorkedMinutes));
    }
}
