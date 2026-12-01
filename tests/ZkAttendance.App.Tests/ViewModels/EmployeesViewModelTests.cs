using Microsoft.Data.Sqlite;
using ZkAttendance.App.ViewModels;
using ZkAttendance.Core.Device;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.Tests.ViewModels;

/// <summary>Plain xunit tests, no Avalonia runtime needed - these exercise
/// ViewModel logic directly against an in-memory-SQLite-backed
/// repository, same style as the Core persistence tests.</summary>
public class EmployeesViewModelTests
{
    private static EmployeesViewModel BuildViewModel(SqliteConnection connection, EmployeeRepository employeeRepository) =>
        new(employeeRepository, new AttendancePunchRepository(connection), new RawAttendanceRecordRepository(connection));

    [Fact]
    public void Save_NewEmployee_InsertsAndAppearsInTheList()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var viewModel = BuildViewModel(connection, new EmployeeRepository(connection));

        viewModel.NewCommand.Execute(null);
        viewModel.Editor.Name = "Faizan";
        viewModel.Editor.BaseMonthlySalary = 37000m;
        viewModel.SaveCommand.Execute(null);

        Assert.Single(viewModel.Employees);
        Assert.Equal("Faizan", viewModel.Employees[0].Name);
        Assert.True(viewModel.Employees[0].Id > 0);
    }

    [Fact]
    public void Save_WithoutAName_DoesNotInsert_AndSetsStatus()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var viewModel = BuildViewModel(connection, new EmployeeRepository(connection));

        viewModel.NewCommand.Execute(null);
        viewModel.SaveCommand.Execute(null);

        Assert.Empty(viewModel.Employees);
        Assert.False(string.IsNullOrEmpty(viewModel.Status));
    }

    [Fact]
    public void SelectingAnEmployee_LoadsItIntoTheEditor()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var repository = new EmployeeRepository(connection);
        repository.Insert(new Employee { Id = 0, Name = "Riaz", BaseMonthlySalary = 28000m });
        var viewModel = BuildViewModel(connection, repository);

        viewModel.SelectedEmployee = viewModel.Employees[0];

        Assert.Equal("Riaz", viewModel.Editor.Name);
        Assert.Equal(28000m, viewModel.Editor.BaseMonthlySalary);
    }

    [Fact]
    public void RefreshCommand_PicksUpEmployeesInsertedThroughAnotherRepositoryInstance()
    {
        // Mirrors the real scenario this command exists for: the Device
        // Sync tab's ImportEmployeesCommand inserts via its own
        // EmployeeRepository instance (same underlying connection), and
        // this VM's own in-memory list doesn't know until told to refresh.
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var viewModel = BuildViewModel(connection, new EmployeeRepository(connection));
        Assert.Empty(viewModel.Employees);

        new EmployeeRepository(connection).Insert(new Employee { Id = 0, Name = "Imported", BaseMonthlySalary = 0m });

        viewModel.RefreshCommand.Execute(null);

        Assert.Single(viewModel.Employees);
        Assert.Equal("Imported", viewModel.Employees[0].Name);
    }

    [Fact]
    public void Save_EmployeeWithDeviceEnrollId_BackfillsPunchesFromTheRawRecordCache()
    {
        // Mirrors the real scenario: a past device sync pulled a punch for
        // device user "101" before any Employee had that Device Enroll
        // Id, so it was cached but never matched. Saving an employee with
        // that id now should pick it up immediately - no device needed.
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var punchRepository = new AttendancePunchRepository(connection);
        var rawRecordRepository = new RawAttendanceRecordRepository(connection);
        rawRecordRepository.InsertMany([new RawAttendanceRecord("101", new DateTime(2026, 1, 5, 10, 0, 0), 0, 0)]);

        var viewModel = new EmployeesViewModel(new EmployeeRepository(connection), punchRepository, rawRecordRepository);
        viewModel.NewCommand.Execute(null);
        viewModel.Editor.Name = "Faizan";
        viewModel.Editor.BaseMonthlySalary = 30000m;
        viewModel.Editor.DeviceEnrollId = "101";
        viewModel.SaveCommand.Execute(null);

        var savedEmployee = viewModel.Employees[0];
        var punches = punchRepository.GetByEmployeeAndRange(savedEmployee.Id, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        Assert.Single(punches);
        Assert.Contains("1 previously-unmatched", viewModel.Status);
    }

    [Fact]
    public void ExportThenImportFromExcel_RoundTripsAndUpdatesExistingEmployeeById()
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"employees-vm-test-{Guid.NewGuid():N}.xlsx");
        try
        {
            var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
            var repository = new EmployeeRepository(connection);
            var faizan = repository.Insert(new Employee { Id = 0, Name = "Faizan", BaseMonthlySalary = 30000m });
            var viewModel = BuildViewModel(connection, repository);

            viewModel.ExportToExcel(filePath);
            Assert.Contains(Path.GetFileName(filePath), viewModel.Status);

            // Simulate Danish bumping the salary in Excel directly, then
            // re-importing - should UPDATE the existing row (same Id),
            // not create a duplicate.
            EmployeeExcelIOBump(filePath, faizan.Id, 35000m);
            viewModel.ImportFromExcel(filePath);

            Assert.Single(viewModel.Employees);
            Assert.Equal(35000m, viewModel.Employees[0].BaseMonthlySalary);
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }

    [Fact]
    public void ImportFromExcel_RowWithNoMatchingId_InsertsAsNewEmployee()
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"employees-vm-test-{Guid.NewGuid():N}.xlsx");
        try
        {
            var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
            var viewModel = BuildViewModel(connection, new EmployeeRepository(connection));

            Core.Io.EmployeeExcelIO.Export(filePath, [new Employee { Id = 0, Name = "New Hire", BaseMonthlySalary = 15000m }]);
            viewModel.ImportFromExcel(filePath);

            Assert.Single(viewModel.Employees);
            Assert.Equal("New Hire", viewModel.Employees[0].Name);
            Assert.True(viewModel.Employees[0].Id > 0);
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }

    private static void EmployeeExcelIOBump(string filePath, int employeeId, decimal newSalary)
    {
        using var workbook = new ClosedXML.Excel.XLWorkbook(filePath);
        var sheet = workbook.Worksheets.First();
        var row = 2;
        while (!sheet.Cell(row, 1).IsEmpty())
        {
            if (sheet.Cell(row, 1).GetValue<int>() == employeeId)
            {
                sheet.Cell(row, 5).Value = newSalary;
            }
            row++;
        }
        workbook.SaveAs(filePath);
    }
}
