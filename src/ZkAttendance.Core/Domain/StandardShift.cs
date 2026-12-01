namespace ZkAttendance.Core.Domain;

/// <summary>The three shift-length presets confirmed from Danish's own real
/// payroll spreadsheet templates (filenames "...11_hours", "...full_shift",
/// "...half_shift") - a custom minute value is also supported per employee
/// for anyone who doesn't fit one of these three.</summary>
public enum StandardShift
{
    HalfShift,   // 360 minutes (6 hours)
    ElevenHours, // 660 minutes (11 hours)
    FullShift,   // 720 minutes (12 hours)
    Custom,
}

public static class StandardShiftMinutes
{
    public static int Minutes(StandardShift shift, int? customMinutes = null) => shift switch
    {
        StandardShift.HalfShift => 360,
        StandardShift.ElevenHours => 660,
        StandardShift.FullShift => 720,
        StandardShift.Custom => customMinutes ?? throw new ArgumentException("Custom shift requires customMinutes."),
        _ => throw new ArgumentOutOfRangeException(nameof(shift)),
    };
}
