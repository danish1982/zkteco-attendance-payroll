using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.ViewModels;

public sealed class MainViewModel
{
    public EmployeesViewModel Employees { get; }
    public DeviceSyncViewModel DeviceSync { get; }
    public PayrollViewModel Payroll { get; }

    public MainViewModel(
        EmployeeRepository employeeRepository,
        AttendancePunchRepository punchRepository,
        HolidayDateRepository holidayRepository,
        RawAttendanceRecordRepository rawRecordRepository,
        AdvanceRepository advanceRepository)
    {
        Employees = new EmployeesViewModel(employeeRepository, punchRepository, rawRecordRepository);
        DeviceSync = new DeviceSyncViewModel(punchRepository, employeeRepository, rawRecordRepository);
        Payroll = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository, advanceRepository);
    }
}
