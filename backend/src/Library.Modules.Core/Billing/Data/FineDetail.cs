using Library.Modules.Core.Billing.Contracts;

namespace Library.Modules.Core.Billing.Data;

/// <summary>
/// Itemized fine detail linked to a specific Circulation.LoanSlipDetail (ChiTietKhoanPhat).
/// Snapshots calculation inputs at issuance time so future catalog updates do not alter history.
/// </summary>
public class FineDetail
{
    public long Id { get; set; }

    public long FineId { get; set; }
    public Fine Fine { get; set; } = default!;

    // Cross-context FK -> Circulation.LoanSlipDetail
    public long LoanSlipDetailId { get; set; }

    // Optional cross-context snapshot IDs & labels for historical display without N+1 joins
    public long? LoanSlipId { get; set; }
    public int? BookCopyId { get; set; }
    public string? BookTitleSnapshot { get; set; }
    public string? BarcodeSnapshot { get; set; }
    public DateOnly? LoanDateSnapshot { get; set; }

    public FineType FineType { get; set; } = FineType.Overdue;

    /// <summary>
    /// Mirrors whether the parent Fine is non-cancelled so PostgreSQL can enforce a
    /// single-table partial unique index per active overdue LoanSlipDetailId.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public int OverdueDays { get; set; }
    public DateOnly DueDateSnapshot { get; set; }
    public DateOnly CalculatedForDate { get; set; }
    public decimal? BookValueSnapshot { get; set; }
    public decimal DailyRateSnapshot { get; set; }
    public decimal CapMultiplierSnapshot { get; set; }
    public decimal CapReduction { get; set; } = 0m;
    public decimal FloorAdjustment { get; set; } = 0m;
    public decimal CalculatedAmount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<FineDetailSegment> Segments { get; set; } = new List<FineDetailSegment>();
}
