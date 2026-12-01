using Microsoft.Data.Sqlite;

namespace ZkAttendance.Core.Persistence;

/// <summary>Creates the three tables the Core domain needs, idempotently.
/// No migration framework - this app has no installed base yet, so
/// CREATE TABLE IF NOT EXISTS is enough; a real migration story can be
/// added later if the schema needs to change under existing data.
///
/// Money fields are stored as TEXT (not REAL) to avoid floating-point
/// rounding on payroll figures - decimal.ToString/Parse round-trips
/// exactly. PunchTime is stored as a round-trip ("o") ISO 8601 string so
/// the offset survives exactly; HolidayDates.Date as plain "yyyy-MM-dd"
/// (safe to compare lexically since there's no time-of-day or offset to
/// worry about).</summary>
internal static class SqliteSchema
{
    public static void EnsureCreated(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE IF NOT EXISTS Employees (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                DeviceEnrollId TEXT NULL,
                AttendanceCode TEXT NULL,
                BaseMonthlySalary TEXT NOT NULL,
                Shift TEXT NOT NULL,
                CustomShiftMinutes INTEGER NULL,
                Category TEXT NOT NULL,
                LunchAllowancePerDay TEXT NOT NULL,
                TransportAllowancePerDay TEXT NOT NULL,
                BreakfastAllowancePerDay TEXT NOT NULL,
                DinnerAllowancePerDay TEXT NOT NULL,
                IsActive INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS AttendancePunches (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EmployeeId INTEGER NOT NULL REFERENCES Employees(Id),
                PunchTime TEXT NOT NULL,
                Source TEXT NOT NULL,
                UNIQUE(EmployeeId, PunchTime, Source)
            );
            CREATE INDEX IF NOT EXISTS IX_AttendancePunches_EmployeeId ON AttendancePunches(EmployeeId);

            CREATE TABLE IF NOT EXISTS HolidayDates (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EmployeeId INTEGER NOT NULL REFERENCES Employees(Id),
                Date TEXT NOT NULL,
                UNIQUE(EmployeeId, Date)
            );

            CREATE TABLE IF NOT EXISTS RawAttendanceRecords (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                DeviceUserId TEXT NOT NULL,
                PunchTime TEXT NOT NULL,
                Status INTEGER NOT NULL,
                PunchType INTEGER NOT NULL,
                UNIQUE(DeviceUserId, PunchTime, Status, PunchType)
            );
            CREATE INDEX IF NOT EXISTS IX_RawAttendanceRecords_DeviceUserId ON RawAttendanceRecords(DeviceUserId);

            CREATE TABLE IF NOT EXISTS Advances (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EmployeeId INTEGER NOT NULL REFERENCES Employees(Id),
                Date TEXT NOT NULL,
                Amount TEXT NOT NULL,
                Note TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_Advances_EmployeeId ON Advances(EmployeeId);
            """;
        command.ExecuteNonQuery();
    }
}
