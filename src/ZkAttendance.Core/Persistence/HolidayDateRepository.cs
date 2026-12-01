using Microsoft.Data.Sqlite;

namespace ZkAttendance.Core.Persistence;

public sealed class HolidayDateRepository(SqliteConnection connection)
{
    /// <summary>Marks one date as an approved paid holiday for this
    /// employee. Idempotent - re-adding the same (employee, date) pair is
    /// silently ignored thanks to the UNIQUE constraint.</summary>
    public void Add(int employeeId, DateOnly date)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO HolidayDates (EmployeeId, Date) VALUES (@EmployeeId, @Date);";
        command.Parameters.AddWithValue("@EmployeeId", employeeId);
        command.Parameters.AddWithValue("@Date", date.ToString("yyyy-MM-dd"));
        command.ExecuteNonQuery();
    }

    public void Remove(int employeeId, DateOnly date)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM HolidayDates WHERE EmployeeId = @EmployeeId AND Date = @Date;";
        command.Parameters.AddWithValue("@EmployeeId", employeeId);
        command.Parameters.AddWithValue("@Date", date.ToString("yyyy-MM-dd"));
        command.ExecuteNonQuery();
    }

    /// <summary>Feeds directly into PayrollCalculator.CalculatePeriod's
    /// holidayDatesForEmployee parameter. "yyyy-MM-dd" sorts/compares
    /// correctly as plain text, so the range filter can run in SQL here
    /// (unlike punch timestamps, there's no offset to worry about).</summary>
    public IReadOnlySet<DateOnly> GetByEmployeeAndRange(int employeeId, DateOnly start, DateOnly end)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT Date FROM HolidayDates WHERE EmployeeId = @EmployeeId AND Date >= @Start AND Date <= @End;";
        command.Parameters.AddWithValue("@EmployeeId", employeeId);
        command.Parameters.AddWithValue("@Start", start.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("@End", end.ToString("yyyy-MM-dd"));
        using var reader = command.ExecuteReader();

        var dates = new HashSet<DateOnly>();
        while (reader.Read())
        {
            dates.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd"));
        }
        return dates;
    }
}
