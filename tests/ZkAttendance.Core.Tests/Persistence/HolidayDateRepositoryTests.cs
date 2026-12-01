using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.Core.Tests.Persistence;

public class HolidayDateRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
    private readonly HolidayDateRepository _repository;

    public HolidayDateRepositoryTests()
    {
        _repository = new HolidayDateRepository(_connection);
        new EmployeeRepository(_connection).Insert(new Employee { Id = 0, Name = "Test", BaseMonthlySalary = 10000m }); // Id 1
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void Add_ThenGetByEmployeeAndRange_OnlyReturnsDatesInsideTheRange()
    {
        _repository.Add(1, new DateOnly(2026, 1, 5));
        _repository.Add(1, new DateOnly(2026, 2, 1)); // outside the January range below

        var dates = _repository.GetByEmployeeAndRange(1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Equal(new HashSet<DateOnly> { new(2026, 1, 5) }, dates);
    }

    [Fact]
    public void Add_SameDateTwice_IsIdempotent()
    {
        _repository.Add(1, new DateOnly(2026, 1, 5));
        _repository.Add(1, new DateOnly(2026, 1, 5));

        var dates = _repository.GetByEmployeeAndRange(1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Single(dates);
    }

    [Fact]
    public void Remove_DeletesTheDate()
    {
        _repository.Add(1, new DateOnly(2026, 1, 5));
        _repository.Remove(1, new DateOnly(2026, 1, 5));

        var dates = _repository.GetByEmployeeAndRange(1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Empty(dates);
    }
}
