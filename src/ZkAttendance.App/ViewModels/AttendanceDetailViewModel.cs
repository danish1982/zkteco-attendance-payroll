using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Reports;

namespace ZkAttendance.App.ViewModels;

/// <summary>Backs the small dialog that shows an employee exactly how
/// their salary for a period was worked out, day by day - built once from
/// an already-calculated PayrollViewModel.Result, never recalculated here.</summary>
public partial class AttendanceDetailViewModel : ObservableObject
{
    private readonly Employee _employee;
    private readonly DateOnly _periodStart;
    private readonly DateOnly _periodEnd;

    public Employee Employee => _employee;
    public DateOnly PeriodStart => _periodStart;
    public DateOnly PeriodEnd => _periodEnd;
    public ObservableCollection<AttendanceDayDetail> Days { get; }

    [ObservableProperty] private string _status = string.Empty;

    public AttendanceDetailViewModel(Employee employee, DateOnly periodStart, DateOnly periodEnd, IReadOnlyList<AttendanceDayDetail> days)
    {
        _employee = employee;
        _periodStart = periodStart;
        _periodEnd = periodEnd;
        Days = new ObservableCollection<AttendanceDayDetail>(days);
    }

    /// <summary>Plain method, not [RelayCommand] - same reasoning as
    /// PayrollViewModel.GeneratePaySlip: opening the generated PDF needs
    /// Process.Start, which stays in the View's code-behind.</summary>
    public string? GeneratePdf()
    {
        try
        {
            var filePath = Path.Combine(Path.GetTempPath(), $"attendance-detail-{_employee.Name}-{_periodStart:yyyyMMdd}-{_periodEnd:yyyyMMdd}.pdf");
            AttendanceDetailGenerator.Generate(filePath, _employee, _periodStart, _periodEnd, Days.ToList());
            Status = $"Attendance detail generated: {Path.GetFileName(filePath)}.";
            return filePath;
        }
        catch (Exception ex)
        {
            Status = $"Attendance detail generation failed: {ex.Message}";
            return null;
        }
    }
}
