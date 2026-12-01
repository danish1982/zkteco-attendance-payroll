namespace ZkAttendance.Core.Device;

/// <summary>The device's own reported capacity/usage counters (from
/// CMD_GET_FREE_SIZES) - mainly useful as a cross-check: if
/// GetAttendanceLogsAsync parses a wildly different record count than
/// Records here, that's a strong signal AttendanceRecordFormat is set
/// wrong for this device.</summary>
public sealed record DeviceSizes(
    int Users,
    int Fingers,
    int Records,
    int Cards,
    int FingersCapacity,
    int UsersCapacity,
    int RecordsCapacity,
    int FingersAvailable,
    int UsersAvailable,
    int RecordsAvailable);
