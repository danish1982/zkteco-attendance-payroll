using System.Globalization;
using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Persistence;

public sealed class AttendancePunchRepository(SqliteConnection connection)
{
    /// <summary>Bulk-inserts punches inside one transaction (a real device
    /// sync can be tens of thousands of rows - the ZKTeco TX628 Danish is
    /// targeting already has 75,000+ log entries, so row-by-row without a
    /// transaction would be far too slow). Idempotent: re-syncing the same
    /// punch (same employee, time, and source) is silently ignored thanks
    /// to the UNIQUE constraint, so polling the device repeatedly is safe.
    /// Returns how many rows were newly inserted (not already present) -
    /// callers that re-run this defensively on every save (see
    /// EmployeesViewModel's device-cache re-match) use this to tell the
    /// user whether anything actually new was picked up.</summary>
    public int InsertMany(IEnumerable<AttendancePunch> punches)
    {
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT OR IGNORE INTO AttendancePunches (EmployeeId, PunchTime, Source) VALUES (@EmployeeId, @PunchTime, @Source);";

        var employeeIdParam = command.Parameters.Add("@EmployeeId", SqliteType.Integer);
        var punchTimeParam = command.Parameters.Add("@PunchTime", SqliteType.Text);
        var sourceParam = command.Parameters.Add("@Source", SqliteType.Text);

        var inserted = 0;
        foreach (var punch in punches)
        {
            employeeIdParam.Value = punch.EmployeeId;
            punchTimeParam.Value = punch.PunchTime.ToString("o", CultureInfo.InvariantCulture);
            sourceParam.Value = punch.Source.ToString();
            inserted += command.ExecuteNonQuery();
        }

        transaction.Commit();
        return inserted;
    }

    /// <summary>All punches for one employee whose calendar date falls
    /// within [start, end] (inclusive), chronologically ordered. Filters by
    /// date in C# after fetching the employee's rows, rather than trusting
    /// lexical string comparison on the round-trip offset format.</summary>
    public IReadOnlyList<AttendancePunch> GetByEmployeeAndRange(int employeeId, DateOnly start, DateOnly end)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EmployeeId, PunchTime, Source FROM AttendancePunches WHERE EmployeeId = @EmployeeId;";
        command.Parameters.AddWithValue("@EmployeeId", employeeId);
        using var reader = command.ExecuteReader();

        var punches = new List<AttendancePunch>();
        while (reader.Read())
        {
            var punchTime = DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            var date = DateOnly.FromDateTime(punchTime.Date);
            if (date >= start && date <= end)
            {
                punches.Add(new AttendancePunch(
                    reader.GetInt32(0),
                    punchTime,
                    Enum.Parse<AttendanceSource>(reader.GetString(2))));
            }
        }

        punches.Sort((a, b) => a.PunchTime.CompareTo(b.PunchTime));
        return punches;
    }
}
