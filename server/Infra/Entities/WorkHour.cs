using LinqToDB.Mapping;

namespace Infrastructure.Entities;

public class WorkHour
{
    [PrimaryKey] public Guid Id { get; set; }
    public string UserId { get; set; } = "";
    public DateOnly ValidFrom { get; set; }

    public TimeOnly? MonStart { get; set; }
    public TimeOnly? MonEnd { get; set; }
    public TimeOnly? TueStart { get; set; }
    public TimeOnly? TueEnd { get; set; }
    public TimeOnly? WedStart { get; set; }
    public TimeOnly? WedEnd { get; set; }
    public TimeOnly? ThuStart { get; set; }
    public TimeOnly? ThuEnd { get; set; }
    public TimeOnly? FriStart { get; set; }
    public TimeOnly? FriEnd { get; set; }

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
            _ => ((TimeOnly?)null, (TimeOnly?)null)
        };

        if (start is null || end is null)
            return 0m;

        return (decimal)(end.Value - start.Value).TotalMinutes / 60m;
    }
}