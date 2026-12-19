using FluentValidation;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Circulation.Features.ReportIncident;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.ReviewIncidentReport;

public sealed class ReviewIncidentReportHandler : IRequestHandler<ReviewIncidentReportRequest, ApiResponse<long>>
{
    private readonly CirculationDbContext _db;
    private readonly ISender _sender;
    private readonly IValidator<ReviewIncidentReportRequest> _validator;
    private readonly IMediator _mediator;

    public ReviewIncidentReportHandler(
        CirculationDbContext db,
        ISender sender,
        IValidator<ReviewIncidentReportRequest> validator,
        IMediator mediator)
    {
        _db = db;
        _sender = sender;
        _validator = validator;
        _mediator = mediator;
    }

    public async Task<ApiResponse<long>> Handle(ReviewIncidentReportRequest request, CancellationToken ct)
    {
        var val = await _validator.ValidateAsync(request, ct);
        if (!val.IsValid)
            return ApiResponse<long>.Fail(string.Join("; ", val.Errors.Select(e => e.ErrorMessage)));

        var report = await _db.IncidentReports
            .Include(r => r.LoanSlipDetail)
                .ThenInclude(d => d.LoanSlip)
            .FirstOrDefaultAsync(r => r.Id == request.ReportId, ct);

        if (report == null)
            return ApiResponse<long>.Fail("Báo cáo sự cố không tồn tại.");

        if (report.Status != IncidentReportStatus.Pending)
            return ApiResponse<long>.Fail("Báo cáo sự cố này đã được xử lý trước đó.");

        var now = DateTime.UtcNow;

        if (request.Approved)
        {
            var reportReq = new ReportIncidentRequest(
                report.LoanSlipDetailId,
                request.LibrarianId,
                report.IncidentType,
                request.Severity!.Value,
                report.Description,
                request.CompensationAmount!.Value);

            var incidentRes = await _sender.Send(reportReq, ct);
            if (!incidentRes.Success)
                return ApiResponse<long>.Fail(incidentRes.Error ?? "Không thể duyệt báo cáo sự cố.");

            return ApiResponse<long>.Ok(incidentRes.Data);
        }

        // Từ chối báo cáo: trả dòng mượn về Borrowing để tính quá hạn lại bình thường
        report.Status = IncidentReportStatus.Rejected;
        report.LibrarianId = request.LibrarianId;
        report.RejectReason = request.RejectReason!.Trim();
        report.ReviewedAt = now;

        var detail = report.LoanSlipDetail;
        DateOnly? overdueDueDate = null;
        if (detail.Status == LoanDetailStatus.IncidentReported)
        {
            detail.Status = LoanDetailStatus.Borrowing;
            detail.UpdatedAt = now;
            detail.UpdatedBy = request.LibrarianId;

            var today = VietnamTime.Today();
            var effectiveDueDate = detail.DueDate ?? detail.LoanSlip.DueDate;
            if (effectiveDueDate < today)
            {
                overdueDueDate = effectiveDueDate;
                if (detail.LoanSlip.Status == LoanStatus.Borrowing)
                {
                    detail.LoanSlip.Status = LoanStatus.Overdue;
                    detail.LoanSlip.UpdatedAt = now;
                    detail.LoanSlip.UpdatedBy = request.LibrarianId;
                }
            }
        }

        await _db.SaveChangesAsync(ct);

        if (overdueDueDate.HasValue)
        {
            await _mediator.Publish(new LoanOverdueEvent(
                detail.Id,
                detail.LoanSlip.AccountId,
                detail.BookCopyId,
                overdueDueDate.Value), ct);
        }

        await _mediator.Publish(new IncidentReportReviewedEvent(
            report.Id,
            report.LoanSlipDetailId,
            report.ReporterAccountId,
            report.LoanSlipDetail.BookCopyId,
            report.IncidentType.ToString(),
            Approved: false,
            RejectReason: report.RejectReason,
            IncidentId: null,
            CompensationAmount: null,
            ReviewedAt: now), ct);

        return ApiResponse<long>.Ok(report.Id);
    }
}

