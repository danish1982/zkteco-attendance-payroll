using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.Core.Tests.Persistence;

public class AdvanceRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
    private readonly AdvanceRepository _repository;

    public AdvanceRepositoryTests()
    {
        _repository = new AdvanceRepository(_connection);
        new EmployeeRepository(_connection).Insert(new Employee { Id = 0, Name = "Test", BaseMonthlySalary = 10000m }); // Id 1
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void Add_ThenGetByEmployeeAndRange_OnlyReturnsAdvancesInsideTheRange_AssignsRealId()
    {
        var inside = _repository.Add(1, new DateOnly(2026, 1, 5), 5000m, "lunch money");
        _repository.Add(1, new DateOnly(2026, 2, 1), 2000m, null); // outside the January range below

        var advances = _repository.GetByEmployeeAndRange(1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Single(advances);
        Assert.Equal(inside.Id, advances[0].Id);
        Assert.Equal(5000m, advances[0].Amount);
        Assert.Equal("lunch money", advances[0].Note);
        Assert.True(inside.Id > 0);
    }

    [Fact]
    public void Add_SameDateAndAmountTwice_InsertsBothAsSeparateRows()
    {
        // Unlike HolidayDates, advances have no natural unique key - the
        // same employee can take two separate advances on the same date.
        _repository.Add(1, new DateOnly(2026, 1, 5), 1000m, null);
        _repository.Add(1, new DateOnly(2026, 1, 5), 1000m, null);

        var advances = _repository.GetByEmployeeAndRange(1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Equal(2, advances.Count);
    }

    [Fact]
    public void Remove_DeletesByIdOnly()
    {
        var advance = _repository.Add(1, new DateOnly(2026, 1, 5), 1000m, null);

        _repository.Remove(advance.Id);

        var advances = _repository.GetByEmployeeAndRange(1, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        Assert.Empty(advances);
    }
}
