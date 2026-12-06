namespace Service.DTOs;

public record CreateHolidayTransferRequestDTO(
    Guid SourceHolidayAccountId,
    decimal Hours,
    DateOnly AgreementDate,
    string WrittenAgreementReference
);

public record HolidayTransferRequestDTO(
    Guid Id,
    Guid SourceHolidayAccountId,
    decimal Hours,
    DateOnly AgreementDate,
    string Status,
    DateTime CreatedAt,
    string? DecisionReason
);

public record PendingHolidayTransferRequestDTO(
    Guid Id,
    string UserId,
    string Username,
    string HolidayType,
    Guid SourceHolidayAccountId,
    decimal Hours,
    DateOnly AgreementDate,
    string WrittenAgreementReference,
    DateOnly TransferDeadline,
    DateTime CreatedAt
);

public record DenyHolidayTransferRequestDTO(string? Reason);

public record HolidayTransferDecisionDTO(
    Guid Id,
    string Status,
    string DecidedBy,
    DateTime DecidedAt,
    string? DecisionReason
);