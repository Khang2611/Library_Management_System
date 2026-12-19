using Library.Modules.Core.Catalog.Data;
using Library.Modules.Core.Shared.Persistence;
using MediatR;

namespace Library.Modules.Core.Circulation.Contracts;

public record HasActiveLoanForCopyQuery(int CopyId) : IRequest<bool>;
public record ReleaseCopyCommand(int BookId, int CopyId, long? ExcludeReservationId = null) : IRequest<CopyStatus>;
public record AssignCopyToNextWaiterCommand(int BookId, int CopyId) : IRequest<CopyStatus>;
public record ProcessPreOrderRemindersCommand : IRequest<int>;
public record GetWaitingPreOrderAccountIdsQuery(long EventId) : IRequest<List<int>>;
public record GetActiveLoanCountQuery(int AccountId) : IRequest<int>;
public record ProcessOverdueLoansCommand : IRequest<int>, ITransactionalCommand;
public record ProcessDueSoonLoansCommand : IRequest<int>;
public record ExpireReservationsCommand : IRequest<int>, ITransactionalCommand;
public record ProcessExpiringSoonReservationsCommand : IRequest<int>;
public record CirculationStatsDto(
    int TotalActiveLoans,
    int TotalOverdueLoans,
    int PendingReservations,
    int TodayLoans,
    int TodayReturns,
    int PendingRenewals = 0,
    int ReadyReservations = 0,
    int WaitingReservations = 0,
    int DueTodayLoans = 0,
    int PendingIncidentReports = 0
);
public record GetCirculationStatsQuery(DateOnly TodayVn, DateTime StartUtc, DateTime EndUtc) : IRequest<CirculationStatsDto>;

public record ReaderLoanItemForBillingDto(
    long LoanSlipDetailId,
    long LoanSlipId,
    int AccountId,
    int BookCopyId,
    DateTime BorrowedAt,
    DateOnly EffectiveDueDate
);

public record GetReaderLoanItemsForBillingQuery(
    int AccountId,
    bool LockForUpdate = false,
    IReadOnlyCollection<long>? FilterLoanSlipDetailIds = null
) : IRequest<List<ReaderLoanItemForBillingDto>>;

