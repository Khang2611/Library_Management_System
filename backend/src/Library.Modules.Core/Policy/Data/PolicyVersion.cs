using Library.Modules.Core.Policy.Contracts;

namespace Library.Modules.Core.Policy.Data;

public enum PolicyVersionStatus
{
    Draft,
    Scheduled,
    Cancelled
}

public class PolicyVersion
{
    public int Id { get; set; }
    public int VersionNumber { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public PolicyVersionStatus Status { get; set; } = PolicyVersionStatus.Draft;

    public int MaxActiveLoans { get; set; }
    public int MaxRenewals { get; set; }
    public int RenewalExtensionDays { get; set; }
    public int StandardLoanDays { get; set; }
    public int MaxActiveReservations { get; set; }
    public int ReservationHoldHours { get; set; }
    public int ReservationHandoverHoldHours { get; set; }
    public decimal FineDailyRate { get; set; }
    public decimal FineCapMultiplier { get; set; }
    public int FinePaymentDueDays { get; set; }
    public int FineGraceDays { get; set; }
    public int DueSoonRemindDays { get; set; }

    public string Reason { get; set; } = string.Empty;
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? CancelReason { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime? AppliedAt { get; set; }
    public DateTime? AppliedNotifiedAt { get; set; }

    public uint RowVersion { get; set; }

    public LibraryPolicyDto ToDto() => new(
        VersionId: Id,
        VersionNumber: VersionNumber,
        EffectiveFrom: EffectiveFrom,
        MaxActiveLoans: MaxActiveLoans,
        MaxRenewals: MaxRenewals,
        RenewalExtensionDays: RenewalExtensionDays,
        StandardLoanDays: StandardLoanDays,
        MaxActiveReservations: MaxActiveReservations,
        ReservationHoldHours: ReservationHoldHours,
        ReservationHandoverHoldHours: ReservationHandoverHoldHours,
        FineDailyRate: FineDailyRate,
        FineCapMultiplier: FineCapMultiplier,
        FinePaymentDueDays: FinePaymentDueDays,
        FineGraceDays: FineGraceDays,
        DueSoonRemindDays: DueSoonRemindDays
    );
}

