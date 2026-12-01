using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;
using ZkAttendance.Core.Reports;

namespace ZkAttendance.App.ViewModels;

public partial class PayrollViewModel : ObservableObject
{
    private readonly EmployeeRepository _employeeRepository;
    private readonly AttendancePunchRepository _punchRepository;
    private readonly HolidayDateRepository _holidayRepository;
    private readonly AdvanceRepository _advanceRepository;

    public ObservableCollection<Employee> Employees { get; } = [];
    public ObservableCollection<DateOnly> HolidayDates { get; } = [];
    public ObservableCollection<Advance> Advances { get; } = [];

    [ObservableProperty] private Employee? _selectedEmployee;

    // Nullable DateTimeOffset?, matching Avalonia's DatePicker.SelectedDate
    // exactly, so these bind directly without a converter.
    [ObservableProperty] private DateTimeOffset? _periodStart = FirstOfThisMonth();
    [ObservableProperty] private DateTimeOffset? _periodEnd = FirstOfThisMonth().AddDays(29);
    [ObservableProperty] private DateTimeOffset? _newHolidayDate = DateTimeOffset.Now;
    [ObservableProperty] private DateTimeOffset? _newAdvanceDate = DateTimeOffset.Now;
    [ObservableProperty] private decimal _newAdvanceAmount;
    [ObservableProperty] private string? _newAdvanceNote;
    [ObservableProperty] private PayrollResult? _result;
    [ObservableProperty] private string _status = string.Empty;

    // The period actually used for the current Result - PeriodStart/
    // PeriodEnd above can keep changing after Calculate() runs, so the
    // pay slip needs its own snapshot of what was calculated.
    private DateOnly _resultPeriodStart;
    private DateOnly _resultPeriodEnd;
    private Employee? _resultEmployee;

    public PayrollViewModel(EmployeeRepository employeeRepository, AttendancePunchRepository punchRepository, HolidayDateRepository holidayRepository, AdvanceRepository advanceRepository)
    {
        _employeeRepository = employeeRepository;
        _punchRepository = punchRepository;
        _holidayRepository = holidayRepository;
        _advanceRepository = advanceRepository;
        ReloadEmployees();
    }

    // Wide window (not period-scoped) so the lists on the right aren't
    // silently limited to whatever payroll period happens to be selected -
    // same reasoning as ReloadHolidayDates already used.
    private static (DateOnly Start, DateOnly End) WideWindow() =>
        (new DateOnly(DateTime.Today.Year - 1, 1, 1), new DateOnly(DateTime.Today.Year + 1, 12, 31));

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

    partial void OnSelectedEmployeeChanged(Employee? value)
    {
        ReloadHolidayDates();
        ReloadAdvances();
    }

    private void ReloadHolidayDates()
    {
        HolidayDates.Clear();
        if (SelectedEmployee is null)
        {
            return;
        }

        var (start, end) = WideWindow();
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

    private void ReloadAdvances()
    {
        Advances.Clear();
        if (SelectedEmployee is null)
        {
            return;
        }

        var (start, end) = WideWindow();
        foreach (var advance in _advanceRepository.GetByEmployeeAndRange(SelectedEmployee.Id, start, end))
        {
            Advances.Add(advance);
        }
    }

    [RelayCommand]
    private void AddAdvance()
    {
        if (SelectedEmployee is null)
        {
            return;
        }

        if (NewAdvanceDate is null || NewAdvanceAmount <= 0)
        {
            Status = "Pick a date and enter an amount greater than 0 for the advance.";
            return;
        }

        _advanceRepository.Add(SelectedEmployee.Id, DateOnly.FromDateTime(NewAdvanceDate.Value.Date), NewAdvanceAmount, NewAdvanceNote);
        NewAdvanceAmount = 0;
        NewAdvanceNote = null;
        ReloadAdvances();
    }

    [RelayCommand]
    private void RemoveAdvance(Advance advance)
    {
        _advanceRepository.Remove(advance.Id);
        ReloadAdvances();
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

        // Advances.ToList() - a wide (not period-scoped) window already
        // loaded for the selected employee - lets CalculatePeriod itself
        // split "taken this period" from "outstanding from before".
        Result = PayrollCalculator.CalculatePeriod(SelectedEmployee, punches, start, end, holidays, advancesForEmployee: Advances.ToList());
        _resultEmployee = SelectedEmployee;
        _resultPeriodStart = start;
        _resultPeriodEnd = end;
        Status = $"Calculated for {SelectedEmployee.Name}, {start:yyyy-MM-dd} to {end:yyyy-MM-dd}.";
    }

    /// <summary>Plain method, not [RelayCommand] - same reasoning as
    /// EmployeesViewModel's Excel import/export: opening the generated PDF
    /// needs Process.Start, which stays in the View's code-behind.</summary>
    public string? GeneratePaySlip()
    {
        if (Result is null || _resultEmployee is null)
        {
            Status = "Calculate a payroll result first.";
            return null;
        }

        try
        {
            var filePath = Path.Combine(Path.GetTempPath(), $"payslip-{_resultEmployee.Name}-{_resultPeriodStart:yyyyMMdd}-{_resultPeriodEnd:yyyyMMdd}.pdf");
            PaySlipGenerator.Generate(filePath, _resultEmployee, Result, _resultPeriodStart, _resultPeriodEnd);
            Status = $"Pay slip generated: {Path.GetFileName(filePath)}.";
            return filePath;
        }
        catch (Exception ex)
        {
            Status = $"Pay slip generation failed: {ex.Message}";
            return null;
        }
    }

    /// <summary>Plain method, not [RelayCommand] - opens a dialog Window in
    /// code-behind. Re-fetches holidays/punches rather than reusing
    /// Result, since PayrollResult doesn't carry the day-by-day detail -
    /// this is exactly what AttendanceDetailBuilder exists to construct
    /// from the same inputs Calculate() already used.</summary>
    public AttendanceDetailViewModel? BuildAttendanceDetail()
    {
        if (Result is null || _resultEmployee is null)
        {
            Status = "Calculate a payroll result first.";
            return null;
        }

        var punches = _punchRepository.GetByEmployeeAndRange(_resultEmployee.Id, _resultPeriodStart, _resultPeriodEnd);
        var holidays = _holidayRepository.GetByEmployeeAndRange(_resultEmployee.Id, _resultPeriodStart, _resultPeriodEnd);
        var days = AttendanceDetailBuilder.BuildDailyBreakdown(_resultEmployee, punches, _resultPeriodStart, _resultPeriodEnd, holidays);
        return new AttendanceDetailViewModel(_resultEmployee, _resultPeriodStart, _resultPeriodEnd, days);
    }
}
