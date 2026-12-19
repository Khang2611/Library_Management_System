namespace Library.Modules.Core.Circulation.Data;

/// <summary>
/// Báo cáo tự khai báo mất hoặc hỏng sách do bạn đọc gửi lên trong thời gian mượn.
/// </summary>
public class IncidentReport
{
    public long Id { get; set; }

    public long LoanSlipDetailId { get; set; }
    public LoanSlipDetail LoanSlipDetail { get; set; } = default!;

    // Cross-context FK → Identity.Account
    public int ReporterAccountId { get; set; }

    public IncidentType IncidentType { get; set; }
    public string Description { get; set; } = default!;
    public DateOnly OccurredOn { get; set; }
    public List<string> EvidenceUrls { get; set; } = [];

    public IncidentReportStatus Status { get; set; } = IncidentReportStatus.Pending;

    // Cross-context FK → Identity.Account (thủ thư duyệt/từ chối)
    public int? LibrarianId { get; set; }
    public string? RejectReason { get; set; }
    public long? IncidentId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
}

public enum IncidentReportStatus { Pending, Approved, Rejected }

