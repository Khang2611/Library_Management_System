using MediatR;

namespace Library.Modules.Core.Policy.Contracts;

public sealed record LibraryPolicyDto(
    int VersionId,
    int VersionNumber,
    DateOnly EffectiveFrom,
    int MaxActiveLoans,
    int MaxRenewals,
    int RenewalExtensionDays,
    int StandardLoanDays,
    int MaxActiveReservations,
    int ReservationHoldHours,
    int ReservationHandoverHoldHours,
    decimal FineDailyRate,
    decimal FineCapMultiplier,
    int FinePaymentDueDays,
    int FineGraceDays,
    int DueSoonRemindDays
);

public sealed record PolicyTimelineSegmentDto(
    DateOnly FromDate,
    DateOnly ToDate,
    LibraryPolicyDto Policy
);

public sealed record GetLibraryPolicyQuery(DateOnly? AsOf = null) : IRequest<LibraryPolicyDto>;

public sealed record GetPolicyTimelineQuery(DateOnly From, DateOnly To)
    : IRequest<IReadOnlyList<PolicyTimelineSegmentDto>>;

public sealed record SeedDefaultPolicyCommand() : IRequest<bool>;

public sealed record ApplyDuePolicyVersionsCommand() : IRequest<int>;

