using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Billing.Features.GetReaderOverdueCandidates;

public sealed class GetReaderOverdueCandidatesHandler
    : IRequestHandler<GetReaderOverdueCandidatesRequest, ApiResponse<ReaderOverdueCandidatesResult>>
{
    private readonly BillingDbContext _db;
    private readonly ISender _sender;
    private readonly IClock _clock;

    public GetReaderOverdueCandidatesHandler(BillingDbContext db, ISender sender, IClock clock)
    {
        _db = db;
        _sender = sender;
        _clock = clock;
    }

    public async Task<ApiResponse<ReaderOverdueCandidatesResult>> Handle(
        GetReaderOverdueCandidatesRequest request,
        CancellationToken ct)
    {
        if (request.ReaderId <= 0)
        {
            return ApiResponse<ReaderOverdueCandidatesResult>.Fail("Mã tài khoản bạn đọc không hợp lệ.");
        }

        var reader = await _sender.Send(new GetAccountContactQuery(request.ReaderId), ct);
        if (reader == null)
        {
            return ApiResponse<ReaderOverdueCandidatesResult>.Fail("Tài khoản bạn đọc không tồn tại.");
        }

        if (!string.Equals(reader.Role, "Reader", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<ReaderOverdueCandidatesResult>.Fail("Chỉ có thể lập phiếu phạt quá hạn cho tài khoản bạn đọc (Reader).");
        }

        var activeLoanItems = await _sender.Send(
            new GetReaderLoanItemsForBillingQuery(request.ReaderId, LockForUpdate: false),
            ct);

        var readerDto = new ReaderCandidateInfoDto(
            reader.AccountId,
            reader.Username,
            reader.FullName,
            reader.Email,
            reader.PhoneNumber,
            reader.Role,
            reader.Status);

        if (activeLoanItems.Count == 0)
        {
            return ApiResponse<ReaderOverdueCandidatesResult>.Ok(
                new ReaderOverdueCandidatesResult(readerDto, [], 0, 0, 0));
        }

        var copyIds = activeLoanItems.Select(x => x.BookCopyId).Distinct().ToArray();
        var copies = await _sender.Send(new GetCopyInfosQuery(copyIds), ct);

        var detailIds = activeLoanItems.Select(x => x.LoanSlipDetailId).Distinct().ToArray();

        // Check active overdue fines in both FineDetails and legacy Fines
        var activeDetailFines = await _db.FineDetails
            .AsNoTracking()
            .Include(d => d.Fine)
            .Where(d =>
                detailIds.Contains(d.LoanSlipDetailId) &&
                d.IsActive &&
                d.FineType == FineType.Overdue &&
                d.Fine.Status != FineStatus.Cancelled)
            .Select(d => new { d.LoanSlipDetailId, d.FineId, Status = d.Fine.Status.ToString() })
            .ToListAsync(ct);

        var activeLegacyFines = await _db.Fines
            .AsNoTracking()
            .Where(f =>
                f.LoanSlipDetailId.HasValue &&
                detailIds.Contains(f.LoanSlipDetailId.Value) &&
                f.FineType == FineType.Overdue &&
                f.Status != FineStatus.Cancelled)
            .Select(f => new { LoanSlipDetailId = f.LoanSlipDetailId!.Value, FineId = f.Id, Status = f.Status.ToString() })
            .ToListAsync(ct);

        var existingFineByDetail = new Dictionary<long, (long FineId, string Status)>();
        foreach (var item in activeDetailFines)
        {
            existingFineByDetail[item.LoanSlipDetailId] = (item.FineId, item.Status);
        }
        foreach (var item in activeLegacyFines)
        {
            existingFineByDetail.TryAdd(item.LoanSlipDetailId, (item.FineId, item.Status));
        }

        var today = _clock.Today();
        var minStartDate = activeLoanItems.Min(x => x.EffectiveDueDate.AddDays(1));
        var timeline = minStartDate <= today
            ? await _sender.Send(new GetPolicyTimelineQuery(minStartDate, today), ct)
            : [];

        var candidateItems = new List<ReaderLoanFineCandidateDto>(activeLoanItems.Count);

        foreach (var loanItem in activeLoanItems)
        {
            copies.TryGetValue(loanItem.BookCopyId, out var copyInfo);
            var bookValue = copyInfo?.BookValue;
            var calc = OverdueFineCalculator.Calculate(loanItem.EffectiveDueDate, today, bookValue, timeline);
            var isOverdue = calc.OverdueDays > 0;
            var hasExistingFine = existingFineByDetail.TryGetValue(loanItem.LoanSlipDetailId, out var existingFine);
            var selectable = isOverdue && !hasExistingFine && calc.FinalAmount > 0m;

            candidateItems.Add(new ReaderLoanFineCandidateDto(
                LoanSlipDetailId: loanItem.LoanSlipDetailId,
                LoanSlipId: loanItem.LoanSlipId,
                BookCopyId: loanItem.BookCopyId,
                BookId: copyInfo?.BookId ?? 0,
                BookTitle: copyInfo?.BookTitle ?? $"Bản sao #{loanItem.BookCopyId}",
                Barcode: copyInfo?.Barcode ?? $"COPY-{loanItem.BookCopyId}",
                BorrowedAt: VietnamTime.SpecifyUtc(loanItem.BorrowedAt),
                DueDate: loanItem.EffectiveDueDate,
                IsOverdue: isOverdue,
                OverdueDays: calc.OverdueDays,
                BookValue: bookValue,
                DailyRate: calc.DailyRate,
                CapMultiplier: calc.CapMultiplier,
                RawAmount: calc.RawAmount,
                CapAmount: calc.CapAmount,
                EstimatedFineAmount: isOverdue ? calc.FinalAmount : 0m,
                IsCapped: isOverdue && calc.IsCapped,
                HasActiveOverdueFine: hasExistingFine,
                ExistingFineId: hasExistingFine ? existingFine.FineId : null,
                ExistingFineStatus: hasExistingFine ? existingFine.Status : null,
                Selectable: selectable,
                Segments: calc.Segments.Select(s => new FineDetailSegmentDto(
                    s.FromDate, s.ToDate, s.Days, s.DailyRate, s.VersionNumber, s.SegmentAmount)).ToList()));
        }

        var overdueCount = candidateItems.Count(i => i.IsOverdue);
        var eligibleCount = candidateItems.Count(i => i.Selectable);

        return ApiResponse<ReaderOverdueCandidatesResult>.Ok(
            new ReaderOverdueCandidatesResult(
                readerDto,
                candidateItems,
                candidateItems.Count,
                overdueCount,
                eligibleCount));
    }
}
