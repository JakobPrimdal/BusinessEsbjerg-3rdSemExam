using System.Globalization;
using LinqToDB.Mapping;

namespace Infrastructure.Entities;

public class WorkHour
{
    [PrimaryKey] public Guid Id { get; set; }
    public string UserId { get; set; } = "";
    public DateOnly ValidFrom { get; set; }

    public string? MonStart { get; set; }
    public string? MonEnd { get; set; }
    public string? TueStart { get; set; }
    public string? TueEnd { get; set; }
    public string? WedStart { get; set; }
    public string? WedEnd { get; set; }
    public string? ThuStart { get; set; }
    public string? ThuEnd { get; set; }
    public string? FriStart { get; set; }
    public string? FriEnd { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    
    
    public decimal HoursOn(DayOfWeek day)
    {
        var (start, end) = day switch
        {
            DayOfWeek.Monday => (MonStart, MonEnd),
            DayOfWeek.Tuesday => (TueStart, TueEnd),
            DayOfWeek.Wednesday => (WedStart, WedEnd),
            DayOfWeek.Thursday => (ThuStart, ThuEnd),
            DayOfWeek.Friday => (FriStart, FriEnd),
            _ => ((string?)null, (string?)null)
        };

        if (start is null || end is null)
            return 0m;

        var minutes = (ToTime(end) - ToTime(start)).TotalMinutes;
        return (decimal)minutes / 60m;
    }

    private static TimeOnly ToTime(string time)
        => TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture);
}