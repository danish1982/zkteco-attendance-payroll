using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.ViewModels;

public partial class PayrollViewModel : ObservableObject
{
    private readonly EmployeeRepository _employeeRepository;
    private readonly AttendancePunchRepository _punchRepository;
    private readonly HolidayDateRepository _holidayRepository;

    public ObservableCollection<Employee> Employees { get; } = [];
    public ObservableCollection<DateOnly> HolidayDates { get; } = [];

    [ObservableProperty] private Employee? _selectedEmployee;

    // Nullable DateTimeOffset?, matching Avalonia's DatePicker.SelectedDate
    // exactly, so these bind directly without a converter.
    [ObservableProperty] private DateTimeOffset? _periodStart = FirstOfThisMonth();
    [ObservableProperty] private DateTimeOffset? _periodEnd = FirstOfThisMonth().AddDays(29);
    [ObservableProperty] private DateTimeOffset? _newHolidayDate = DateTimeOffset.Now;
    [ObservableProperty] private PayrollResult? _result;
    [ObservableProperty] private string _status = string.Empty;

    public PayrollViewModel(EmployeeRepository employeeRepository, AttendancePunchRepository punchRepository, HolidayDateRepository holidayRepository)
    {
        _employeeRepository = employeeRepository;
        _punchRepository = punchRepository;
        _holidayRepository = holidayRepository;
        ReloadEmployees();
    }

    private static DateTimeOffset FirstOfThisMonth()
    {
        var today = DateTime.Today;
        return new DateTimeOffset(new DateTime(today.Year, today.Month, 1), TimeSpan.Zero);
    }

    [RelayCommand]
    private void ReloadEmployees()
    {
        var previouslySelectedId = SelectedEmployee?.Id;
        Employees.Clear();
        foreach (var employee in _employeeRepository.GetAll(activeOnly: true))
        {
            Employees.Add(employee);
        }
        SelectedEmployee = Employees.FirstOrDefault(e => e.Id == previouslySelectedId) ?? Employees.FirstOrDefault();
    }

    partial void OnSelectedEmployeeChanged(Employee? value) => ReloadHolidayDates();

    private void ReloadHolidayDates()
    {
        HolidayDates.Clear();
        if (SelectedEmployee is null)
        {
            return;
        }

        // A wide window so the holiday list isn't silently scoped to
        // whatever period happens to be selected right now.
        var start = new DateOnly(DateTime.Today.Year - 1, 1, 1);
        var end = new DateOnly(DateTime.Today.Year + 1, 12, 31);
        foreach (var date in _holidayRepository.GetByEmployeeAndRange(SelectedEmployee.Id, start, end).OrderBy(d => d))
        {
            HolidayDates.Add(date);
        }
    }

    [RelayCommand]
    private void AddHolidayDate()
    {
        if (SelectedEmployee is null)
        {
            return;
        }

        if (NewHolidayDate is null)
        {
            return;
        }

        _holidayRepository.Add(SelectedEmployee.Id, DateOnly.FromDateTime(NewHolidayDate.Value.Date));
        ReloadHolidayDates();
    }

    [RelayCommand]
    private void RemoveHolidayDate(DateOnly date)
    {
        if (SelectedEmployee is null)
        {
            return;
        }

        _holidayRepository.Remove(SelectedEmployee.Id, date);
        ReloadHolidayDates();
    }

    [RelayCommand]
    private void Calculate()
    {
        if (SelectedEmployee is null)
        {
            Status = "Select an employee first.";
            return;
        }

        if (PeriodStart is null || PeriodEnd is null)
        {
            Status = "Pick a period start and end date first.";
            return;
        }

        var start = DateOnly.FromDateTime(PeriodStart.Value.Date);
        var end = DateOnly.FromDateTime(PeriodEnd.Value.Date);
        if (end < start)
        {
            Status = "Period end must be on or after period start.";
            return;
        }

        var punches = _punchRepository.GetByEmployeeAndRange(SelectedEmployee.Id, start, end);
        var holidays = _holidayRepository.GetByEmployeeAndRange(SelectedEmployee.Id, start, end);

        Result = PayrollCalculator.CalculatePeriod(SelectedEmployee, punches, start, end, holidays);
        Status = $"Calculated for {SelectedEmployee.Name}, {start:yyyy-MM-dd} to {end:yyyy-MM-dd}.";
    }
}
