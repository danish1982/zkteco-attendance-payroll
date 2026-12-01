using System.Globalization;
using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Persistence;

public sealed class EmployeeRepository(SqliteConnection connection)
{
    /// <summary>Inserts a new employee and returns it with the database-
    /// assigned Id (the Id on the passed-in record is ignored).</summary>
    public Employee Insert(Employee employee)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Employees
                (Name, DeviceEnrollId, AttendanceCode, BaseMonthlySalary, Shift, CustomShiftMinutes,
                 Category, LunchAllowancePerDay, TransportAllowancePerDay, BreakfastAllowancePerDay,
                 DinnerAllowancePerDay, IsActive)
            VALUES
                (@Name, @DeviceEnrollId, @AttendanceCode, @BaseMonthlySalary, @Shift, @CustomShiftMinutes,
                 @Category, @LunchAllowancePerDay, @TransportAllowancePerDay, @BreakfastAllowancePerDay,
                 @DinnerAllowancePerDay, @IsActive);
            SELECT last_insert_rowid();
            """;
        BindParameters(command, employee);
        var newId = (long)command.ExecuteScalar()!;
        return employee with { Id = (int)newId };
    }

    public void Update(Employee employee)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            UPDATE Employees SET
                Name = @Name, DeviceEnrollId = @DeviceEnrollId, AttendanceCode = @AttendanceCode,
                BaseMonthlySalary = @BaseMonthlySalary, Shift = @Shift, CustomShiftMinutes = @CustomShiftMinutes,
                Category = @Category, LunchAllowancePerDay = @LunchAllowancePerDay,
                TransportAllowancePerDay = @TransportAllowancePerDay, BreakfastAllowancePerDay = @BreakfastAllowancePerDay,
                DinnerAllowancePerDay = @DinnerAllowancePerDay, IsActive = @IsActive
            WHERE Id = @Id;
            """;
        BindParameters(command, employee);
        command.Parameters.AddWithValue("@Id", employee.Id);
        command.ExecuteNonQuery();
    }

    public Employee? GetById(int id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Employees WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? MapEmployee(reader) : null;
    }

    public IReadOnlyList<Employee> GetAll(bool activeOnly = false)
    {
        using var command = connection.CreateCommand();
        command.CommandText = activeOnly
            ? "SELECT * FROM Employees WHERE IsActive = 1 ORDER BY Name;"
            : "SELECT * FROM Employees ORDER BY Name;";
        using var reader = command.ExecuteReader();

        var employees = new List<Employee>();
        while (reader.Read())
        {
            employees.Add(MapEmployee(reader));
        }
        return employees;
    }

    private static void BindParameters(SqliteCommand command, Employee employee)
    {
        command.Parameters.AddWithValue("@Name", employee.Name);
        command.Parameters.AddWithValue("@DeviceEnrollId", employee.DeviceEnrollId ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("@AttendanceCode", employee.AttendanceCode ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("@BaseMonthlySalary", employee.BaseMonthlySalary.ToString(CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("@Shift", employee.Shift.ToString());
        command.Parameters.AddWithValue("@CustomShiftMinutes", employee.CustomShiftMinutes ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("@Category", employee.Category.ToString());
        command.Parameters.AddWithValue("@LunchAllowancePerDay", employee.LunchAllowancePerDay.ToString(CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("@TransportAllowancePerDay", employee.TransportAllowancePerDay.ToString(CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("@BreakfastAllowancePerDay", employee.BreakfastAllowancePerDay.ToString(CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("@DinnerAllowancePerDay", employee.DinnerAllowancePerDay.ToString(CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("@IsActive", employee.IsActive ? 1 : 0);
    }

    private static Employee MapEmployee(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt32(reader.GetOrdinal("Id")),
        Name = reader.GetString(reader.GetOrdinal("Name")),
        DeviceEnrollId = reader.IsDBNull(reader.GetOrdinal("DeviceEnrollId")) ? null : reader.GetString(reader.GetOrdinal("DeviceEnrollId")),
        AttendanceCode = reader.IsDBNull(reader.GetOrdinal("AttendanceCode")) ? null : reader.GetString(reader.GetOrdinal("AttendanceCode")),
        BaseMonthlySalary = decimal.Parse(reader.GetString(reader.GetOrdinal("BaseMonthlySalary")), CultureInfo.InvariantCulture),
        Shift = Enum.Parse<StandardShift>(reader.GetString(reader.GetOrdinal("Shift"))),
        CustomShiftMinutes = reader.IsDBNull(reader.GetOrdinal("CustomShiftMinutes")) ? null : reader.GetInt32(reader.GetOrdinal("CustomShiftMinutes")),
        Category = Enum.Parse<EmployeeCategory>(reader.GetString(reader.GetOrdinal("Category"))),
        LunchAllowancePerDay = decimal.Parse(reader.GetString(reader.GetOrdinal("LunchAllowancePerDay")), CultureInfo.InvariantCulture),
        TransportAllowancePerDay = decimal.Parse(reader.GetString(reader.GetOrdinal("TransportAllowancePerDay")), CultureInfo.InvariantCulture),
        BreakfastAllowancePerDay = decimal.Parse(reader.GetString(reader.GetOrdinal("BreakfastAllowancePerDay")), CultureInfo.InvariantCulture),
        DinnerAllowancePerDay = decimal.Parse(reader.GetString(reader.GetOrdinal("DinnerAllowancePerDay")), CultureInfo.InvariantCulture),
        IsActive = reader.GetInt32(reader.GetOrdinal("IsActive")) != 0,
    };
}
