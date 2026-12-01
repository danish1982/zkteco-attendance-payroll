namespace ZkAttendance.Core.Domain;

public sealed record Employee
{
    public required int Id { get; init; }
    public required string Name { get; init; }

    /// <summary>The ZKTeco device's own internal user id for this employee -
    /// null if they're not enrolled on the fingerprint device (e.g. barcode/
    /// QR card only).</summary>
    public string? DeviceEnrollId { get; init; }

    /// <summary>The code encoded on this employee's printed barcode/QR
    /// attendance card - null if they don't have one.</summary>
    public string? AttendanceCode { get; init; }

    /// <summary>The monthly salary figure before holiday pay is added -
    /// matches the "Salary" row in Danish's own spreadsheets.</summary>
    public required decimal BaseMonthlySalary { get; init; }

    public StandardShift Shift { get; init; } = StandardShift.ElevenHours;

    /// <summary>Only used when Shift == StandardShift.Custom.</summary>
    public int? CustomShiftMinutes { get; init; }

    public EmployeeCategory Category { get; init; } = EmployeeCategory.Regular;

    /// <summary>Daily cash allowances, paid by AllowanceCalculator only for
    /// days this employee was actually present (confirmed by Danish) - not
    /// absent or holiday days. All default to 0 so any combination is just
    /// per-employee data entry rather than hardcoded by category (e.g.
    /// transport varies Rs 200/300 per employee even within "regular").</summary>
    public decimal LunchAllowancePerDay { get; init; } = 0m;
    public decimal TransportAllowancePerDay { get; init; } = 0m;
    public decimal BreakfastAllowancePerDay { get; init; } = 0m;
    public decimal DinnerAllowancePerDay { get; init; } = 0m;

    public bool IsActive { get; init; } = true;

    public int StandardDayMinutes => StandardShiftMinutes.Minutes(Shift, CustomShiftMinutes);
}
