
using Infrastructure;
using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;
using Microsoft.Data.Sqlite;
using Service;
using Service.DTOs;
using Service.Exceptions;

namespace IntegrationTests;

public class TestHolidayTransferService : IDisposable
{
    private readonly string _dbPath;
    private readonly HolidayDb _db;
    private readonly HolidayTransferService _transferService;
    private readonly HolidayTransferDecisionService _decisionService;

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero));

    public TestHolidayTransferService()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"holiday-transfer-{Guid.NewGuid():N}.db");

        var options = new DataOptions<HolidayDb>(new DataOptions().UseSQLite($"Data Source={_dbPath}"));

        _db = new HolidayDb(options);

        _db.CreateTable<User>();
        _db.CreateTable<HolidayRuleSet>();
        _db.CreateTable<WorkHour>();
        _db.CreateTable<HolidayAccount>();
        _db.CreateTable<HolidayTransaction>();
        _db.CreateTable<HolidayRequest>();
        _db.CreateTable<HolidayTransferRequest>();
        _db.CreateTable<ActivityLog>();

        _db.Insert(CreateRuleSet());

        var activityLog = new ActivityLogService(_db, _clock);

        _transferService = new HolidayTransferService(_db, _clock, activityLog);

        _decisionService = new HolidayTransferDecisionService(_db, _transferService, _clock, activityLog);
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    private static HolidayRuleSet CreateRuleSet()
    {
        return new HolidayRuleSet
        {
            Id = Guid.NewGuid(),
            ValidFrom = new DateOnly(2020, 9, 1),
            CreatedBy = "integration-test",
            CreatedAt = DateTime.UtcNow,
            IsActive = true,

            Weeks1To5EarningRate = 2.08m,
            Week6EarningRate = 3.083m,

            Weeks1To5EarningStartDay = 1,
            Weeks1To5EarningStartMonth = 9,
            Weeks1To5EarningEndDay = 31,
            Weeks1To5EarningEndMonth = 8,
            Weeks1To5EarningEndYearOffset = 1,

            Week6EarningStartDay = 1,
            Week6EarningStartMonth = 1,
            Week6EarningEndDay = 31,
            Week6EarningEndMonth = 12,
            Week6EarningEndYearOffset = 0,

            Weeks1To5UsageStartDay = 1,
            Weeks1To5UsageStartMonth = 9,
            Weeks1To5UsageStartYearOffset = 0,
            Weeks1To5UsageEndDay = 31,
            Weeks1To5UsageEndMonth = 12,
            Weeks1To5UsageEndYearOffset = 1,

            Week6UsageStartDay = 1,
            Week6UsageStartMonth = 5,
            Week6UsageStartYearOffset = 1,
            Week6UsageEndDay = 30,
            Week6UsageEndMonth = 4,
            Week6UsageEndYearOffset = 2,

            Weeks1To5TransferDeadlineDay = 31,
            Weeks1To5TransferDeadlineMonth = 12,
            Weeks1To5TransferDeadlineYearOffset = 1,

            Week6TransferDeadlineDay = 30,
            Week6TransferDeadlineMonth = 9,
            Week6TransferDeadlineYearOffset = 2,

            MainHolidayStartDay = 1,
            MainHolidayStartMonth = 5,
            MainHolidayEndDay = 30,
            MainHolidayEndMonth = 9,

            HolidayTransferEnabled = true,
            MaximumTransferDays = 5,

            SickWaitingDays = 0,
            MainHolidayNoticePeriodMonths = 3,
            OtherHolidayNoticePeriodMonths = 1
        };
    }

    private string CreateUser()
    {
        var userId = Guid.NewGuid().ToString();

        _db.Insert(new User
        {
            UserId = userId,
            Username = "transfer-test-" + userId[..8],
            PasswordHash = "not-used-here",
            Role = UserRole.User
        });

        return userId;
    }

    private void AddWorkSchedule(string userId)
    {
        // 7.4 hours per weekday = 37 hours per week.
        _db.Insert(new WorkHour
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ValidFrom = new DateOnly(2025, 1, 1),

            MonStart = "08:00",
            MonEnd = "15:24",
            TueStart = "08:00",
            TueEnd = "15:24",
            WedStart = "08:00",
            WedEnd = "15:24",
            ThuStart = "08:00",
            ThuEnd = "15:24",
            FriStart = "08:00",
            FriEnd = "15:24",

            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
    }

    private Guid CreateSourceAccount(string userId, decimal balance)
    {
        var accountId = Guid.NewGuid();

        _db.Insert(new HolidayAccount
        {
            Id = accountId,
            UserId = userId,
            HolidayType = HolidayService.Weeks1To5,

            EarningStart = new DateOnly(2025, 9, 1),
            EarningEnd = new DateOnly(2026, 8, 31),

            UsageStart = new DateOnly(2025, 9, 1),
            UsageEnd = new DateOnly(2026, 12, 31),

            TransferDeadline = new DateOnly(2026, 12, 31),
            Status = HolidayAccountStatus.Open,
            CreatedAt = DateTime.UtcNow
        });

        _db.Insert(new HolidayTransaction
        {
            Id = Guid.NewGuid(),
            HolidayAccountId = accountId,
            UserId = userId,
            Type = HolidayService.EarnedType,
            Hours = balance,
            TransactionDate = new DateOnly(2026, 8, 31),
            PeriodMonth = new DateOnly(2026, 8, 1),
            RuleValidFrom = new DateOnly(2020, 9, 1),
            CreatedAt = DateTime.UtcNow
        });

        return accountId;
    }

    private CreateHolidayTransferRequestDTO CreateRequestDTO(Guid accountId, decimal hours)
    {
        return new CreateHolidayTransferRequestDTO(accountId, hours, new DateOnly(2026, 9, 1), "Written agreement integration test");
    }

    private (string UserId, Guid AccountId) CreateTestScenario(decimal balance = 50m)
    {
        var userId = CreateUser();

        AddWorkSchedule(userId);

        var accountId = CreateSourceAccount(userId, balance);

        return (userId, accountId);
    }

    [Fact]
    public void CreateTransferRequest_ValidRequest_IsSavedAsPending()
    {
        // Arrange
        var (userId, accountId) = CreateTestScenario();

        var dto = CreateRequestDTO(accountId, 30m);

        // Act
        var result = _transferService.CreateTransferRequest(userId, dto);

        // Assert
        Assert.Equal(HolidayTransferRequestStatus.Pending, result.Status);
        Assert.Equal(accountId, result.SourceHolidayAccountId);
        Assert.Equal(30m, result.Hours);

        var saved = Assert.Single(_db.HolidayTransferRequests
                .Where(r => r.Id == result.Id)
                .ToList());

        Assert.Equal(userId, saved.UserId);
        Assert.Equal(30m, saved.Hours);
        Assert.Equal("Written agreement integration test", saved.WrittenAgreementReference);
    }

    [Fact]
    public void CreateTransferRequest_ExceedsMaximumHours_ThrowsBadRequest()
    {
        // Arrange
        var (userId, accountId) = CreateTestScenario();

        // Five days * 7.4 hours = 37 hours maximum
        var dto = CreateRequestDTO(accountId, 38m);

        // Act
        var exception = Assert.Throws<BadRequestException>(() => _transferService.CreateTransferRequest(userId, dto));

        // Assert
        Assert.Contains("maximum", exception.Message);
        Assert.Empty(_db.HolidayTransferRequests.ToList());
    }

    [Fact]
    public void CreateTransferRequest_InsufficientBalance_ThrowsBadRequest()
    {
        // Arrange
        var (userId, accountId) = CreateTestScenario(balance: 20m);

        var dto = CreateRequestDTO(accountId, 25m);

        // Act
        var exception = Assert.Throws<BadRequestException>(() => _transferService.CreateTransferRequest(userId, dto));

        // Assert
        Assert.Contains("sufficient", exception.Message);
        Assert.Empty(_db.HolidayTransferRequests.ToList());
    }

    [Fact]
    public void ApproveTransferRequest_CreatesTransferOutAndTransferIn()
    {
        // Arrange
        var (userId, accountId) = CreateTestScenario();

        var request = _transferService.CreateTransferRequest(userId, CreateRequestDTO(accountId, 30m));

        var accountantId = CreateUser();

        // Act
        var result = _decisionService.Approve(request.Id, accountantId);

        // Assert
        Assert.Equal(HolidayTransferRequestStatus.Approved, result.Status);

        var savedRequest = _db.HolidayTransferRequests
            .First(r => r.Id == request.Id);

        Assert.Equal(HolidayTransferRequestStatus.Approved, savedRequest.Status);
        Assert.NotNull(savedRequest.TargetHolidayAccountId);

        var transferOut = Assert.Single(
            _db.HolidayTransactions
                .Where(t => t.Type == "transfer_out")
                .ToList());

        var transferIn = Assert.Single(
            _db.HolidayTransactions
                .Where(t => t.Type == "transfer_in")
                .ToList());

        Assert.Equal(-30m, transferOut.Hours);
        Assert.Equal(30m, transferIn.Hours);

        Assert.Equal(accountId, transferOut.HolidayAccountId);
        Assert.Equal(savedRequest.TargetHolidayAccountId, transferIn.HolidayAccountId);
    }

    [Fact]
    public void DenyTransferRequest_ChangesStatusWithoutMovingHours()
    {
        // Arrange
        var (userId, accountId) = CreateTestScenario();

        var request = _transferService.CreateTransferRequest(userId, CreateRequestDTO(accountId, 30m));

        var accountantId = CreateUser();

        // Act
        var result = _decisionService.DenyPendingRequest(request.Id, accountantId, "The agreement documentation is insufficient.");

        // Assert
        Assert.Equal(HolidayTransferRequestStatus.Denied, result.Status);

        var savedRequest = _db.HolidayTransferRequests
            .First(r => r.Id == request.Id);

        Assert.Equal(HolidayTransferRequestStatus.Denied, savedRequest.Status);

        Assert.Empty(
            _db.HolidayTransactions
                .Where(t =>
                    t.Type == "transfer_out" ||
                    t.Type == "transfer_in")
                .ToList());
    }

    [Fact]
    public void AllocateUse_TransferredHoursAreUsedBeforeNewHours()
    {
        // Arrange
        var transferAccountStart = new DateOnly(2026, 9, 1);
        var newAccountStart = new DateOnly(2026, 10, 1);

        var transferredLot = new HolidayService.EarnedLot(new DateOnly(2026, 9, 1), new DateOnly(2027, 12, 31), 10m, transferAccountStart, true);

        var newlyEarnedLot = new HolidayService.EarnedLot(new DateOnly(2026, 10, 1), new DateOnly(2027, 12, 31), 20m, newAccountStart, false);

        var earnedLots = new[]
        {
            newlyEarnedLot,
            transferredLot
        };

        // Act: use five hours
        var allocation = HolidayService.AllocateUse(earnedLots, Array.Empty<HolidayService.PlannedUse>(), new HolidayService.PlannedUse(new DateOnly(2026, 10, 1), 5m), newAccountStart);

        // Assert: all five hours must come from the transferred lot
        var allocatedPart = Assert.Single(allocation);

        Assert.Equal(transferAccountStart, allocatedPart.AccountStart);
        Assert.Equal(5m, allocatedPart.Hours);
    }
    
    [Fact]
    public void CreateTransferRequest_TransferDisabled_ThrowsBadRequest()
    {
        // Arrange
        var (userId, accountId) = CreateTestScenario();

        var ruleSet = _db.HolidayRuleSets.First();
        ruleSet.HolidayTransferEnabled = false;
        _db.Update(ruleSet);

        var dto = CreateRequestDTO(accountId, 20m);

        // Act
        var exception = Assert.Throws<BadRequestException>(() => _transferService.CreateTransferRequest(userId, dto));

        // Assert
        Assert.Contains("5th and 6th weeks", exception.Message);
        Assert.Empty(_db.HolidayTransferRequests.ToList());
    }
    
    [Fact]
    public void ApproveTransferRequest_TransferDisabled_ThrowsBadRequest()
    {
        // Arrange
        var (userId, accountId) = CreateTestScenario();

        var request = _transferService.CreateTransferRequest(userId, CreateRequestDTO(accountId, 20m));

        var ruleSet = _db.HolidayRuleSets.First();
        ruleSet.HolidayTransferEnabled = false;
        _db.Update(ruleSet);

        var accountantId = CreateUser();

        // Act
        Assert.Throws<BadRequestException>(() => _decisionService.Approve(request.Id, accountantId));

        // Assert
        var savedRequest = _db.HolidayTransferRequests
            .First(r => r.Id == request.Id);

        Assert.Equal(HolidayTransferRequestStatus.Pending, savedRequest.Status);

        Assert.Empty(_db.HolidayTransactions
            .Where(t => t.Type == "transfer_out" || t.Type == "transfer_in")
            .ToList());
    }
}
