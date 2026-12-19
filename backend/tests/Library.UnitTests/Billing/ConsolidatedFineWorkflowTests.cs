using FluentAssertions;
using Library.Modules.Core.Billing.Contracts;
using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Billing.Features.EventHandlers;
using Library.Modules.Core.Billing.Features.GetAllFines;
using Library.Modules.Core.Billing.Features.GetMyFines;
using Library.Modules.Core.Billing.Features.GetReaderOverdueCandidates;
using Library.Modules.Core.Billing.Features.IssueConsolidatedFine;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Catalog.Data;
using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Circulation.Features.GetReaderLoanItemsForBilling;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using Library.UnitTests.TestHelpers;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Library.UnitTests.Billing;

public class ConsolidatedFineWorkflowTests
{
    private readonly BillingDbContext _billingDb = TestDbContextFactory.CreateBillingDbContext();
    private readonly CirculationDbContext _circulationDb = TestDbContextFactory.CreateCirculationDbContext();
    private readonly ISender _sender = Substitute.For<ISender>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly FakeClock _clock = new(VietnamTime.Today());

    public ConsolidatedFineWorkflowTests()
    {
        PolicyTestHelper.MockDefaultPolicy(_sender);
    }

    [Fact]
    public async Task GetReaderLoanItemsForBilling_Should_Exclude_Returned_Lost_Damaged_Cancelled_And_ActiveIncident_Items()
    {
        var today = VietnamTime.Today();

        var activeSlip = new LoanSlip { AccountId = 42, Status = LoanStatus.Borrowing, DueDate = today.AddDays(-5) };
        var cancelledSlip = new LoanSlip { AccountId = 42, Status = LoanStatus.Cancelled, DueDate = today.AddDays(-5) };
        var pendingSlip = new LoanSlip { AccountId = 42, Status = LoanStatus.Pending, DueDate = today.AddDays(-5) };
        var otherReaderSlip = new LoanSlip { AccountId = 99, Status = LoanStatus.Overdue, DueDate = today.AddDays(-5) };

        _circulationDb.LoanSlips.AddRange(activeSlip, cancelledSlip, pendingSlip, otherReaderSlip);
        await _circulationDb.SaveChangesAsync();

        var eligibleBorrowing = new LoanSlipDetail { LoanSlipId = activeSlip.Id, BookCopyId = 101, Status = LoanDetailStatus.Borrowing };
        var returnedDetail = new LoanSlipDetail { LoanSlipId = activeSlip.Id, BookCopyId = 102, Status = LoanDetailStatus.Returned, ActualReturnDate = today };
        var lostDetail = new LoanSlipDetail { LoanSlipId = activeSlip.Id, BookCopyId = 103, Status = LoanDetailStatus.Lost };
        var damagedDetail = new LoanSlipDetail { LoanSlipId = activeSlip.Id, BookCopyId = 104, Status = LoanDetailStatus.Damaged };
        var activeIncidentBorrowing = new LoanSlipDetail { LoanSlipId = activeSlip.Id, BookCopyId = 105, Status = LoanDetailStatus.Borrowing };
        var cancelledSlipDetail = new LoanSlipDetail { LoanSlipId = cancelledSlip.Id, BookCopyId = 106, Status = LoanDetailStatus.Borrowing };
        var pendingSlipDetail = new LoanSlipDetail { LoanSlipId = pendingSlip.Id, BookCopyId = 107, Status = LoanDetailStatus.Borrowing };
        var otherReaderDetail = new LoanSlipDetail { LoanSlipId = otherReaderSlip.Id, BookCopyId = 108, Status = LoanDetailStatus.Borrowing };

        _circulationDb.LoanSlipDetails.AddRange(
            eligibleBorrowing, returnedDetail, lostDetail, damagedDetail,
            activeIncidentBorrowing, cancelledSlipDetail, pendingSlipDetail, otherReaderDetail);
        await _circulationDb.SaveChangesAsync();

        _circulationDb.Incidents.Add(new Incident
        {
            LoanSlipDetailId = activeIncidentBorrowing.Id,
            LibrarianId = 1,
            IncidentType = IncidentType.Damaged,
            Severity = IncidentSeverity.Minor,
            Status = IncidentStatus.Recorded
        });
        await _circulationDb.SaveChangesAsync();

        var handler = new GetReaderLoanItemsForBillingHandler(_circulationDb);
        var items = await handler.Handle(new GetReaderLoanItemsForBillingQuery(42), CancellationToken.None);

        items.Should().ContainSingle(x => x.LoanSlipDetailId == eligibleBorrowing.Id);
    }

    [Fact]
    public async Task GetReaderOverdueCandidates_Should_Classify_Eligible_AlreadyFined_And_NotOverdue_Items()
    {
        var today = VietnamTime.Today();
        _sender.Send(Arg.Is<GetAccountContactQuery>(q => q.AccountId == 10), Arg.Any<CancellationToken>())
            .Returns(new AccountContactDto(10, "Nguyen Van A", "a@test.com", "nva", "Active", "0901234567", "Reader"));

        _sender.Send(Arg.Any<GetReaderLoanItemsForBillingQuery>(), Arg.Any<CancellationToken>())
            .Returns([
                new ReaderLoanItemForBillingDto(1001, 1, 10, 501, DateTime.UtcNow.AddDays(-20), today.AddDays(-5)), // Eligible overdue
                new ReaderLoanItemForBillingDto(1002, 1, 10, 502, DateTime.UtcNow.AddDays(-25), today.AddDays(-10)), // Already fined via FineDetails
                new ReaderLoanItemForBillingDto(1003, 1, 10, 503, DateTime.UtcNow.AddDays(-25), today.AddDays(-8)), // Already fined via legacy Fine
                new ReaderLoanItemForBillingDto(1004, 1, 10, 504, DateTime.UtcNow.AddDays(-2), today.AddDays(5)), // Borrowing, not overdue
            ]);

        _sender.Send(Arg.Any<GetCopyInfosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, CopyInfo>
            {
                [501] = new(501, "BC-501", 1, "Clean Code", true, CopyCondition.Good, CopyStatus.Borrowed, BookValue: 100000m),
                [502] = new(502, "BC-502", 2, "DDD", true, CopyCondition.Good, CopyStatus.Borrowed, BookValue: 200000m),
                [503] = new(503, "BC-503", 3, "Refactoring", true, CopyCondition.Good, CopyStatus.Borrowed, BookValue: 200000m),
                [504] = new(504, "BC-504", 4, "Pragmatic Programmer", true, CopyCondition.Good, CopyStatus.Borrowed, BookValue: 120000m),
            });

        // Existing active consolidated fine on 1002 & legacy active fine on 1003
        var activeConsolidated = new Fine
        {
            AccountId = 10,
            FineType = FineType.Overdue,
            Amount = 50000m,
            Status = FineStatus.Unpaid,
            Details =
            [
                new FineDetail
                {
                    LoanSlipDetailId = 1002,
                    IsActive = true,
                    FineType = FineType.Overdue,
                    OverdueDays = 10,
                    DueDateSnapshot = today.AddDays(-10),
                    CalculatedForDate = today,
                    DailyRateSnapshot = 5000m,
                    CapMultiplierSnapshot = 1.5m,
                    CalculatedAmount = 50000m
                }
            ]
        };
        var legacyFine = new Fine
        {
            AccountId = 10,
            LoanSlipDetailId = 1003,
            FineType = FineType.Overdue,
            Amount = 40000m,
            Status = FineStatus.Unpaid
        };
        _billingDb.Fines.AddRange(activeConsolidated, legacyFine);
        await _billingDb.SaveChangesAsync();

        var handler = new GetReaderOverdueCandidatesHandler(_billingDb, _sender, _clock);
        var res = await handler.Handle(new GetReaderOverdueCandidatesRequest(10), CancellationToken.None);

        res.Success.Should().BeTrue();
        res.Data!.ActiveLoansCount.Should().Be(4);
        res.Data.OverdueCount.Should().Be(3);
        res.Data.EligibleCount.Should().Be(1);

        var eligible = res.Data.Items.Single(x => x.LoanSlipDetailId == 1001);
        eligible.Selectable.Should().BeTrue();
        eligible.EstimatedFineAmount.Should().Be(25000m);

        var detailFined = res.Data.Items.Single(x => x.LoanSlipDetailId == 1002);
        detailFined.Selectable.Should().BeFalse();
        detailFined.HasActiveOverdueFine.Should().BeTrue();
        detailFined.ExistingFineId.Should().Be(activeConsolidated.Id);

        var legacyFined = res.Data.Items.Single(x => x.LoanSlipDetailId == 1003);
        legacyFined.Selectable.Should().BeFalse();
        legacyFined.HasActiveOverdueFine.Should().BeTrue();
        legacyFined.ExistingFineId.Should().Be(legacyFine.Id);

        var notOverdue = res.Data.Items.Single(x => x.LoanSlipDetailId == 1004);
        notOverdue.IsOverdue.Should().BeFalse();
        notOverdue.Selectable.Should().BeFalse();
        notOverdue.EstimatedFineAmount.Should().Be(0m);
    }

    [Fact]
    public async Task IssueConsolidatedFine_Should_Create_One_Fine_With_Multiple_Details_And_Block_Reissue_Until_Cancelled()
    {
        var today = VietnamTime.Today();
        _sender.Send(Arg.Is<GetAccountContactQuery>(q => q.AccountId == 20), Arg.Any<CancellationToken>())
            .Returns(new AccountContactDto(20, "Tran Thi B", "b@test.com", "ttb", "Active", null, "Reader"));

        var allLoans = new List<ReaderLoanItemForBillingDto>
        {
            new(2001, 2, 20, 601, DateTime.UtcNow.AddDays(-40), today.AddDays(-30)), // 30*5000=150k, cap 100k*1.5=150k -> 150k
            new(2002, 2, 20, 602, DateTime.UtcNow.AddDays(-10), today.AddDays(-4)),  // 4*5000=20k
        };
        _sender.Send(Arg.Any<GetReaderLoanItemsForBillingQuery>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var q = call.Arg<GetReaderLoanItemsForBillingQuery>();
                return q.FilterLoanSlipDetailIds == null
                    ? allLoans
                    : allLoans.Where(x => q.FilterLoanSlipDetailIds.Contains(x.LoanSlipDetailId)).ToList();
            });

        _sender.Send(Arg.Any<GetCopyInfosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, CopyInfo>
            {
                [601] = new(601, "BC-601", 10, "Book One", true, CopyCondition.Good, CopyStatus.Borrowed, BookValue: 100000m),
                [602] = new(602, "BC-602", 11, "Book Two", true, CopyCondition.Good, CopyStatus.Borrowed, BookValue: 50000m),
            });

        var handler = new IssueConsolidatedFineHandler(_billingDb, new IssueConsolidatedFineValidator(), _sender, _mediator, _clock);
        var cmd = new IssueConsolidatedFineCommand(20, 99, [2001, 2002], today.AddDays(14), "Gộp phạt");

        var created = await handler.Handle(cmd, CancellationToken.None);

        created.Success.Should().BeTrue();
        var fine = await _billingDb.Fines.Include(f => f.Details).FirstAsync(f => f.Id == created.Data);
        fine.LoanSlipDetailId.Should().BeNull();
        fine.Amount.Should().Be(170000m);
        fine.Details.Should().HaveCount(2);
        fine.Details.Should().OnlyContain(d => d.IsActive && d.FineType == FineType.Overdue);

        // Duplicate attempt while active must fail with conflict
        var duplicate = await handler.Handle(new IssueConsolidatedFineCommand(20, 99, [2001]), CancellationToken.None);
        duplicate.Success.Should().BeFalse();
        duplicate.Error.Should().StartWith(IssueConsolidatedFineHandler.DuplicateConflictPrefix);

        // Cancel the fine -> deactivates child details -> re-issuing for 2001 must succeed
        fine.Cancel(99);
        await _billingDb.SaveChangesAsync();

        var reissued = await handler.Handle(new IssueConsolidatedFineCommand(20, 99, [2001]), CancellationToken.None);
        reissued.Success.Should().BeTrue();
        reissued.Data.Should().NotBe(fine.Id);
    }

    [Fact]
    public async Task LoanOverdueEventHandler_Should_Not_Mutate_Or_Duplicate_Consolidated_Fine()
    {
        var today = VietnamTime.Today();
        var existingFine = new Fine
        {
            AccountId = 30,
            FineType = FineType.Overdue,
            Amount = 60000m,
            Status = FineStatus.Unpaid,
            Details =
            [
                new FineDetail
                {
                    LoanSlipDetailId = 3001,
                    IsActive = true,
                    FineType = FineType.Overdue,
                    OverdueDays = 2,
                    DueDateSnapshot = today.AddDays(-2),
                    CalculatedForDate = today.AddDays(-1),
                    DailyRateSnapshot = 5000m,
                    CapMultiplierSnapshot = 1.5m,
                    CalculatedAmount = 10000m
                },
                new FineDetail
                {
                    LoanSlipDetailId = 3002,
                    IsActive = true,
                    FineType = FineType.Overdue,
                    OverdueDays = 10,
                    DueDateSnapshot = today.AddDays(-10),
                    CalculatedForDate = today.AddDays(-1),
                    DailyRateSnapshot = 5000m,
                    CapMultiplierSnapshot = 1.5m,
                    CalculatedAmount = 50000m
                }
            ]
        };
        _billingDb.Fines.Add(existingFine);
        await _billingDb.SaveChangesAsync();

        _sender.Send(Arg.Any<GetCopyInfosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, CopyInfo>
            {
                [701] = new(701, "BC-701", 20, "Consolidated Book", true, CopyCondition.Good, CopyStatus.Borrowed, BookValue: 500000m)
            });

        var evtHandler = new LoanOverdueEventHandler(_billingDb, _sender, _clock);
        await evtHandler.Handle(new LoanOverdueEvent(3001, 30, 701, today.AddDays(-20)), CancellationToken.None);

        var allFinesCount = await _billingDb.Fines.CountAsync();
        allFinesCount.Should().Be(1);
        existingFine.Amount.Should().Be(60000m); // consolidated fine stays untouched
    }

    [Fact]
    public async Task Legacy_And_Consolidated_Fines_Should_Both_Display_Correctly_In_GetAllFines_And_GetMyFines()
    {
        var today = VietnamTime.Today();
        var legacy = new Fine
        {
            AccountId = 55,
            LoanSlipDetailId = 4001,
            FineType = FineType.Overdue,
            Amount = 25000m,
            Status = FineStatus.Unpaid,
            IssuedAt = DateTime.UtcNow.AddDays(-1)
        };
        var consolidated = new Fine
        {
            AccountId = 55,
            LoanSlipDetailId = null,
            FineType = FineType.Overdue,
            Amount = 45000m,
            Status = FineStatus.Unpaid,
            IssuedAt = DateTime.UtcNow,
            Notes = "Phiếu gộp 2 cuốn",
            Details =
            [
                new FineDetail
                {
                    LoanSlipDetailId = 4002,
                    BookTitleSnapshot = "Sách A",
                    BarcodeSnapshot = "A-01",
                    OverdueDays = 4,
                    DueDateSnapshot = today.AddDays(-4),
                    CalculatedForDate = today,
                    DailyRateSnapshot = 5000m,
                    CapMultiplierSnapshot = 1.5m,
                    CalculatedAmount = 20000m
                },
                new FineDetail
                {
                    LoanSlipDetailId = 4003,
                    BookTitleSnapshot = "Sách B",
                    BarcodeSnapshot = "B-01",
                    OverdueDays = 5,
                    DueDateSnapshot = today.AddDays(-5),
                    CalculatedForDate = today,
                    DailyRateSnapshot = 5000m,
                    CapMultiplierSnapshot = 1.5m,
                    CalculatedAmount = 25000m
                }
            ]
        };
        _billingDb.Fines.AddRange(legacy, consolidated);
        await _billingDb.SaveChangesAsync();

        _sender.Send(Arg.Any<GetAccountNamesQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, string> { [55] = "Doc Gia 55" });

        var allRes = await new GetAllFinesHandler(_billingDb, _sender)
            .Handle(new GetAllFinesRequest(null, 1, 10), CancellationToken.None);

        allRes.Success.Should().BeTrue();
        allRes.Data!.Items.Should().HaveCount(2);
        allRes.Data.Items.Single(x => x.Id == legacy.Id).Details.Should().BeEmpty();
        allRes.Data.Items.Single(x => x.Id == consolidated.Id).DetailCount.Should().Be(2);

        var myRes = await new GetMyFinesHandler(_billingDb)
            .Handle(new GetMyFinesRequest(55), CancellationToken.None);

        myRes.Success.Should().BeTrue();
        myRes.Data!.Should().HaveCount(2);
        myRes.Data.Single(x => x.Id == legacy.Id).Details.Should().BeEmpty();
        myRes.Data.Single(x => x.Id == consolidated.Id).Details.Should().HaveCount(2);
    }
}
