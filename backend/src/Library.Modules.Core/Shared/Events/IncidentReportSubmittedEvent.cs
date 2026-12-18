using MediatR;

namespace Library.Modules.Core.Shared.Events;

/// <summary>
/// Sự kiện phát ra khi bạn đọc gửi báo cáo tự khai báo mất/hỏng sách trong thời gian mượn.
/// </summary>
public record IncidentReportSubmittedEvent(
    long ReportId,
    long LoanSlipDetailId,
    int ReporterAccountId,
    int BookCopyId,
    string IncidentType,
    DateOnly OccurredOn,
    DateTime SubmittedAt
) : INotification;

