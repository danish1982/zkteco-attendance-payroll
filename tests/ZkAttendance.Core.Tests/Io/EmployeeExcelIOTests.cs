using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Io;

namespace ZkAttendance.Core.Tests.Io;

public class EmployeeExcelIOTests : IDisposable
{
    private readonly string _filePath = Path.Combine(Path.GetTempPath(), $"employees-test-{Guid.NewGuid():N}.xlsx");

    public void Dispose()
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }
    }

    [Fact]
    public void ExportThenImport_RoundTripsEveryField()
    {
        var employees = new[]
        {
            new Employee
            {
                Id = 7, Name = "Faizan", DeviceEnrollId = "101", AttendanceCode = "CARD-9",
                BaseMonthlySalary = 37000m, Shift = StandardShift.FullShift, Category = EmployeeCategory.Residential,
                LunchAllowancePerDay = 150m, TransportAllowancePerDay = 0m,
                BreakfastAllowancePerDay = 125m, DinnerAllowancePerDay = 125m, IsActive = true,
            },
            new Employee
            {
                Id = 9, Name = "Inactive Example", BaseMonthlySalary = 20000m,
                Shift = StandardShift.Custom, CustomShiftMinutes = 480, IsActive = false,
            },
        };

        EmployeeExcelIO.Export(_filePath, employees);
        var imported = EmployeeExcelIO.Import(_filePath);

        Assert.Equal(2, imported.Count);
        Assert.Equal(employees[0], imported[0]);
        Assert.Equal(employees[1], imported[1]);
    }

    [Fact]
    public void Import_BlankOptionalFields_ComeBackNull()
    {
        var employee = new Employee { Id = 0, Name = "No Device Id", BaseMonthlySalary = 10000m };

        EmployeeExcelIO.Export(_filePath, [employee]);
        var imported = EmployeeExcelIO.Import(_filePath);

        Assert.Single(imported);
        Assert.Null(imported[0].DeviceEnrollId);
        Assert.Null(imported[0].AttendanceCode);
        Assert.Null(imported[0].CustomShiftMinutes);
    }

    [Fact]
    public void Import_StopsAtTheFirstBlankRow()
    {
        var employees = new[]
        {
            new Employee { Id = 1, Name = "A", BaseMonthlySalary = 10000m },
            new Employee { Id = 2, Name = "B", BaseMonthlySalary = 10000m },
        };

        EmployeeExcelIO.Export(_filePath, employees);
        var imported = EmployeeExcelIO.Import(_filePath);

        Assert.Equal(2, imported.Count);
    }
}
