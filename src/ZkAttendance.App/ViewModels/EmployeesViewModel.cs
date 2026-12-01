using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.ViewModels;

public partial class EmployeesViewModel : ObservableObject
{
    private readonly EmployeeRepository _repository;

    public ObservableCollection<Employee> Employees { get; } = [];

    [ObservableProperty] private Employee? _selectedEmployee;
    [ObservableProperty] private string _status = string.Empty;

    public EmployeeEditorViewModel Editor { get; } = new();

    public EmployeesViewModel(EmployeeRepository repository)
    {
        _repository = repository;
        Reload();
    }

    private void Reload()
    {
        Employees.Clear();
        foreach (var employee in _repository.GetAll())
        {
            Employees.Add(employee);
        }
    }

    partial void OnSelectedEmployeeChanged(Employee? value) => Editor.LoadFrom(value);

    [RelayCommand]
    private void New()
    {
        SelectedEmployee = null;
        Editor.LoadFrom(null);
    }

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Editor.Name))
        {
            Status = "Name is required.";
            return;
        }

        var employee = Editor.ToEmployee();
        if (employee.Id == 0)
        {
            var inserted = _repository.Insert(employee);
            Status = $"Added {inserted.Name}.";
        }
        else
        {
            _repository.Update(employee);
            Status = $"Saved {employee.Name}.";
        }

        Reload();
    }
}
