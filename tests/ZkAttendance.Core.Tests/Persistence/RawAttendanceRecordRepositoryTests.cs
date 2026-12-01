using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Device;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.Core.Tests.Persistence;

public class RawAttendanceRecordRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
    private readonly RawAttendanceRecordRepository _repository;

    public RawAttendanceRecordRepositoryTests()
    {
        _repository = new RawAttendanceRecordRepository(_connection);
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void InsertMany_ThenGetByDeviceUserId_OnlyReturnsThatUsersRecords()
    {
        _repository.InsertMany(
        [
            new RawAttendanceRecord("101", new DateTime(2026, 1, 5, 10, 0, 0), 0, 0),
            new RawAttendanceRecord("101", new DateTime(2026, 1, 5, 20, 0, 0), 0, 1),
            new RawAttendanceRecord("202", new DateTime(2026, 1, 5, 9, 0, 0), 0, 0),
        ]);

        var records = _repository.GetByDeviceUserId("101");

        Assert.Equal(2, records.Count);
        Assert.All(records, r => Assert.Equal("101", r.DeviceUserId));
    }

    [Fact]
    public void InsertMany_SameRecordTwice_IsIdempotent()
    {
        // Mirrors the real scenario: the device's log is never cleared by
        // this app, so re-syncing pulls the same records again - this must
        // not duplicate the cache.
        var record = new RawAttendanceRecord("101", new DateTime(2026, 1, 5, 10, 0, 0), 0, 0);
        _repository.InsertMany([record]);
        _repository.InsertMany([record]);

        var records = _repository.GetByDeviceUserId("101");

        Assert.Single(records);
    }

    [Fact]
    public void GetByDeviceUserId_WithNoCachedRecords_ReturnsEmpty()
    {
        var records = _repository.GetByDeviceUserId("999");

        Assert.Empty(records);
    }
}
