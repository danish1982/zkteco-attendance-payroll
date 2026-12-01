using CommunityToolkit.Mvvm.ComponentModel;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.App.ViewModels;

/// <summary>Mutable, bindable form backing one Employee record (which is
/// itself immutable - records don't make good two-way binding targets).
/// LoadFrom/ToEmployee are the only translation points to/from the domain
/// type.</summary>
public partial class EmployeeEditorViewModel : ObservableObject
{
    [ObservableProperty] private int _id;
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string? _deviceEnrollId;
    [ObservableProperty] private string? _attendanceCode;
    [ObservableProperty] private decimal _baseMonthlySalary;
    [ObservableProperty] private StandardShift _shift = StandardShift.ElevenHours;

    /// <summary>decimal, not int, purely so it binds directly to
    /// Avalonia's NumericUpDown.Value (which is decimal?) without a
    /// converter - ToEmployee() truncates it back to int minutes.</summary>
    [ObservableProperty] private decimal? _customShiftMinutes;
    [ObservableProperty] private EmployeeCategory _category = EmployeeCategory.Regular;
    [ObservableProperty] private decimal _lunchAllowancePerDay;
    [ObservableProperty] private decimal _transportAllowancePerDay;
    [ObservableProperty] private decimal _breakfastAllowancePerDay;
    [ObservableProperty] private decimal _dinnerAllowancePerDay;
    [ObservableProperty] private bool _isActive = true;

    public IReadOnlyList<StandardShift> ShiftOptions { get; } = Enum.GetValues<StandardShift>();
    public IReadOnlyList<EmployeeCategory> CategoryOptions { get; } = Enum.GetValues<EmployeeCategory>();

    /// <summary>Resets the form, either to a blank new-employee state
    /// (employee: null) or to the given employee's current values.</summary>
    public void LoadFrom(Employee? employee)
    {
        var e = employee ?? new Employee { Id = 0, Name = string.Empty, BaseMonthlySalary = 0m };

        Id = e.Id;
        Name = e.Name;
        DeviceEnrollId = e.DeviceEnrollId;
        AttendanceCode = e.AttendanceCode;
        BaseMonthlySalary = e.BaseMonthlySalary;
        Shift = e.Shift;
        CustomShiftMinutes = e.CustomShiftMinutes;
        Category = e.Category;
        LunchAllowancePerDay = e.LunchAllowancePerDay;
        TransportAllowancePerDay = e.TransportAllowancePerDay;
        BreakfastAllowancePerDay = e.BreakfastAllowancePerDay;
        DinnerAllowancePerDay = e.DinnerAllowancePerDay;
        IsActive = e.IsActive;
    }

    public Employee ToEmployee() => new()
    {
        Id = Id,
        Name = Name,
        DeviceEnrollId = string.IsNullOrWhiteSpace(DeviceEnrollId) ? null : DeviceEnrollId,
        AttendanceCode = string.IsNullOrWhiteSpace(AttendanceCode) ? null : AttendanceCode,
        BaseMonthlySalary = BaseMonthlySalary,
        Shift = Shift,
        CustomShiftMinutes = Shift == StandardShift.Custom ? (int?)CustomShiftMinutes : null,
        Category = Category,
        LunchAllowancePerDay = LunchAllowancePerDay,
        TransportAllowancePerDay = TransportAllowancePerDay,
        BreakfastAllowancePerDay = BreakfastAllowancePerDay,
        DinnerAllowancePerDay = DinnerAllowancePerDay,
        IsActive = IsActive,
    };
}
