using FluentValidation;
using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Library.Modules.Core.Billing.Features.IssueConsolidatedFine;

public sealed class IssueConsolidatedFineHandler
    : IRequestHandler<IssueConsolidatedFineCommand, ApiResponse<long>>
{
    public const string DuplicateConflictPrefix = "CONFLICT:";

    private readonly BillingDbContext _db;
    private readonly IValidator<IssueConsolidatedFineCommand> _validator;
    private readonly ISender _sender;
    private readonly IMediator _mediator;
    private readonly IClock _clock;

    public IssueConsolidatedFineHandler(
        BillingDbContext db,
        IValidator<IssueConsolidatedFineCommand> validator,
        ISender sender,
        IMediator mediator,
        IClock clock)
    {
        _db = db;
        _validator = validator;
        _sender = sender;
        _mediator = mediator;
        _clock = clock;
    }

    public async Task<ApiResponse<long>> Handle(IssueConsolidatedFineCommand request, CancellationToken ct)
    {
        var val = await _validator.ValidateAsync(request, ct);
        if (!val.IsValid)
        {
            return ApiResponse<long>.Fail(string.Join("; ", val.Errors.Select(e => e.ErrorMessage)));
        }

        var reader = await _sender.Send(new GetAccountContactQuery(request.AccountId), ct);
        if (reader == null)
        {
            return ApiResponse<long>.Fail("Tài khoản bạn đọc không tồn tại.");
        }

        if (!string.Equals(reader.Role, "Reader", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<long>.Fail("Chỉ có thể lập phiếu phạt quá hạn cho tài khoản bạn đọc (Reader).");
        }

        var orderedIds = request.LoanSlipDetailIds.Distinct().OrderBy(id => id).ToList();

        if (_db.Database.IsNpgsql())
        {
            // Lock in ascending LoanSlipDetailId order to guarantee deadlock-free concurrency control
            foreach (var detailId in orderedIds)
            {
                var lockKey = OverdueFineCalculator.GetAdvisoryLockKey(detailId);
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT pg_advisory_xact_lock({lockKey})",
                    ct);
            }
        }

        var eligibleLoanItems = await _sender.Send(
            new GetReaderLoanItemsForBillingQuery(
                request.AccountId,
                LockForUpdate: true,
                FilterLoanSlipDetailIds: orderedIds),
            ct);

        if (eligibleLoanItems.Count != orderedIds.Count)
        {
            var foundIds = eligibleLoanItems.Select(x => x.LoanSlipDetailId).ToHashSet();
            var missingIds = orderedIds.Where(id => !foundIds.Contains(id));
            return ApiResponse<long>.Fail(
                $"Một hoặc nhiều khoản mượn không thuộc bạn đọc này hoặc không ở trạng thái đang mượn hợp lệ (ID: {string.Join(", ", missingIds)}).");
        }

        // Cross-check duplicates across BOTH FineDetails and legacy Fines
        var conflictedDetailIds = await _db.FineDetails
            .AsNoTracking()
            .Where(d =>
                orderedIds.Contains(d.LoanSlipDetailId) &&
                d.IsActive &&
                d.FineType == FineType.Overdue &&
                d.Fine.Status != FineStatus.Cancelled)
            .Select(d => d.LoanSlipDetailId)
            .ToListAsync(ct);

        var conflictedLegacyIds = await _db.Fines
            .AsNoTracking()
            .Where(f =>
                f.LoanSlipDetailId.HasValue &&
                orderedIds.Contains(f.LoanSlipDetailId.Value) &&
                f.FineType == FineType.Overdue &&
                f.Status != FineStatus.Cancelled)
            .Select(f => f.LoanSlipDetailId!.Value)
            .ToListAsync(ct);

        var allConflictedIds = conflictedDetailIds.Concat(conflictedLegacyIds).Distinct().OrderBy(id => id).ToList();
        if (allConflictedIds.Count > 0)
        {
            return ApiResponse<long>.Fail(
                $"{DuplicateConflictPrefix} Các khoản mượn sau đã có phiếu phạt quá hạn còn hiệu lực: {string.Join(", ", allConflictedIds)}.");
        }

        var copyIds = eligibleLoanItems.Select(x => x.BookCopyId).Distinct().ToArray();
        var copies = await _sender.Send(new GetCopyInfosQuery(copyIds), ct);

        var today = _clock.Today();
        var itemMap = eligibleLoanItems.ToDictionary(x => x.LoanSlipDetailId);
        var fineDetails = new List<FineDetail>(orderedIds.Count);

        var minStartDate = eligibleLoanItems.Min(x => x.EffectiveDueDate.AddDays(1));
        var timeline = minStartDate <= today
            ? await _sender.Send(new GetPolicyTimelineQuery(minStartDate, today), ct)
            : [];

        foreach (var detailId in orderedIds)
        {
            var loanItem = itemMap[detailId];
            copies.TryGetValue(loanItem.BookCopyId, out var copyInfo);
            var bookValue = copyInfo?.BookValue;

            var calc = OverdueFineCalculator.Calculate(loanItem.EffectiveDueDate, today, bookValue, timeline);
            if (calc.OverdueDays <= 0 || calc.FinalAmount <= 0m)
            {
                return ApiResponse<long>.Fail(
                    $"Khoản mượn #{detailId} ({copyInfo?.BookTitle ?? $"Copy #{loanItem.BookCopyId}"}) chưa quá hạn, không thể lập phiếu phạt.");
            }

            fineDetails.Add(new FineDetail
            {
                LoanSlipDetailId = detailId,
                LoanSlipId = loanItem.LoanSlipId,
                BookCopyId = loanItem.BookCopyId,
                BookTitleSnapshot = copyInfo?.BookTitle ?? $"Bản sao #{loanItem.BookCopyId}",
                BarcodeSnapshot = copyInfo?.Barcode,
                LoanDateSnapshot = DateOnly.FromDateTime(VietnamTime.SpecifyUtc(loanItem.BorrowedAt).AddHours(VietnamTime.OffsetHours)),
                FineType = FineType.Overdue,
                IsActive = true,
                OverdueDays = calc.OverdueDays,
                DueDateSnapshot = loanItem.EffectiveDueDate,
                CalculatedForDate = today,
                BookValueSnapshot = bookValue,
                DailyRateSnapshot = calc.DailyRate,
                CapMultiplierSnapshot = calc.CapMultiplier,
                CapReduction = Math.Max(0m, calc.RawAmount - calc.FinalAmount),
                FloorAdjustment = 0m,
                CalculatedAmount = calc.FinalAmount,
                CreatedAt = DateTime.UtcNow,
                Segments = calc.Segments.Select(s => new FineDetailSegment
                {
                    FromDate = s.FromDate,
                    ToDate = s.ToDate,
                    Days = s.Days,
                    DailyRate = s.DailyRate,
                    PolicyVersionNumber = s.VersionNumber,
                    Amount = s.SegmentAmount
                }).ToList()
            });
        }

        var paymentDueDays = timeline.Count > 0
            ? timeline[^1].Policy.FinePaymentDueDays
            : (await _sender.Send(new GetLibraryPolicyQuery(today), ct)).FinePaymentDueDays;

        var totalAmount = fineDetails.Sum(d => d.CalculatedAmount);
        var fine = new Fine
        {
            AccountId = request.AccountId,
            LoanSlipDetailId = null, // Consolidated overdue fine uses FineDetails instead of header FK
            IncidentId = null,
            FineType = FineType.Overdue,
            Amount = totalAmount,
            PaymentDueDate = request.PaymentDueDate ?? today.AddDays(paymentDueDays),
            IssuedAt = DateTime.UtcNow,
            Status = FineStatus.Unpaid,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            Details = fineDetails
        };

        _db.Fines.Add(fine);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ApiResponse<long>.Fail(
                $"{DuplicateConflictPrefix} Khoản mượn đã được lập phiếu phạt quá hạn bởi giao dịch khác.");
        }

        await _mediator.Publish(new FineIssuedEvent(fine.Id, fine.AccountId, fine.Amount, fine.FineType), ct);

        return ApiResponse<long>.Ok(fine.Id);
    }
}
