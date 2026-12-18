using MediatR;

namespace Library.Modules.Core.Shared.Events;

/// <summary>
/// Sự kiện phát ra khi thủ thư duyệt hoặc từ chối báo cáo mất/hỏng sách của bạn đọc.
/// </summary>
public record IncidentReportReviewedEvent(
    long ReportId,
    long LoanSlipDetailId,
    int ReporterAccountId,
    int BookCopyId,
    string IncidentType,
    bool Approved,
    string? RejectReason,
    long? IncidentId,
    decimal? CompensationAmount,
    DateTime ReviewedAt
) : INotification;

