using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.ViewModels;

public sealed class MainViewModel
{
    public EmployeesViewModel Employees { get; }
    public DeviceSyncViewModel DeviceSync { get; }
    public PayrollViewModel Payroll { get; }

    public MainViewModel(EmployeeRepository employeeRepository, AttendancePunchRepository punchRepository, HolidayDateRepository holidayRepository)
    {
        Employees = new EmployeesViewModel(employeeRepository);
        DeviceSync = new DeviceSyncViewModel(punchRepository, employeeRepository);
        Payroll = new PayrollViewModel(employeeRepository, punchRepository, holidayRepository);
    }
}
