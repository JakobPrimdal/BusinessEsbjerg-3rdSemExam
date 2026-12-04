using System.Globalization;
using Service.DTOs;

namespace IntegrationTests;

public static class WorkScheduleHelper
{
    public static WorkDayDTO WorkDay(decimal hours)
    {
        var end = new TimeOnly(8, 0).AddMinutes((double)(hours * 60));
        return new WorkDayDTO("08:00", end.ToString("HH:mm", CultureInfo.InvariantCulture));
    }
}