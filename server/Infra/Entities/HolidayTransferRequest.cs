using LinqToDB.Mapping;

namespace Infrastructure.Entities;

public class HolidayTransferRequest
{
    [PrimaryKey] public Guid Id { get; set; }
    public string UserId { get; set; } = "";

    public Guid SourceHolidayAccountId { get; set; }
    public Guid? TargetHolidayAccountId { get; set; }
    public decimal Hours { get; set; }

    public DateOnly AgreementDate { get; set; }
    public string WrittenAgreementReference { get; set; } = "";
    
    public string Status { get; set; } = HolidayTransferRequestStatus.Pending;
    
    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionReason { get; set; }

    public DateTime CreatedAt { get; set; }
}

public static class HolidayTransferRequestStatus
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Denied = "denied";
}