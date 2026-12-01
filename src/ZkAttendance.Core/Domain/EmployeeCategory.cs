namespace ZkAttendance.Core.Domain;

/// <summary>Descriptive only - AllowanceCalculator never branches on this, it
/// just totals whatever allowance fields are actually set on the employee.
/// Residential (live-in) employees typically get Breakfast/Dinner and no
/// Transport; regular employees typically get Transport and no
/// Breakfast/Dinner - but that's all just data entry per employee.</summary>
public enum EmployeeCategory
{
    Regular,
    Residential,
}
