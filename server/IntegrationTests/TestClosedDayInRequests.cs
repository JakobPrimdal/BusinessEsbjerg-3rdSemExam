using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;
using Service;
using Service.DTOs;

namespace IntegrationTests;

// A closed day (public holiday or company day off) inside a request must not cost holiday hours
public class TestClosedDaysInRequests : IDisposable
{
    private readonly PendingRequestTestDatabase _test = new();

    public void Dispose() => _test.Dispose();

    // Monday 1 Feb – Wednesday 3 Feb 2027, with Tuesday 2 Feb closed
    private static readonly DateOnly Mon = new(2027, 2, 1);
    private static readonly DateOnly Tue = new(2027, 2, 2);
    private static readonly DateOnly Wed = new(2027, 2, 3);

    private void AddClosedDay(DateOnly date) => _test.Db.Insert(new ClosedDay
    {
        Id = Guid.NewGuid(),
        Name = "Testlukkedag",
        Type = ClosedDayType.CompanyHoliday,
        Date = date,
        CreatedAt = DateTime.UtcNow
    });

    [Fact]
    public void Preview_ClosedDayInsideRequest_IsNotCharged()
    {
        var anna = _test.CreateEmployee("anna");
        AddClosedDay(Tue);

        var preview = _test.Requests.Preview(anna, new CreateHolidayRequestDTO(Mon, Wed, HolidayService.Weeks1To5));

        Assert.Equal(2, preview.WorkingDays);
        Assert.Equal(14.8m, preview.Hours);   // 2 working days of 7.4 hours, not 3
    }

    [Fact]
    public void Create_ClosedDayInsideRequest_SavesHoursWithoutTheClosedDay()
    {
        var anna = _test.CreateEmployee("anna");
        AddClosedDay(Tue);

        var request = _test.Requests.Create(anna, new CreateHolidayRequestDTO(Mon, Wed, HolidayService.Weeks1To5));

        Assert.Equal(14.8m, request.Hours);
    }

    [Fact]
    public void Preview_DeletedClosedDay_IsChargedAgain()
    {
        var anna = _test.CreateEmployee("anna");
        AddClosedDay(Tue);
        _test.Db.ClosedDays.Set(c => c.IsDeleted, true).Update();

        var preview = _test.Requests.Preview(anna, new CreateHolidayRequestDTO(Mon, Wed, HolidayService.Weeks1To5));

        Assert.Equal(22.2m, preview.Hours);   // all 3 days cost hours again
    }
}