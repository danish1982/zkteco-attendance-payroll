using System.Globalization;
using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Persistence;

public sealed class AdvanceRepository(SqliteConnection connection)
{
    /// <summary>Inserts a new advance and returns it with the database-
    /// assigned Id. Unlike HolidayDates there's no natural unique key here
    /// - the same employee can take more than one advance on the same
    /// date/amount - so removal is by Id, not by value.</summary>
    public Advance Add(int employeeId, DateOnly date, decimal amount, string? note)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Advances (EmployeeId, Date, Amount, Note) VALUES (@EmployeeId, @Date, @Amount, @Note);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("@EmployeeId", employeeId);
        command.Parameters.AddWithValue("@Date", date.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("@Amount", amount.ToString(CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("@Note", note ?? (object)DBNull.Value);
        var newId = (long)command.ExecuteScalar()!;
        return new Advance((int)newId, employeeId, date, amount, note);
    }

    public void Remove(int id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Advances WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", id);
        command.ExecuteNonQuery();
    }

    /// <summary>Feeds directly into PayrollCalculator.CalculatePeriod's
    /// advancesForEmployee parameter - pass a wide window (not just the
    /// current payroll period) so it can tell "taken this period" apart
    /// from "outstanding from before this period" itself.</summary>
    public IReadOnlyList<Advance> GetByEmployeeAndRange(int employeeId, DateOnly start, DateOnly end)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT Id, EmployeeId, Date, Amount, Note FROM Advances WHERE EmployeeId = @EmployeeId AND Date >= @Start AND Date <= @End ORDER BY Date;";
        command.Parameters.AddWithValue("@EmployeeId", employeeId);
        command.Parameters.AddWithValue("@Start", start.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("@End", end.ToString("yyyy-MM-dd"));
        using var reader = command.ExecuteReader();

        var advances = new List<Advance>();
        while (reader.Read())
        {
            advances.Add(new Advance(
                reader.GetInt32(0),
                reader.GetInt32(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd"),
                decimal.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                reader.IsDBNull(4) ? null : reader.GetString(4)));
        }
        return advances;
    }
}
