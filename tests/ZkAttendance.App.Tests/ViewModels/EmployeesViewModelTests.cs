using ZkAttendance.App.ViewModels;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.Tests.ViewModels;

/// <summary>Plain xunit tests, no Avalonia runtime needed - these exercise
/// ViewModel logic directly against an in-memory-SQLite-backed
/// repository, same style as the Core persistence tests.</summary>
public class EmployeesViewModelTests
{
    [Fact]
    public void Save_NewEmployee_InsertsAndAppearsInTheList()
    {
        var connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
        var viewModel = new EmployeesViewModel(new EmployeeRepository(connection));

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
        var viewModel = new EmployeesViewModel(new EmployeeRepository(connection));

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
        repository.Insert(new Core.Domain.Employee { Id = 0, Name = "Riaz", BaseMonthlySalary = 28000m });
        var viewModel = new EmployeesViewModel(repository);

        viewModel.SelectedEmployee = viewModel.Employees[0];

        Assert.Equal("Riaz", viewModel.Editor.Name);
        Assert.Equal(28000m, viewModel.Editor.BaseMonthlySalary);
    }
}
