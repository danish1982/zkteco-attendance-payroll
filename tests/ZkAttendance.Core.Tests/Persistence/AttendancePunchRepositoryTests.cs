using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.Core.Tests.Persistence;

public class AttendancePunchRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
    private readonly AttendancePunchRepository _repository;

    public AttendancePunchRepositoryTests()
    {
        _repository = new AttendancePunchRepository(_connection);
        new EmployeeRepository(_connection).Insert(new Employee { Id = 0, Name = "Test", BaseMonthlySalary = 10000m }); // Id 1
    }

    public void Dispose() => _connection.Dispose();

    private static AttendancePunch Punch(int employeeId, int year, int month, int day, int hour, int minute) =>
        new(employeeId, new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero), AttendanceSource.ZkDevice);

    [Fact]
    public void InsertMany_ThenGetByEmployeeAndRange_RoundTripsExactTimesAndOrder()
    {
        var punches = new[]
        {
            Punch(1, 2026, 1, 1, 21, 0),
            Punch(1, 2026, 1, 1, 10, 0),
            Punch(1, 2026, 1, 2, 10, 0),
        };

        _repository.InsertMany(punches);

        var fetched = _repository.GetByEmployeeAndRange(1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2));

        Assert.Equal(3, fetched.Count);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero), fetched[0].PunchTime); // sorted chronologically
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 21, 0, 0, TimeSpan.Zero), fetched[1].PunchTime);
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero), fetched[2].PunchTime);
    }

    [Fact]
    public void GetByEmployeeAndRange_ExcludesPunchesOutsideTheDateRange()
    {
        _repository.InsertMany(new[] { Punch(1, 2026, 1, 1, 10, 0), Punch(1, 2026, 2, 1, 10, 0) });

        var fetched = _repository.GetByEmployeeAndRange(1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Single(fetched);
        Assert.Equal(1, fetched[0].PunchTime.Month);
    }

    [Fact]
    public void InsertMany_ReSyncingTheSamePunch_IsIdempotent()
    {
        var punch = Punch(1, 2026, 1, 1, 10, 0);

        _repository.InsertMany(new[] { punch });
        _repository.InsertMany(new[] { punch }); // simulate a repeat device sync re-reading the same log entry

        var fetched = _repository.GetByEmployeeAndRange(1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Single(fetched);
    }
}
