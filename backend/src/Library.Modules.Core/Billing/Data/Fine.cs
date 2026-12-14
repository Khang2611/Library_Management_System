using Library.Modules.Core.Billing.Contracts;

namespace Library.Modules.Core.Billing.Data;

/// <summary>
/// A monetary fine imposed on an account (KhoanPhat).
/// Can originate from overdue return or an Incident (damage/loss).
/// Cross-context FKs are primitive IDs.
/// </summary>
public class Fine
{
    public long Id { get; set; }

    // Cross-context FK → Identity.Account
    public int AccountId { get; set; }

    // Cross-context FK → Circulation.LoanSlipDetail (nullable)
    public long? LoanSlipDetailId { get; set; }

    // Cross-context FK → Circulation.Incident (nullable)
    public long? IncidentId { get; set; }

    public FineType FineType { get; set; }
    public decimal Amount { get; set; }
    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
    public DateOnly? PaymentDueDate { get; set; }
    public FineStatus Status { get; set; } = FineStatus.Unpaid;
    public string? Notes { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public int? UpdatedBy { get; set; }

    // Navigation within Billing context
    public ICollection<FinePayment> Payments { get; set; } = [];
    public ICollection<FineDetail> Details { get; set; } = [];

    /// <summary>
    /// Cancels the fine header and deactivates all child details atomically so items may be re-fined if needed.
    /// </summary>
    public void Cancel(int? updatedBy = null)
    {
        Status = FineStatus.Cancelled;
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = updatedBy;
        foreach (var detail in Details)
        {
            detail.IsActive = false;
        }
    }
}
