using Infrastructure;
using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using Infrastructure.Seed;
using LinqToDB;
using Microsoft.Data.Sqlite;
using Service;
using Service.DTOs;
using Service.Exceptions;

namespace UnitTests;

public class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;

    public HolidayDb Db { get; }

    public TestDb()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DataOptions()
            .UseSQLite()
            .UseConnectionFactory(_ => _connection);

        Db = new HolidayDb(new DataOptions<HolidayDb>(options));
        Db.CreateTable<ClosedDay>();
        Db.CreateTable<ActivityLog>();
        Db.CreateTable<User>();
    }

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}

// Service tests

public class ClosedDayServiceTests : IDisposable
{
    private readonly TestDb _testDb = new();
    private readonly ClosedDayService _service;

    public ClosedDayServiceTests() => _service = new ClosedDayService(_testDb.Db, new ActivityLogService(_testDb.Db, TimeProvider.System));

    public void Dispose() => _testDb.Dispose();

    private readonly ClosedDayRequestDTO _valid = new()
    {
        Name = "Firma udflugt",
        Type = ClosedDayType.CompanyHoliday,
        Date = new DateOnly(2026, 6, 12),
        IsRecurring = false,
        RecurringUntil = null
    };
    
    private static ClosedDayRequestDTO Closed(
        DateOnly date,
        ClosedDayType type = ClosedDayType.PublicHoliday,
        bool recurring = false,
        DateOnly? until = null) => new()
    {
        Name = "Test",
        Type = type,
        Date = date,
        IsRecurring = recurring,
        RecurringUntil = until
    };
    
    
    // Activity log

    [Fact]
    public void CreateClosedDay_WritesActivityLog()
    {
        _service.CreateClosedDay(_valid, "admin-1");

        var row = Assert.Single(_testDb.Db.ActivityLogs.ToList());
        Assert.Equal("admin-1", row.UserId);
        Assert.Equal(ActivityLogActions.ClosedDayCreated, row.Action);
        Assert.Contains("Firma udflugt", row.Details);
        Assert.Contains("12.06.2026", row.Details);
    }

    [Fact]
    public void UpdateClosedDay_WritesActivityLog()
    {
        var created = _service.CreateClosedDay(_valid, "admin-1");

        _service.UpdateClosedDay(created.Id, _valid with { Name = "Nyt navn" }, "admin-2");

        var rows = _testDb.Db.ActivityLogs.ToList();
        var row = Assert.Single(rows, r => r.Action == ActivityLogActions.ClosedDayUpdated);
        Assert.Equal("admin-2", row.UserId);
        Assert.Contains("Nyt navn", row.Details);
    }

    [Fact]
    public void ToggleIsDeleted_WritesActivityLogForDeleteAndRestore()
    {
        var created = _service.CreateClosedDay(_valid, "admin-1");

        _service.ToggleIsDeleted(created.Id, "admin-1");
        _service.ToggleIsDeleted(created.Id, "admin-1");

        var toggles = _testDb.Db.ActivityLogs
            .Where(l => l.Action == ActivityLogActions.ClosedDayToggled)
            .ToList();
        Assert.Equal(2, toggles.Count);
        Assert.Contains(toggles, l => l.Details.StartsWith("Firma udflugt"));
        Assert.Contains(toggles, l => l.Details.StartsWith("Firma udflugt"));
    }

    [Fact]
    public void CreateClosedDay_WhenValidationFails_WritesNoActivityLog()
    {
        Assert.Throws<BadRequestException>(() => _service.CreateClosedDay(_valid with { Name = "" }, "admin-1"));

        Assert.Empty(_testDb.Db.ActivityLogs.ToList());
    }

    [Fact]
    public void Create_ValidRequest_IsPersistedAndReturned()
    {
        const string TestUserId = "test-admin";
        var result = _service.CreateClosedDay(_valid with { Name = "  Firma udflugt  " }, TestUserId);

        Assert.Equal("Firma udflugt", result.Name); // trimmed
        Assert.Single(_service.GetAllClosedDays());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankName_Throws(string name)
    {
        const string TestUserId = "test-admin";
        Assert.Throws<BadRequestException>(() => _service.CreateClosedDay(_valid with { Name = name }, TestUserId));
    }

    [Fact]
    public void Create_RecurringUntilBeforeDate_Throws()
    {
        const string TestUserId = "test-admin";
        var dto = _valid with { IsRecurring = true, RecurringUntil = new DateOnly(2026, 1, 1) };

        Assert.Throws<BadRequestException>(() => _service.CreateClosedDay(dto, TestUserId));
    }

    [Fact]
    public void Create_RecurringUntilWithoutIsRecurring_Throws()
    {
        const string TestUserId = "test-admin";
        var dto = _valid with { IsRecurring = false, RecurringUntil = new DateOnly(2030, 1, 1) };

        Assert.Throws<BadRequestException>(() => _service.CreateClosedDay(dto, TestUserId));
    }

    [Fact]
    public void Create_SameDateAndType_Throws()
    {
        const string TestUserId = "test-admin";
        _service.CreateClosedDay(_valid, TestUserId);

        Assert.Throws<BadRequestException>(() => _service.CreateClosedDay(_valid, TestUserId));
    }

    [Fact]
    public void Update_WithoutChangingDateOrType_DoesNotConflictWithItself()
    {
        const string TestUserId = "test-admin";
        var created = _service.CreateClosedDay(_valid, TestUserId);

        var updated = _service.UpdateClosedDay(created.Id, _valid with { Name = "Nyt navn" }, TestUserId);

        Assert.Equal("Nyt navn", updated.Name);
        Assert.NotNull(updated.UpdatedAt);
    }

    [Fact]
    public void Update_UnknownId_ThrowsNotFound()
    {
        const string TestUserId = "test-admin";
        Assert.Throws<NotFoundException>(() => _service.UpdateClosedDay(Guid.NewGuid(), _valid, TestUserId));
    }

    [Fact]
    public void Delete_DoesNotHideRowFromGetAll()
    {
        const string TestUserId = "test-admin";
        var created = _service.CreateClosedDay(_valid, TestUserId);

        _service.ToggleIsDeleted(created.Id, TestUserId);

        var all = _service.GetAllClosedDays();
        var row = Assert.Single(all);
        Assert.True(row.IsDeleted);
    }

    [Fact]
    public void GetClosedDatesBetween_NonRecurring_OnlyReturnsDatesInRange()
    {
        const string TestUserId = "test-admin";
        _service.CreateClosedDay(Closed(new DateOnly(2026, 6, 4)), TestUserId);
        _service.CreateClosedDay(Closed(new DateOnly(2026, 7, 4)), TestUserId);

        var result = _service.GetClosedDatesBetween(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30));

        Assert.Equal(new[] { new DateOnly(2026, 6, 4) }, result);
    }

    [Fact]
    public void GetClosedDatesBetween_Recurring_ReturnsOccurrenceInLaterYear()
    {
        const string TestUserId = "test-admin";
        _service.CreateClosedDay(Closed(new DateOnly(2025, 12, 25), recurring: true), TestUserId);

        var result = _service.GetClosedDatesBetween(new DateOnly(2027, 12, 24), new DateOnly(2027, 12, 27));

        Assert.Equal(new[] { new DateOnly(2027, 12, 25) }, result);
    }

    [Fact]
    public void GetClosedDatesBetween_Recurring_StopsAfterRecurringUntil()
    {
        const string TestUserId = "test-admin";
        _service.CreateClosedDay(Closed(new DateOnly(2025, 12, 25), recurring: true, until: new DateOnly(2026, 12, 31)), TestUserId);

        var result = _service.GetClosedDatesBetween(new DateOnly(2027, 12, 24), new DateOnly(2027, 12, 27));

        Assert.Empty(result);
    }

    [Fact]
    public void GetClosedDatesBetween_Recurring_NotReturnedBeforeFirstDate()
    {
        const string TestUserId = "test-admin";
        _service.CreateClosedDay(Closed(new DateOnly(2025, 12, 25), recurring: true), TestUserId);

        var result = _service.GetClosedDatesBetween(new DateOnly(2024, 12, 24), new DateOnly(2024, 12, 27));

        Assert.Empty(result);
    }

    [Fact]
    public void GetClosedDatesBetween_IgnoresDeletedClosedDays()
    {
        const string TestUserId = "test-admin";
        var created = _service.CreateClosedDay(Closed(new DateOnly(2026, 6, 4)), TestUserId);
        _service.ToggleIsDeleted(created.Id, TestUserId);

        var result = _service.GetClosedDatesBetween(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30));

        Assert.Empty(result);
    }

    [Fact]
    public void GetClosedDatesBetween_PublicAndCompanyHolidayOnSameDate_ReturnsDateOnce()
    {
        const string TestUserId = "test-admin";
        var date = new DateOnly(2026, 6, 4);
        _service.CreateClosedDay(Closed(date, ClosedDayType.PublicHoliday), TestUserId);
        _service.CreateClosedDay(Closed(date, ClosedDayType.CompanyHoliday), TestUserId);

        var result = _service.GetClosedDatesBetween(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30));

        Assert.Single(result);
    }
}

// Seeder tests

public class ClosedDaySeederTests
{
    [Fact]
    public void Seed_CalculatesMovingHolidaysFromEaster()
    {
        using var testDb = new TestDb();
        var db = testDb.Db;

        ClosedDaySeeder.Seed(db);

        var dates = db.ClosedDays
            .Where(x => x.Type == ClosedDayType.PublicHoliday)
            .ToList()
            .ToDictionary(x => x.Name + x.Date.Year, x => x.Date);

        Assert.Equal(new DateOnly(2026, 4, 3), dates["Langfredag2026"]);
        Assert.Equal(new DateOnly(2026, 4, 6), dates["2. påskedag2026"]);
        Assert.Equal(new DateOnly(2026, 5, 14), dates["Kristi himmelfartsdag2026"]);
        Assert.Equal(new DateOnly(2026, 5, 25), dates["2. pinsedag2026"]);
    }

    [Fact]
    public void Seed_RunTwice_DoesNotCreateDuplicates()
    {
        using var testDb = new TestDb();
        var db = testDb.Db;

        ClosedDaySeeder.Seed(db);
        var countAfterFirst = db.ClosedDays.Count();
        ClosedDaySeeder.Seed(db);

        Assert.Equal(countAfterFirst, db.ClosedDays.Count());
    }
}


// Cost calculation tests

public class CalculateCostClosedDayTests
{
    private static readonly WorkHour FullTime = new()
    {
        ValidFrom = new DateOnly(2020, 1, 1),
        MonStart = "08:00", MonEnd = "16:00",
        TueStart = "08:00", TueEnd = "16:00",
        WedStart = "08:00", WedEnd = "16:00",
        ThuStart = "08:00", ThuEnd = "16:00",
        FriStart = "08:00", FriEnd = "16:00"
    };

    private static readonly DateOnly Mon = new(2026, 6, 1);
    private static readonly DateOnly Thu = new(2026, 6, 4);

    [Fact]
    public void NoClosedDays_CostsAllFourDays()
    {
        var cost = HolidayRequestService.CalculateCost(Mon, Thu, new[] { FullTime }, new HashSet<DateOnly>());

        Assert.Equal(4, cost.WorkingDays);
        Assert.Equal(32m, cost.Hours);
    }

    [Fact]
    public void OneClosedDay_CostsThreeDays()
    {
        var closed = new HashSet<DateOnly> { Thu };

        var cost = HolidayRequestService.CalculateCost(Mon, Thu, new[] { FullTime }, closed);

        Assert.Equal(3, cost.WorkingDays);
        Assert.Equal(24m, cost.Hours);
    }

    [Fact]
    public void ClosedDayOnWeekend_DoesNotReduceCost()
    {
        // Monday 1 June to Sunday 7 June, with Saturday 6 June closed
        var closed = new HashSet<DateOnly> { new DateOnly(2026, 6, 6) };

        var cost = HolidayRequestService.CalculateCost(Mon, new DateOnly(2026, 6, 7), new[] { FullTime }, closed);

        Assert.Equal(5, cost.WorkingDays);
        Assert.Equal(40m, cost.Hours);
    }
}