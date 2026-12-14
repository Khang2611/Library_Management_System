using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Billing.Features.IssueFine;
using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Billing.Features.EventHandlers;

public class LoanOverdueEventHandler : INotificationHandler<LoanOverdueEvent>
{
    private readonly BillingDbContext _db;
    private readonly ISender _sender;
    private readonly IClock _clock;

    public LoanOverdueEventHandler(BillingDbContext db, ISender sender, IClock clock)
    {
        _db = db;
        _sender = sender;
        _clock = clock;
    }

    public async Task Handle(LoanOverdueEvent notification, CancellationToken ct)
    {
        var today = _clock.Today();
        var startDate = notification.DueDate.AddDays(1);
        if (startDate > today) return;

        CopyInfo? copyInfo = null;
        if (notification.BookCopyId > 0)
        {
            var copies = await _sender.Send(new GetCopyInfosQuery([notification.BookCopyId]), ct);
            copies.TryGetValue(notification.BookCopyId, out copyInfo);
        }

        var timeline = await _sender.Send(new GetPolicyTimelineQuery(startDate, today), ct);
        var calc = OverdueFineCalculator.Calculate(notification.DueDate, today, copyInfo?.BookValue, timeline);
        if (calc.OverdueDays <= 0 || calc.FinalAmount <= 0m) return;

        if (_db.Database.IsNpgsql())
        {
            var lockKey = OverdueFineCalculator.GetAdvisoryLockKey(notification.LoanSlipDetailId);
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({lockKey})",
                ct);
        }

        // 1. Check active FineDetails (unified & consolidated overdue fines)
        var existingDetail = await _db.FineDetails
            .Include(d => d.Fine)
            .Include(d => d.Segments)
            .FirstOrDefaultAsync(d =>
                d.LoanSlipDetailId == notification.LoanSlipDetailId &&
                d.IsActive &&
                d.FineType == FineType.Overdue &&
                d.Fine.Status != FineStatus.Cancelled, ct);

        if (existingDetail != null)
        {
            // Only escalate an automated single-item unpaid fine; never mutate consolidated or settled fines
            if (existingDetail.Fine.Status == FineStatus.Unpaid)
            {
                var siblingCount = await _db.FineDetails
                    .CountAsync(d => d.FineId == existingDetail.FineId, ct);

                if (siblingCount == 1)
                {
                    var newAmount = Math.Max(existingDetail.Fine.Amount, calc.FinalAmount);
                    var needsUpdate = existingDetail.CalculatedForDate < today
                                   || existingDetail.OverdueDays != calc.OverdueDays
                                   || existingDetail.Fine.Amount != newAmount;

                    var capReduction = Math.Max(0m, calc.RawAmount - calc.FinalAmount);
                    var floorAdjustment = Math.Max(0m, newAmount - calc.FinalAmount);

                    if (needsUpdate || existingDetail.CapReduction != capReduction || existingDetail.FloorAdjustment != floorAdjustment)
                    {
                        existingDetail.OverdueDays = calc.OverdueDays;
                        existingDetail.CalculatedForDate = today;
                        existingDetail.BookValueSnapshot = copyInfo?.BookValue;
                        existingDetail.DailyRateSnapshot = calc.DailyRate;
                        existingDetail.CapMultiplierSnapshot = calc.CapMultiplier;
                        existingDetail.CapReduction = capReduction;
                        existingDetail.FloorAdjustment = floorAdjustment;
                        existingDetail.CalculatedAmount = newAmount;

                        existingDetail.Segments.Clear();
                        foreach (var seg in calc.Segments)
                        {
                            existingDetail.Segments.Add(new FineDetailSegment
                            {
                                FromDate = seg.FromDate,
                                ToDate = seg.ToDate,
                                Days = seg.Days,
                                DailyRate = seg.DailyRate,
                                PolicyVersionNumber = seg.VersionNumber,
                                Amount = seg.SegmentAmount
                            });
                        }

                        existingDetail.Fine.Amount = newAmount;
                        existingDetail.Fine.UpdatedAt = DateTime.UtcNow;
                        await _db.SaveChangesAsync(ct);
                    }
                }
            }
            return;
        }

        // 2. Check legacy non-cancelled overdue Fines without FineDetails
        var existingLegacyFine = await _db.Fines.FirstOrDefaultAsync(f =>
            f.LoanSlipDetailId == notification.LoanSlipDetailId &&
            f.FineType == FineType.Overdue &&
            f.Status != FineStatus.Cancelled, ct);

        if (existingLegacyFine != null)
        {
            if (existingLegacyFine.Status == FineStatus.Unpaid)
            {
                var newAmount = Math.Max(existingLegacyFine.Amount, calc.FinalAmount);
                if (existingLegacyFine.Amount != newAmount)
                {
                    existingLegacyFine.Amount = newAmount;
                    existingLegacyFine.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(ct);
                }
            }
            return;
        }

        var paymentDueDays = timeline.Count > 0
            ? timeline[^1].Policy.FinePaymentDueDays
            : (await _sender.Send(new GetLibraryPolicyQuery(today), ct)).FinePaymentDueDays;

        await _sender.Send(new IssueFineRequest(
            notification.AccountId,
            notification.LoanSlipDetailId,
            null,
            FineType.Overdue,
            calc.FinalAmount,
            today.AddDays(paymentDueDays),
            OverdueDays: calc.OverdueDays,
            DueDateSnapshot: notification.DueDate,
            BookValueSnapshot: copyInfo?.BookValue,
            BookCopyId: notification.BookCopyId > 0 ? notification.BookCopyId : null,
            BookTitleSnapshot: copyInfo?.BookTitle,
            BarcodeSnapshot: copyInfo?.Barcode), ct);
    }
}
