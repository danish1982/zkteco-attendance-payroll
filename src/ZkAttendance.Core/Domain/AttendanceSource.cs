namespace ZkAttendance.Core.Domain;

/// <summary>Where a punch came from - every punch is tagged, but payroll
/// calculation treats all sources identically once they're in the local
/// database.</summary>
public enum AttendanceSource
{
    ZkDevice,
    BarcodeQr,
    ManualCorrection,
}
