using FluentValidation;
using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Library.Modules.Core.Billing.Features.IssueFine;

public sealed class IssueFineHandler : IRequestHandler<IssueFineRequest, ApiResponse<long>>
{
    private readonly BillingDbContext _db;
    private readonly IValidator<IssueFineRequest> _validator;
    private readonly IMediator _mediator;
    private readonly IClock _clock;

    public IssueFineHandler(
        BillingDbContext db,
        IValidator<IssueFineRequest> validator,
        IMediator mediator,
        IClock clock)
    {
        _db = db;
        _validator = validator;
        _mediator = mediator;
        _clock = clock;
    }

    public async Task<ApiResponse<long>> Handle(IssueFineRequest request, CancellationToken ct)
    {
        var val = await _validator.ValidateAsync(request, ct);
        if (!val.IsValid) return ApiResponse<long>.Fail(string.Join("; ", val.Errors.Select(e => e.ErrorMessage)));

        // Idempotency for Incident compensation fines (excluding Cancelled)
        if (request.IncidentId.HasValue && request.IncidentId.Value > 0)
        {
            var existingFine = await _db.Fines
                .FirstOrDefaultAsync(f =>
                    f.IncidentId == request.IncidentId.Value &&
                    f.Status != FineStatus.Cancelled, ct);
            if (existingFine != null)
            {
                return ApiResponse<long>.Ok(existingFine.Id);
            }
        }

        var isItemOverdueFine = request.LoanSlipDetailId.HasValue
            && request.LoanSlipDetailId.Value > 0
            && request.FineType == FineType.Overdue;

        if (isItemOverdueFine)
        {
            var lsdId = request.LoanSlipDetailId!.Value;

            if (_db.Database.IsNpgsql())
            {
                var lockKey = OverdueFineCalculator.GetAdvisoryLockKey(lsdId);
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT pg_advisory_xact_lock({lockKey})",
                    ct);
            }

            var hasActiveDetail = await _db.FineDetails
                .AnyAsync(d =>
                    d.LoanSlipDetailId == lsdId &&
                    d.IsActive &&
                    d.FineType == FineType.Overdue &&
                    d.Fine.Status != FineStatus.Cancelled, ct);

            var hasActiveLegacy = await _db.Fines
                .AnyAsync(f =>
                    f.LoanSlipDetailId == lsdId &&
                    f.FineType == FineType.Overdue &&
                    f.Status != FineStatus.Cancelled, ct);

            if (hasActiveDetail || hasActiveLegacy)
            {
                return ApiResponse<long>.Fail("Khoản mượn này đã có phiếu phạt quá hạn còn hiệu lực.");
            }
        }

        var today = _clock.Today();
        var fine = new Fine
        {
            AccountId = request.AccountId,
            LoanSlipDetailId = isItemOverdueFine ? null : request.LoanSlipDetailId,
            IncidentId = request.IncidentId,
            FineType = request.FineType,
            Amount = request.Amount,
            PaymentDueDate = request.PaymentDueDate,
            IssuedAt = DateTime.UtcNow,
            Status = FineStatus.Unpaid,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
        };

        if (isItemOverdueFine)
        {
            var dueDateSnapshot = request.DueDateSnapshot ?? today.AddDays(-Math.Max(1, request.OverdueDays ?? 1));
            var overdueDays = request.OverdueDays is > 0
                ? request.OverdueDays.Value
                : Math.Max(1, today.DayNumber - dueDateSnapshot.DayNumber);

            var startDate = dueDateSnapshot.AddDays(1);
            var timeline = startDate <= today
                ? await _mediator.Send(new GetPolicyTimelineQuery(startDate, today), ct)
                : [];
            var calc = OverdueFineCalculator.Calculate(dueDateSnapshot, today, request.BookValueSnapshot, timeline);

            decimal dailyRateSnapshot;
            decimal capMultiplierSnapshot;
            if (calc.Segments.Count > 0)
            {
                dailyRateSnapshot = calc.DailyRate;
                capMultiplierSnapshot = calc.CapMultiplier;
            }
            else
            {
                var policy = await _mediator.Send(new GetLibraryPolicyQuery(today), ct);
                dailyRateSnapshot = policy.FineDailyRate;
                capMultiplierSnapshot = policy.FineCapMultiplier;
            }

            fine.Details.Add(new FineDetail
            {
                LoanSlipDetailId = request.LoanSlipDetailId!.Value,
                BookCopyId = request.BookCopyId,
                BookTitleSnapshot = request.BookTitleSnapshot,
                BarcodeSnapshot = request.BarcodeSnapshot,
                FineType = FineType.Overdue,
                IsActive = true,
                OverdueDays = overdueDays,
                DueDateSnapshot = dueDateSnapshot,
                CalculatedForDate = today,
                BookValueSnapshot = request.BookValueSnapshot,
                DailyRateSnapshot = dailyRateSnapshot,
                CapMultiplierSnapshot = capMultiplierSnapshot,
                CapReduction = calc.Segments.Count > 0 ? Math.Max(0m, calc.RawAmount - calc.FinalAmount) : 0m,
                FloorAdjustment = calc.Segments.Count > 0 ? Math.Max(0m, request.Amount - calc.FinalAmount) : 0m,
                CalculatedAmount = request.Amount,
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

        _db.Set<Fine>().Add(fine);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ApiResponse<long>.Fail("Khoản mượn này đã được lập phiếu phạt quá hạn bởi một giao dịch khác.");
        }

        if (fine.Amount > 0)
        {
            await _mediator.Publish(new FineIssuedEvent(fine.Id, fine.AccountId, fine.Amount, fine.FineType), ct);
        }

        return ApiResponse<long>.Ok(fine.Id);
    }
}
