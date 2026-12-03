using LinqToDB.Mapping;

namespace Infrastructure.Entities;

// A monthly salary from a date. Rows are never changed: a new salary is a new row,
// so the salary in any earlier period can still be found (needed for holiday pay and liability).
public class Salary
{
    [PrimaryKey] public Guid Id { get; set; }
    public string UserId { get; set; } = "";
    public DateOnly ValidFrom { get; set; }
    public decimal MonthlySalary { get; set; } // DKK
    public DateTime CreatedAt { get; set; }
}