using FluentAssertions;
using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Policy.Contracts;
using Library.UnitTests.TestHelpers;

namespace Library.UnitTests.Billing;

public class OverdueFineCalculatorTests
{
    [Fact]
    public void Calculate_Should_Return_Zero_When_Not_Overdue()
    {
        var due = new DateOnly(2026, 12, 5);
        var today = new DateOnly(2026, 12, 5);

        var result = OverdueFineCalculator.Calculate(
            due, today, 100000m, PolicyTestHelper.SingleSegmentTimeline(due, today));

        result.OverdueDays.Should().Be(0);
        result.FinalAmount.Should().Be(0m);
        result.IsCapped.Should().BeFalse();
        result.Segments.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_Should_Multiply_By_5000_When_Below_BookValue_Cap()
    {
        var due = new DateOnly(2026, 12, 1);
        var today = new DateOnly(2026, 12, 5); // 4 days

        var result = OverdueFineCalculator.Calculate(
            due, today, 100000m, PolicyTestHelper.SingleSegmentTimeline(due.AddDays(1), today)); // cap = 150000m

        result.OverdueDays.Should().Be(4);
        result.RawAmount.Should().Be(20000m);
        result.CapAmount.Should().Be(150000m);
        result.FinalAmount.Should().Be(20000m);
        result.IsCapped.Should().BeFalse();
        result.Segments.Should().ContainSingle();
    }

    [Fact]
    public void Calculate_Should_Cap_At_150_Percent_Of_BookValue()
    {
        var due = new DateOnly(2026, 10, 1);
        var today = new DateOnly(2026, 12, 1); // 61 days -> 305,000 raw

        var result = OverdueFineCalculator.Calculate(
            due, today, 100000m, PolicyTestHelper.SingleSegmentTimeline(due.AddDays(1), today)); // cap = 150,000

        result.OverdueDays.Should().Be(61);
        result.RawAmount.Should().Be(305000m);
        result.CapAmount.Should().Be(150000m);
        result.FinalAmount.Should().Be(150000m);
        result.IsCapped.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-50000.0)]
    public void Calculate_Should_Not_Cap_When_BookValue_Is_Null_Or_NonPositive(double? rawBookValue)
    {
        decimal? bookValue = rawBookValue.HasValue ? Convert.ToDecimal(rawBookValue.Value) : null;
        var due = new DateOnly(2026, 11, 1);
        var today = new DateOnly(2026, 12, 1); // 30 days -> 150,000

        var result = OverdueFineCalculator.Calculate(
            due, today, bookValue, PolicyTestHelper.SingleSegmentTimeline(due.AddDays(1), today));

        result.CapAmount.Should().BeNull();
        result.IsCapped.Should().BeFalse();
        result.FinalAmount.Should().Be(150000m);
    }

    [Fact]
    public void Calculate_Should_Sum_Two_Segments_Without_Cap_When_BookValue_Is_Zero()
    {
        // 6 days @ 5,000 + 4 days @ 7,000 = 58,000 (BookValue = 0)
        var due = new DateOnly(2026, 11, 30);
        var today = new DateOnly(2026, 12, 10); // 10 days: Dec 1..Dec 6 (6d), Dec 7..Dec 10 (4d)

        var v1 = PolicyTestHelper.DefaultPolicy with { VersionId = 1, VersionNumber = 1, EffectiveFrom = new DateOnly(2026, 1, 1), FineDailyRate = 5000m, FineCapMultiplier = 1.5m };
        var v2 = PolicyTestHelper.DefaultPolicy with { VersionId = 2, VersionNumber = 2, EffectiveFrom = new DateOnly(2026, 12, 7), FineDailyRate = 7000m, FineCapMultiplier = 1.5m };

        IReadOnlyList<PolicyTimelineSegmentDto> timeline =
        [
            new(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 6), v1),
            new(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 10), v2)
        ];

        var result = OverdueFineCalculator.Calculate(due, today, 0m, timeline);

        result.OverdueDays.Should().Be(10);
        result.RawAmount.Should().Be(58000m);
        result.FinalAmount.Should().Be(58000m);
        result.IsCapped.Should().BeFalse();
        result.DailyRate.Should().Be(7000m);
        result.Segments.Should().HaveCount(2);
        result.Segments[0].Days.Should().Be(6);
        result.Segments[0].SegmentAmount.Should().Be(30000m);
        result.Segments[1].Days.Should().Be(4);
        result.Segments[1].SegmentAmount.Should().Be(28000m);
    }

    [Fact]
    public void Calculate_Should_Cap_MultiSegment_Total_Using_End_Date_CapMultiplier()
    {
        // Same 58,000 raw, BookValue = 20,000, CapMultiplier = 1.5 -> 30,000 & IsCapped = true
        var due = new DateOnly(2026, 11, 30);
        var today = new DateOnly(2026, 12, 10);

        var v1 = PolicyTestHelper.DefaultPolicy with { VersionId = 1, VersionNumber = 1, EffectiveFrom = new DateOnly(2026, 1, 1), FineDailyRate = 5000m, FineCapMultiplier = 2.0m };
        var v2 = PolicyTestHelper.DefaultPolicy with { VersionId = 2, VersionNumber = 2, EffectiveFrom = new DateOnly(2026, 12, 7), FineDailyRate = 7000m, FineCapMultiplier = 1.5m };

        IReadOnlyList<PolicyTimelineSegmentDto> timeline =
        [
            new(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 6), v1),
            new(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 10), v2)
        ];

        var result = OverdueFineCalculator.Calculate(due, today, 20000m, timeline);

        result.RawAmount.Should().Be(58000m);
        result.CapMultiplier.Should().Be(1.5m);
        result.CapAmount.Should().Be(30000m);
        result.FinalAmount.Should().Be(30000m);
        result.IsCapped.Should().BeTrue();
    }

    [Fact]
    public void Calculate_Should_Handle_Three_Consecutive_Segments_And_Exact_Effective_Boundary()
    {
        // Due = Dec 1 -> overdue starts Dec 2.
        // V1: Dec 2..Dec 4 (3d * 5,000 = 15,000)
        // V2: Dec 5..Dec 7 (3d * 8,000 = 24,000) - exact boundary Dec 5
        // V3: Dec 8..Dec 9 (2d * 10,000 = 20,000) - exact boundary Dec 8
        var due = new DateOnly(2026, 12, 1);
        var today = new DateOnly(2026, 12, 9);

        var v1 = PolicyTestHelper.DefaultPolicy with { VersionId = 1, VersionNumber = 1, EffectiveFrom = new DateOnly(2026, 1, 1), FineDailyRate = 5000m };
        var v2 = PolicyTestHelper.DefaultPolicy with { VersionId = 2, VersionNumber = 2, EffectiveFrom = new DateOnly(2026, 12, 5), FineDailyRate = 8000m };
        var v3 = PolicyTestHelper.DefaultPolicy with { VersionId = 3, VersionNumber = 3, EffectiveFrom = new DateOnly(2026, 12, 8), FineDailyRate = 10000m };

        IReadOnlyList<PolicyTimelineSegmentDto> timeline =
        [
            new(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 4), v1),
            new(new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 7), v2),
            new(new DateOnly(2026, 12, 8), new DateOnly(2026, 12, 9), v3)
        ];

        var result = OverdueFineCalculator.Calculate(due, today, null, timeline);

        result.OverdueDays.Should().Be(8);
        result.FinalAmount.Should().Be(59000m);
        result.Segments.Should().HaveCount(3);
        result.Segments[0].VersionNumber.Should().Be(1);
        result.Segments[1].VersionNumber.Should().Be(2);
        result.Segments[2].VersionNumber.Should().Be(3);
    }

    [Fact]
    public void LoanSlipDetail_GetEffectiveDueDate_Should_Respect_Latest_Approved_Renewal()
    {
        var detail = new LoanSlipDetail
        {
            DueDate = null,
            LoanSlip = new LoanSlip { DueDate = new DateOnly(2026, 11, 10) },
            Renewals =
            [
                new Renewal { Status = RenewalStatus.Pending, NewDueDate = new DateOnly(2026, 12, 20) },
                new Renewal { Status = RenewalStatus.Rejected, NewDueDate = new DateOnly(2026, 12, 25) },
                new Renewal { Status = RenewalStatus.Approved, NewDueDate = new DateOnly(2026, 11, 24) },
                new Renewal { Status = RenewalStatus.Approved, NewDueDate = new DateOnly(2026, 12, 1) },
            ]
        };

        detail.GetEffectiveDueDate().Should().Be(new DateOnly(2026, 12, 1));
    }
}
