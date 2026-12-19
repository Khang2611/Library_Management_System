using FluentValidation;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Catalog.Data;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.ReportIncident;

public sealed class ReportIncidentHandler : IRequestHandler<ReportIncidentRequest, ApiResponse<long>>
{
    private readonly CirculationDbContext _db;
    private readonly ISender _sender;
    private readonly IValidator<ReportIncidentRequest> _validator;
    private readonly IMediator _mediator;

    public ReportIncidentHandler(CirculationDbContext db, ISender sender, IValidator<ReportIncidentRequest> validator, IMediator mediator)
    {
        _db = db;
        _sender = sender;
        _validator = validator;
        _mediator = mediator;
    }

    public async Task<ApiResponse<long>> Handle(ReportIncidentRequest request, CancellationToken ct)
    {
        var val = await _validator.ValidateAsync(request, ct);
        if (!val.IsValid) return ApiResponse<long>.Fail(string.Join("; ", val.Errors.Select(e => e.ErrorMessage)));

        var detail = await _db.LoanSlipDetails.Include(d => d.LoanSlip)
            .FirstOrDefaultAsync(d => d.Id == request.LoanSlipDetailId, ct);
        if (detail == null) return ApiResponse<long>.Fail("Chi tiết phiếu mượn không tồn tại.");

        if (detail.Status != LoanDetailStatus.Borrowing && detail.Status != LoanDetailStatus.IncidentReported)
            return ApiResponse<long>.Fail("Bản sao sách này không ở trạng thái đang mượn hoặc chờ xác nhận sự cố.");

        var hasExistingIncident = await _db.Incidents
            .AnyAsync(i => i.LoanSlipDetailId == request.LoanSlipDetailId && i.Status != IncidentStatus.Cancelled, ct);
        if (hasExistingIncident)
            return ApiResponse<long>.Fail("Chi tiết phiếu mượn này đã được lập biên bản sự cố trước đó.");

        var incident = new Incident
        {
            LoanSlipDetailId = request.LoanSlipDetailId,
            LibrarianId = request.LibrarianId,
            IncidentType = request.IncidentType,
            Severity = request.Severity,
            Description = request.Description,
            CompensationAmount = request.CompensationAmount,
            RecordedAt = DateTime.UtcNow,
            Status = IncidentStatus.Recorded
        };

        _db.Incidents.Add(incident);

        var newStatus = request.IncidentType == IncidentType.Lost ? CopyStatus.Lost : CopyStatus.Maintenance;
        var newCondition = request.IncidentType == IncidentType.Lost
            ? CopyCondition.Lost
            : (request.Severity == IncidentSeverity.Minor ? CopyCondition.MinorDamage : CopyCondition.MajorDamage);

        await _sender.Send(new SetCopyStatusCommand(detail.BookCopyId, null, newStatus, newCondition), ct);

        detail.Status = request.IncidentType == IncidentType.Lost
            ? LoanDetailStatus.Lost
            : LoanDetailStatus.Damaged;
        detail.ActualReturnDate = VietnamTime.Today();
        detail.UpdatedAt = DateTime.UtcNow;
        detail.UpdatedBy = request.LibrarianId;

        var slip = await _db.LoanSlips.Include(l => l.Details)
            .FirstOrDefaultAsync(l => l.Id == detail.LoanSlipId, ct);
        if (slip != null && slip.Details.All(d => d.Status != LoanDetailStatus.Borrowing && d.Status != LoanDetailStatus.IncidentReported))
        {
            slip.Status = LoanStatus.Returned;
            slip.UpdatedAt = DateTime.UtcNow;
            slip.UpdatedBy = request.LibrarianId;
        }

        await _db.SaveChangesAsync(ct);

        // Tự động đóng báo cáo sự cố Pending của bạn đọc (nếu có) thành Approved và gắn IncidentId
        var pendingReports = await _db.IncidentReports
            .Where(r => r.LoanSlipDetailId == request.LoanSlipDetailId && r.Status == IncidentReportStatus.Pending)
            .ToListAsync(ct);
        if (pendingReports.Count > 0)
        {
            var now = DateTime.UtcNow;
            foreach (var r in pendingReports)
            {
                r.Status = IncidentReportStatus.Approved;
                r.LibrarianId = request.LibrarianId;
                r.IncidentId = incident.Id;
                r.ReviewedAt = now;
            }
            await _db.SaveChangesAsync(ct);

            foreach (var r in pendingReports)
            {
                await _mediator.Publish(new IncidentReportReviewedEvent(
                    r.Id,
                    r.LoanSlipDetailId,
                    r.ReporterAccountId,
                    detail.BookCopyId,
                    r.IncidentType.ToString(),
                    Approved: true,
                    RejectReason: null,
                    IncidentId: incident.Id,
                    CompensationAmount: incident.CompensationAmount,
                    ReviewedAt: now), ct);
            }
        }

        await _mediator.Publish(new IncidentReportedEvent(
            incident.Id, incident.LoanSlipDetailId, detail.LoanSlip.AccountId, incident.LibrarianId, incident.IncidentType, incident.Severity, incident.CompensationAmount), ct);

        return ApiResponse<long>.Ok(incident.Id);
    }
}