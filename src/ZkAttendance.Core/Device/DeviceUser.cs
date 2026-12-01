namespace ZkAttendance.Core.Device;

/// <summary>One enrolled user as read off the device's own user list
/// (pyzk's get_users()). Uid is always present; UserId (the real
/// enrollment/badge id used elsewhere, e.g. in attendance records) is
/// only present on some record formats and may be blank even then - see
/// EffectiveId.</summary>
public sealed record DeviceUser(int Uid, string? UserId, string Name)
{
    /// <summary>The id to match against Employee.DeviceEnrollId - prefers
    /// UserId (the real enrollment id) but falls back to the numeric Uid
    /// when that's blank, mirroring the same fallback
    /// AttendanceRecordParser needed for this device's attendance
    /// records (confirmed: this device leaves UserId blank entirely and
    /// only populates Uid).</summary>
    public string EffectiveId => string.IsNullOrEmpty(UserId) ? Uid.ToString() : UserId;
}
