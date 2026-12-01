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

    /// <summary>Minutes deducted from a day's worked time for a lunch
    /// break, once per day actually worked. 0 in every real example seen
    /// so far - flagged in PayrollCalculator's own docs as the one
    /// un-exercised assumption to confirm with Danish before relying on a
    /// nonzero value.</summary>
    public int LunchMinutesPerDay { get; init; } = 0;

    public bool IsActive { get; init; } = true;

    public int StandardDayMinutes => StandardShiftMinutes.Minutes(Shift, CustomShiftMinutes);
}
