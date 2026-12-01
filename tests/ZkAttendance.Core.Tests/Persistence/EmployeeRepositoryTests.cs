using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.Core.Tests.Persistence;

public class EmployeeRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");
    private readonly EmployeeRepository _repository;

    public EmployeeRepositoryTests()
    {
        _repository = new EmployeeRepository(_connection);
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void Insert_AssignsId_AndRoundTripsEveryField()
    {
        var employee = new Employee
        {
            Id = 0, // ignored by Insert
            Name = "Faizan",
            DeviceEnrollId = "101",
            AttendanceCode = "CARD-7",
            BaseMonthlySalary = 37000.50m,
            Shift = StandardShift.FullShift,
            Category = EmployeeCategory.Residential,
            LunchAllowancePerDay = 150m,
            TransportAllowancePerDay = 0m,
            BreakfastAllowancePerDay = 125m,
            DinnerAllowancePerDay = 125m,
            IsActive = true,
        };

        var inserted = _repository.Insert(employee);
        Assert.True(inserted.Id > 0);

        var fetched = _repository.GetById(inserted.Id);

        Assert.Equal(inserted, fetched); // Employee is a record - value equality covers every field
    }

    [Fact]
    public void Insert_WithCustomShift_RoundTripsCustomShiftMinutes()
    {
        var employee = new Employee
        {
            Id = 0, Name = "Custom", BaseMonthlySalary = 10000m,
            Shift = StandardShift.Custom, CustomShiftMinutes = 480,
        };

        var inserted = _repository.Insert(employee);
        var fetched = _repository.GetById(inserted.Id);

        Assert.Equal(480, fetched!.CustomShiftMinutes);
        Assert.Equal(StandardShift.Custom, fetched.Shift);
    }

    [Fact]
    public void Update_PersistsChanges()
    {
        var inserted = _repository.Insert(new Employee { Id = 0, Name = "Original", BaseMonthlySalary = 20000m });

        _repository.Update(inserted with { Name = "Renamed", BaseMonthlySalary = 25000m, IsActive = false });

        var fetched = _repository.GetById(inserted.Id);
        Assert.Equal("Renamed", fetched!.Name);
        Assert.Equal(25000m, fetched.BaseMonthlySalary);
        Assert.False(fetched.IsActive);
    }

    [Fact]
    public void GetById_UnknownId_ReturnsNull()
    {
        Assert.Null(_repository.GetById(999));
    }

    [Fact]
    public void GetAll_ActiveOnly_ExcludesInactiveEmployees()
    {
        _repository.Insert(new Employee { Id = 0, Name = "Active", BaseMonthlySalary = 10000m, IsActive = true });
        _repository.Insert(new Employee { Id = 0, Name = "Inactive", BaseMonthlySalary = 10000m, IsActive = false });

        var activeOnly = _repository.GetAll(activeOnly: true);
        var all = _repository.GetAll();

        Assert.Single(activeOnly);
        Assert.Equal("Active", activeOnly[0].Name);
        Assert.Equal(2, all.Count);
    }
}
