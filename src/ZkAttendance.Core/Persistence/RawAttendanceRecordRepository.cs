using System.Globalization;
using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Device;

namespace ZkAttendance.Core.Persistence;

/// <summary>Caches every attendance record pulled off the device, matched
/// to an Employee or not - so a record whose DeviceUserId has no Employee
/// yet isn't lost (see DeviceSyncViewModel), and so working offline doesn't
/// depend on reconnecting to the device again once an Employee's Device
/// Enroll Id is set later.</summary>
public sealed class RawAttendanceRecordRepository(SqliteConnection connection)
{
    /// <summary>Idempotent via the UNIQUE constraint - re-syncing the same
    /// device log (it's never cleared by this app) just re-inserts nothing
    /// new.</summary>
    public void InsertMany(IEnumerable<RawAttendanceRecord> records)
    {
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT OR IGNORE INTO RawAttendanceRecords (DeviceUserId, PunchTime, Status, PunchType) VALUES (@DeviceUserId, @PunchTime, @Status, @PunchType);";

        var deviceUserIdParam = command.Parameters.Add("@DeviceUserId", SqliteType.Text);
        var punchTimeParam = command.Parameters.Add("@PunchTime", SqliteType.Text);
        var statusParam = command.Parameters.Add("@Status", SqliteType.Integer);
        var punchTypeParam = command.Parameters.Add("@PunchType", SqliteType.Integer);

        foreach (var record in records)
        {
            deviceUserIdParam.Value = record.DeviceUserId;
            punchTimeParam.Value = record.Timestamp.ToString("o", CultureInfo.InvariantCulture);
            statusParam.Value = (int)record.Status;
            punchTypeParam.Value = (int)record.PunchType;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    /// <summary>Feeds the re-match pass that runs when an employee's
    /// Device Enroll Id is set/changed (see EmployeesViewModel.Save).</summary>
    public IReadOnlyList<RawAttendanceRecord> GetByDeviceUserId(string deviceUserId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DeviceUserId, PunchTime, Status, PunchType FROM RawAttendanceRecords WHERE DeviceUserId = @DeviceUserId;";
        command.Parameters.AddWithValue("@DeviceUserId", deviceUserId);
        using var reader = command.ExecuteReader();

        var records = new List<RawAttendanceRecord>();
        while (reader.Read())
        {
            records.Add(new RawAttendanceRecord(
                reader.GetString(0),
                DateTime.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                (byte)reader.GetInt32(2),
                (byte)reader.GetInt32(3)));
        }
        return records;
    }
}
