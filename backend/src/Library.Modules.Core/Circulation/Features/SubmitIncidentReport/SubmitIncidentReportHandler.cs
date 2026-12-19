using FluentValidation;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.SubmitIncidentReport;

public sealed class SubmitIncidentReportHandler : IRequestHandler<SubmitIncidentReportRequest, ApiResponse<long>>
{
    private readonly CirculationDbContext _db;
    private readonly IValidator<SubmitIncidentReportRequest> _validator;
    private readonly IMediator _mediator;

    public SubmitIncidentReportHandler(
        CirculationDbContext db,
        IValidator<SubmitIncidentReportRequest> validator,
        IMediator mediator)
    {
        _db = db;
        _validator = validator;
        _mediator = mediator;
    }

    public async Task<ApiResponse<long>> Handle(SubmitIncidentReportRequest request, CancellationToken ct)
    {
        var val = await _validator.ValidateAsync(request, ct);
        if (!val.IsValid)
            return ApiResponse<long>.Fail(string.Join("; ", val.Errors.Select(e => e.ErrorMessage)));

        var today = VietnamTime.Today();
        if (request.OccurredOn > today)
            return ApiResponse<long>.Fail("Ngày xảy ra sự cố không thể ở tương lai.");

        var detail = await _db.LoanSlipDetails
            .Include(d => d.LoanSlip)
                .ThenInclude(ls => ls.Details)
            .Include(d => d.Renewals)
            .FirstOrDefaultAsync(d => d.Id == request.LoanSlipDetailId, ct);

        if (detail == null)
            return ApiResponse<long>.Fail("Chi tiết phiếu mượn không tồn tại.");

        if (detail.LoanSlip.AccountId != request.AccountId)
            return ApiResponse<long>.Fail("Bạn không có quyền báo cáo sự cố cho cuốn sách không thuộc phiếu mượn của mình.");

        if (detail.Status != LoanDetailStatus.Borrowing)
            return ApiResponse<long>.Fail("Chỉ có thể báo cáo mất/hỏng cho sách đang ở trạng thái mượn.");

        var hasExistingIncident = await _db.Incidents
            .AnyAsync(i => i.LoanSlipDetailId == request.LoanSlipDetailId && i.Status != IncidentStatus.Cancelled, ct);
        if (hasExistingIncident)
            return ApiResponse<long>.Fail("Cuốn sách này đã được lập biên bản sự cố trước đó.");

        var hasPendingReport = await _db.IncidentReports
            .AnyAsync(r => r.LoanSlipDetailId == request.LoanSlipDetailId && r.Status == IncidentReportStatus.Pending, ct);
        if (hasPendingReport)
            return ApiResponse<long>.Fail("Bạn đã gửi báo cáo sự cố cho cuốn sách này và đang chờ thủ thư xác nhận.");

        var now = DateTime.UtcNow;
        var cleanUrls = (request.EvidenceUrls ?? [])
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => u.Trim())
            .Take(3)
            .ToList();

        var report = new IncidentReport
        {
            LoanSlipDetailId = request.LoanSlipDetailId,
            ReporterAccountId = request.AccountId,
            IncidentType = request.IncidentType,
            Description = request.Description.Trim(),
            OccurredOn = request.OccurredOn,
            EvidenceUrls = cleanUrls,
            Status = IncidentReportStatus.Pending,
            CreatedAt = now
        };

        _db.IncidentReports.Add(report);

        // Chuyển dòng mượn sang IncidentReported để tạm dừng tính quá hạn và phạt
        detail.Status = LoanDetailStatus.IncidentReported;
        detail.UpdatedAt = now;
        detail.UpdatedBy = request.AccountId;

        // Tự động hủy các yêu cầu gia hạn đang chờ trên dòng mượn này
        foreach (var ren in detail.Renewals.Where(r => r.Status == RenewalStatus.Pending))
        {
            ren.Status = RenewalStatus.Rejected;
            ren.Reason = "Tự động hủy do bạn đọc đã gửi báo cáo mất/hỏng sách.";
            ren.ResolvedAt = now;
        }

        // Nếu phiếu đang Overdue mà không còn cuốn Borrowing nào bị quá hạn thì trả trạng thái phiếu về Borrowing
        if (detail.LoanSlip.Status == LoanStatus.Overdue)
        {
            var stillHasOverdue = detail.LoanSlip.Details.Any(d =>
                d.Id != detail.Id &&
                d.Status == LoanDetailStatus.Borrowing &&
                (d.DueDate ?? detail.LoanSlip.DueDate) < today);

            if (!stillHasOverdue)
            {
                detail.LoanSlip.Status = LoanStatus.Borrowing;
                detail.LoanSlip.UpdatedAt = now;
                detail.LoanSlip.UpdatedBy = request.AccountId;
            }
        }

        await _db.SaveChangesAsync(ct);

        await _mediator.Publish(new IncidentReportSubmittedEvent(
            report.Id,
            report.LoanSlipDetailId,
            report.ReporterAccountId,
            detail.BookCopyId,
            report.IncidentType.ToString(),
            report.OccurredOn,
            report.CreatedAt), ct);

        return ApiResponse<long>.Ok(report.Id);
    }
}

