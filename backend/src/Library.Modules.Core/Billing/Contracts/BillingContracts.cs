global using Library.Modules.Core.Billing.Contracts;
using MediatR;

namespace Library.Modules.Core.Billing.Contracts;

public enum FineType { Overdue, Compensation, Other }

public enum FineStatus { Unpaid, PartiallyPaid, Paid, Cancelled }

public record HasUnpaidFinesQuery(int AccountId) : IRequest<bool>;

public record CheckCirculationFineRestrictionQuery(int AccountId, int? GraceDays = null) 
    : IRequest<CirculationFineRestrictionResult>;

public record CirculationFineRestrictionResult(
    bool IsRestricted,
    string? Reason = null,
    int OverdueFinesCount = 0,
    decimal TotalOverdueAmount = 0
);

public record GetUnpaidFinesTotalQuery() : IRequest<decimal>;

public record FineDetailSegmentDto(
    DateOnly FromDate,
    DateOnly ToDate,
    int Days,
    decimal DailyRate,
    int PolicyVersionNumber,
    decimal Amount
);

public record FineItemDetailDto(
    long Id,
    long LoanSlipDetailId,
    long? LoanSlipId,
    int? BookCopyId,
    string? BookTitle,
    string? Barcode,
    DateOnly? LoanDate,
    DateOnly DueDate,
    DateOnly CalculatedForDate,
    int OverdueDays,
    decimal? BookValue,
    decimal DailyRate,
    decimal CapMultiplier,
    decimal CalculatedAmount,
    IReadOnlyList<FineDetailSegmentDto>? Segments = null,
    decimal CapReduction = 0m,
    decimal FloorAdjustment = 0m
);
