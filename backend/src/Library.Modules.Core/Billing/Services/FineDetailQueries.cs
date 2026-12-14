using Library.Modules.Core.Billing.Contracts;
using Library.Modules.Core.Billing.Data;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Billing.Services;

public static class FineDetailQueries
{
    public static async Task<Dictionary<long, List<FineItemDetailDto>>> LoadByFineIdsAsync(
        BillingDbContext db,
        IReadOnlyCollection<long> fineIds,
        CancellationToken ct)
    {
        if (fineIds.Count == 0)
        {
            return [];
        }

        var rows = await db.FineDetails
            .AsNoTracking()
            .Include(d => d.Segments)
            .Where(d => fineIds.Contains(d.FineId))
            .OrderBy(d => d.Id)
            .ToListAsync(ct);

        return rows
            .GroupBy(d => d.FineId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(d =>
                {
                    IReadOnlyList<FineDetailSegmentDto> segments = d.Segments.Count > 0
                        ? d.Segments
                            .OrderBy(s => s.FromDate)
                            .Select(s => new FineDetailSegmentDto(
                                s.FromDate,
                                s.ToDate,
                                s.Days,
                                s.DailyRate,
                                s.PolicyVersionNumber,
                                s.Amount))
                            .ToList()
                        : [
                            new FineDetailSegmentDto(
                                d.DueDateSnapshot.AddDays(1),
                                d.CalculatedForDate >= d.DueDateSnapshot.AddDays(1)
                                    ? d.CalculatedForDate
                                    : d.DueDateSnapshot.AddDays(d.OverdueDays),
                                d.OverdueDays,
                                d.DailyRateSnapshot,
                                1,
                                d.OverdueDays * d.DailyRateSnapshot)
                        ];

                    return new FineItemDetailDto(
                        d.Id,
                        d.LoanSlipDetailId,
                        d.LoanSlipId,
                        d.BookCopyId,
                        d.BookTitleSnapshot,
                        d.BarcodeSnapshot,
                        d.LoanDateSnapshot,
                        d.DueDateSnapshot,
                        d.CalculatedForDate,
                        d.OverdueDays,
                        d.BookValueSnapshot,
                        d.DailyRateSnapshot,
                        d.CapMultiplierSnapshot,
                        d.CalculatedAmount,
                        segments,
                        d.CapReduction,
                        d.FloorAdjustment);
                }).ToList());
    }
}
