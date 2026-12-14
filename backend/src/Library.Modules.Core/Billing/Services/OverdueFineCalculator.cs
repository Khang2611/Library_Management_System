using Library.Modules.Core.Policy.Contracts;

namespace Library.Modules.Core.Billing.Services;

public sealed record OverdueFineSegment(
    DateOnly FromDate,
    DateOnly ToDate,
    int Days,
    decimal DailyRate,
    int VersionNumber,
    decimal SegmentAmount
);

public sealed record OverdueFineCalculationResult(
    int OverdueDays,
    decimal DailyRate,
    decimal CapMultiplier,
    decimal RawAmount,
    decimal? CapAmount,
    decimal FinalAmount,
    bool IsCapped,
    IReadOnlyList<OverdueFineSegment> Segments
);

/// <summary>
/// Pure segmented overdue fine calculator.
/// </summary>
public static class OverdueFineCalculator
{
    private const long AdvisoryLockMask = 0x46494E45_00000000L; // 'FINE' namespace

    public static long GetAdvisoryLockKey(long loanSlipDetailId)
        => unchecked(AdvisoryLockMask ^ loanSlipDetailId);

    public static OverdueFineCalculationResult Calculate(
        DateOnly effectiveDueDate,
        DateOnly referenceDate,
        decimal? bookValue,
        IReadOnlyList<PolicyTimelineSegmentDto> timeline)
    {
        var lastPolicy = timeline.Count > 0 ? timeline[^1].Policy : null;
        var capMultiplier = lastPolicy?.FineCapMultiplier ?? 0m;
        var dailyRate = lastPolicy?.FineDailyRate ?? 0m;

        decimal? capAmount = bookValue is > 0m && capMultiplier > 0m
            ? decimal.Round(bookValue.Value * capMultiplier, 2, MidpointRounding.AwayFromZero)
            : null;

        var overdueDays = referenceDate.DayNumber - effectiveDueDate.DayNumber;
        if (overdueDays <= 0 || timeline.Count == 0)
        {
            return new OverdueFineCalculationResult(
                OverdueDays: 0,
                DailyRate: dailyRate,
                CapMultiplier: capMultiplier,
                RawAmount: 0m,
                CapAmount: capAmount,
                FinalAmount: 0m,
                IsCapped: false,
                Segments: []);
        }

        var startDate = effectiveDueDate.AddDays(1);
        var segments = new List<OverdueFineSegment>(timeline.Count);
        PolicyTimelineSegmentDto? endSegment = null;

        foreach (var seg in timeline)
        {
            var segFrom = seg.FromDate < startDate ? startDate : seg.FromDate;
            var segTo = seg.ToDate > referenceDate ? referenceDate : seg.ToDate;
            if (segTo < segFrom)
            {
                continue;
            }

            var days = segTo.DayNumber - segFrom.DayNumber + 1;
            var segAmount = days * seg.Policy.FineDailyRate;
            segments.Add(new OverdueFineSegment(
                FromDate: segFrom,
                ToDate: segTo,
                Days: days,
                DailyRate: seg.Policy.FineDailyRate,
                VersionNumber: seg.Policy.VersionNumber,
                SegmentAmount: segAmount));

            if (segTo == referenceDate)
            {
                endSegment = seg;
            }
        }

        var effectiveEndPolicy = endSegment?.Policy ?? lastPolicy!;
        capMultiplier = effectiveEndPolicy.FineCapMultiplier;
        dailyRate = effectiveEndPolicy.FineDailyRate;
        capAmount = bookValue is > 0m
            ? decimal.Round(bookValue.Value * capMultiplier, 2, MidpointRounding.AwayFromZero)
            : null;

        var rawAmount = segments.Sum(s => s.SegmentAmount);
        var isCapped = capAmount.HasValue && rawAmount > capAmount.Value;
        var finalAmount = isCapped ? capAmount!.Value : rawAmount;

        return new OverdueFineCalculationResult(
            OverdueDays: overdueDays,
            DailyRate: dailyRate,
            CapMultiplier: capMultiplier,
            RawAmount: rawAmount,
            CapAmount: capAmount,
            FinalAmount: finalAmount,
            IsCapped: isCapped,
            Segments: segments);
    }
}
