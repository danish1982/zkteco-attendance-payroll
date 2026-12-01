using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Io;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.ViewModels;

public partial class EmployeesViewModel : ObservableObject
{
    private readonly EmployeeRepository _repository;
    private readonly AttendancePunchRepository _punchRepository;
    private readonly RawAttendanceRecordRepository _rawRecordRepository;

    public ObservableCollection<Employee> Employees { get; } = [];

    [ObservableProperty] private Employee? _selectedEmployee;
    [ObservableProperty] private string _status = string.Empty;

    public EmployeeEditorViewModel Editor { get; } = new();

    public EmployeesViewModel(EmployeeRepository repository, AttendancePunchRepository punchRepository, RawAttendanceRecordRepository rawRecordRepository)
    {
        _repository = repository;
        _punchRepository = punchRepository;
        _rawRecordRepository = rawRecordRepository;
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

    /// <summary>Switching tabs doesn't re-run the constructor, so an
    /// employee imported from the device (on the Device Sync tab) or an
    /// Excel import wouldn't show up here until something triggers a
    /// reload - this is that trigger.</summary>
    [RelayCommand]
    private void Refresh() => Reload();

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
        Employee saved;
        if (employee.Id == 0)
        {
            saved = _repository.Insert(employee);
            Status = $"Added {saved.Name}.";
        }
        else
        {
            _repository.Update(employee);
            saved = employee;
            Status = $"Saved {saved.Name}.";
        }

        var backfilled = RematchCachedDeviceRecords(saved);
        if (backfilled > 0)
        {
            Status += $" Picked up {backfilled} previously-unmatched punch(es) from the device cache.";
        }

        Reload();
    }

    /// <summary>Applies any attendance records already cached locally from
    /// a past device sync (see RawAttendanceRecordRepository) that match
    /// this employee's Device Enroll Id but weren't matched to anyone at
    /// sync time - so setting the id here is enough, no need to reconnect
    /// to the device and sync again. Safe to call on every save:
    /// AttendancePunchRepository.InsertMany is idempotent.</summary>
    private int RematchCachedDeviceRecords(Employee employee)
    {
        if (string.IsNullOrWhiteSpace(employee.DeviceEnrollId))
        {
            return 0;
        }

        var cachedRecords = _rawRecordRepository.GetByDeviceUserId(employee.DeviceEnrollId);
        if (cachedRecords.Count == 0)
        {
            return 0;
        }

        var punches = cachedRecords
            .Select(r => new AttendancePunch(employee.Id, new DateTimeOffset(r.Timestamp, TimeSpan.Zero), AttendanceSource.ZkDevice))
            .ToList();
        return _punchRepository.InsertMany(punches);
    }

    /// <summary>Plain methods, not [RelayCommand] - the file picker
    /// dialog itself has to run in the View's code-behind (it needs an
    /// Avalonia TopLevel, which a ViewModel shouldn't reference), so these
    /// are called directly from there once a path has been chosen.</summary>
    public void ExportToExcel(string filePath)
    {
        try
        {
            EmployeeExcelIO.Export(filePath, _repository.GetAll());
            Status = $"Exported {Employees.Count} employee(s) to {Path.GetFileName(filePath)}.";
        }
        catch (Exception ex)
        {
            Status = $"Export failed: {ex.Message}";
        }
    }

    public void ImportFromExcel(string filePath)
    {
        try
        {
            var imported = EmployeeExcelIO.Import(filePath);
            var created = 0;
            var updated = 0;

            foreach (var employee in imported)
            {
                if (employee.Id > 0 && _repository.GetById(employee.Id) is not null)
                {
                    _repository.Update(employee);
                    updated++;
                }
                else
                {
                    _repository.Insert(employee with { Id = 0 });
                    created++;
                }
            }

            Reload();
            Status = $"Imported {created} new, updated {updated}, from {Path.GetFileName(filePath)}.";
        }
        catch (Exception ex)
        {
            Status = $"Import failed: {ex.Message}";
        }
    }
}
