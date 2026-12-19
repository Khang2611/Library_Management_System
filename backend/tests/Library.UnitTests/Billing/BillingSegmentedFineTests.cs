using FluentAssertions;
using Library.Modules.Core.Billing.Contracts;
using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Billing.Features.EventHandlers;
using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Catalog.Data;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared.Events;
using Library.UnitTests.TestHelpers;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Library.UnitTests.Billing;

public class BillingSegmentedFineTests
{
    [Fact]
    public async Task LoanOverdueEventHandler_Should_Never_Decrease_Existing_Unpaid_Fine_When_Cap_Drops()
    {
        using var db = TestDbContextFactory.CreateBillingDbContext();
        var sender = Substitute.For<ISender>();
        var dueDate = new DateOnly(2026, 12, 1);
        var today = new DateOnly(2026, 12, 11); // 10 days overdue -> raw 50,000
        var clock = new FakeClock(today);

        // Existing automated single-item unpaid fine issued earlier at 30,000đ (BookValue=20,000, Cap=1.5 -> 30,000)
        var fine = new Fine
        {
            AccountId = 10,
            FineType = FineType.Overdue,
            Amount = 30000m,
            Status = FineStatus.Unpaid,
            Details =
            [
                new FineDetail
                {
                    LoanSlipDetailId = 501,
                    FineType = FineType.Overdue,
                    IsActive = true,
                    OverdueDays = 9,
                    DueDateSnapshot = dueDate,
                    CalculatedForDate = new DateOnly(2026, 12, 10),
                    BookValueSnapshot = 20000m,
                    DailyRateSnapshot = 5000m,
                    CapMultiplierSnapshot = 1.5m,
                    CalculatedAmount = 30000m
                }
            ]
        };
        db.Fines.Add(fine);
        await db.SaveChangesAsync();

        sender.Send(Arg.Any<GetCopyInfosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, CopyInfo>
            {
                [100] = new CopyInfo(100, "BC-100", 1, "Book", true, CopyCondition.Good, CopyStatus.Borrowed, null, 20000m)
            });

        // CapMultiplier drops from 1.5 to 1.0 -> new cap = 20,000 < existing 30,000
        var lowerCapPolicy = PolicyTestHelper.DefaultPolicy with
        {
            VersionId = 2,
            VersionNumber = 2,
            FineDailyRate = 5000m,
            FineCapMultiplier = 1.0m
        };
        sender.Send(Arg.Any<GetPolicyTimelineQuery>(), Arg.Any<CancellationToken>())
            .Returns([new PolicyTimelineSegmentDto(dueDate.AddDays(1), today, lowerCapPolicy)]);

        var handler = new LoanOverdueEventHandler(db, sender, clock);
        await handler.Handle(new LoanOverdueEvent(501, 10, 100, dueDate), CancellationToken.None);

        var updatedFine = await db.Fines.Include(f => f.Details).ThenInclude(d => d.Segments).FirstAsync();
        var detail = updatedFine.Details.First();
        var segmentSum = detail.Segments.Sum(s => s.Amount);

        updatedFine.Amount.Should().Be(30000m);
        detail.CalculatedAmount.Should().Be(30000m);
        segmentSum.Should().Be(50000m);
        detail.CapReduction.Should().Be(30000m); // 50,000 - 20,000
        detail.FloorAdjustment.Should().Be(10000m); // 30,000 - 20,000
        (segmentSum - detail.CapReduction + detail.FloorAdjustment).Should().Be(detail.CalculatedAmount);

        var loaded = await FineDetailQueries.LoadByFineIdsAsync(db, [updatedFine.Id], CancellationToken.None);
        loaded[updatedFine.Id][0].CapReduction.Should().Be(30000m);
        loaded[updatedFine.Id][0].FloorAdjustment.Should().Be(10000m);
    }

    [Fact]
    public async Task LoanOverdueEventHandler_Should_Record_CapReduction_And_Preserve_Invariant_When_Capped()
    {
        using var db = TestDbContextFactory.CreateBillingDbContext();
        var sender = Substitute.For<ISender>();
        var dueDate = new DateOnly(2026, 12, 1);
        var today = new DateOnly(2026, 12, 11); // 10 days * 5,000 = 50,000; BookValue 20,000 * 1.5 = 30,000
        var clock = new FakeClock(today);

        sender.Send(Arg.Any<GetCopyInfosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, CopyInfo>
            {
                [100] = new CopyInfo(100, "BC-100", 1, "Book", true, CopyCondition.Good, CopyStatus.Borrowed, null, 20000m)
            });

        var p = PolicyTestHelper.DefaultPolicy;
        sender.Send(Arg.Any<GetPolicyTimelineQuery>(), Arg.Any<CancellationToken>())
            .Returns([new PolicyTimelineSegmentDto(dueDate.AddDays(1), today, p)]);

        var fine = new Fine
        {
            AccountId = 10,
            FineType = FineType.Overdue,
            Amount = 25000m,
            Status = FineStatus.Unpaid,
            Details =
            [
                new FineDetail
                {
                    LoanSlipDetailId = 502,
                    FineType = FineType.Overdue,
                    IsActive = true,
                    OverdueDays = 5,
                    DueDateSnapshot = dueDate,
                    CalculatedForDate = new DateOnly(2026, 12, 6),
                    BookValueSnapshot = 20000m,
                    DailyRateSnapshot = 5000m,
                    CapMultiplierSnapshot = 1.5m,
                    CalculatedAmount = 25000m
                }
            ]
        };
        db.Fines.Add(fine);
        await db.SaveChangesAsync();

        var handler = new LoanOverdueEventHandler(db, sender, clock);
        await handler.Handle(new LoanOverdueEvent(502, 10, 100, dueDate), CancellationToken.None);

        var detail = await db.FineDetails.Include(d => d.Segments).FirstAsync(d => d.LoanSlipDetailId == 502);
        var segmentSum = detail.Segments.Sum(s => s.Amount);

        segmentSum.Should().Be(50000m);
        detail.CapReduction.Should().Be(20000m);
        detail.FloorAdjustment.Should().Be(0m);
        detail.CalculatedAmount.Should().Be(30000m);
        (segmentSum - detail.CapReduction + detail.FloorAdjustment).Should().Be(detail.CalculatedAmount);
    }

    [Fact]
    public async Task FineDetailQueries_Should_Display_Legacy_FineDetail_Without_Segments_Cleanly()
    {
        using var db = TestDbContextFactory.CreateBillingDbContext();
        var fine = new Fine
        {
            AccountId = 10,
            FineType = FineType.Overdue,
            Amount = 15000m,
            Status = FineStatus.Unpaid,
            Details =
            [
                new FineDetail
                {
                    LoanSlipDetailId = 600,
                    FineType = FineType.Overdue,
                    IsActive = true,
                    OverdueDays = 3,
                    DueDateSnapshot = new DateOnly(2026, 12, 1),
                    CalculatedForDate = new DateOnly(2026, 12, 4),
                    DailyRateSnapshot = 5000m,
                    CapMultiplierSnapshot = 1.5m,
                    CalculatedAmount = 15000m
                }
            ]
        };
        db.Fines.Add(fine);
        await db.SaveChangesAsync();

        var loaded = await FineDetailQueries.LoadByFineIdsAsync(db, [fine.Id], CancellationToken.None);
        loaded.Should().ContainKey(fine.Id);
        var dto = loaded[fine.Id].Single();
        dto.Segments.Should().ContainSingle();
        dto.Segments![0].Days.Should().Be(3);
        dto.Segments![0].Amount.Should().Be(15000m);
        dto.CapReduction.Should().Be(0m);
        dto.FloorAdjustment.Should().Be(0m);
    }

    [Fact]
    public async Task PartC_Rate_Decrease_From_Day_7_Should_Increase_Total_And_Not_Trigger_FloorAdjustment()
    {
        // Hypothesis C: v1 = 5,000 for days 1..6, v2 = 3,000 from day 7 onwards.
        // Day 6 = 30,000; Day 10 = 6*5,000 + 4*3,000 = 42,000 (strictly increases; max() floor branch not triggered).
        using var db = TestDbContextFactory.CreateBillingDbContext();
        var sender = Substitute.For<ISender>();
        var dueDate = new DateOnly(2026, 12, 1);
        var day6 = new DateOnly(2026, 12, 7);
        var day10 = new DateOnly(2026, 12, 11);
        var clock = new FakeClock(day10);

        var v1 = PolicyTestHelper.DefaultPolicy with { VersionId = 1, VersionNumber = 1, EffectiveFrom = new DateOnly(2026, 1, 1), FineDailyRate = 5000m };
        var v2 = PolicyTestHelper.DefaultPolicy with { VersionId = 2, VersionNumber = 2, EffectiveFrom = new DateOnly(2026, 12, 8), FineDailyRate = 3000m };

        // Day 6 fine already issued at 30,000
        var fine = new Fine
        {
            AccountId = 10,
            FineType = FineType.Overdue,
            Amount = 30000m,
            Status = FineStatus.Unpaid,
            Details =
            [
                new FineDetail
                {
                    LoanSlipDetailId = 701,
                    FineType = FineType.Overdue,
                    IsActive = true,
                    OverdueDays = 6,
                    DueDateSnapshot = dueDate,
                    CalculatedForDate = day6,
                    DailyRateSnapshot = 5000m,
                    CapMultiplierSnapshot = 1.5m,
                    CalculatedAmount = 30000m
                }
            ]
        };
        db.Fines.Add(fine);
        await db.SaveChangesAsync();

        sender.Send(Arg.Any<GetCopyInfosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, CopyInfo>());

        sender.Send(Arg.Any<GetPolicyTimelineQuery>(), Arg.Any<CancellationToken>())
            .Returns([
                new PolicyTimelineSegmentDto(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 7), v1),
                new PolicyTimelineSegmentDto(new DateOnly(2026, 12, 8), day10, v2)
            ]);

        var handler = new LoanOverdueEventHandler(db, sender, clock);
        await handler.Handle(new LoanOverdueEvent(701, 10, 100, dueDate), CancellationToken.None);

        var updatedFine = await db.Fines.Include(f => f.Details).ThenInclude(d => d.Segments).FirstAsync();
        var detail = updatedFine.Details.First();

        updatedFine.Amount.Should().Be(42000m);
        detail.CalculatedAmount.Should().Be(42000m);
        detail.FloorAdjustment.Should().Be(0m);
        detail.CapReduction.Should().Be(0m);
        detail.Segments.Should().HaveCount(2);
    }
}
