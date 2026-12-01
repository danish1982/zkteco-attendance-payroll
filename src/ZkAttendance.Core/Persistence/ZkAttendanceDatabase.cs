using Microsoft.Data.Sqlite;

namespace ZkAttendance.Core.Persistence;

/// <summary>Opens a single SQLite connection for the app's lifetime and
/// ensures the schema exists. Pass "app.db" (or a full path) for the real
/// app; tests pass ":memory:" for a private, disposable database per test.
/// Callers own the returned connection's lifetime (dispose it when done)
/// and construct the repositories they need around it.</summary>
public static class ZkAttendanceDatabase
{
    public static SqliteConnection OpenAndEnsureCreated(string dataSource)
    {
        var connection = new SqliteConnection($"Data Source={dataSource}");
        connection.Open();
        SqliteSchema.EnsureCreated(connection);
        return connection;
    }
}
