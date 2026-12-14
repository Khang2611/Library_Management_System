using Library.Modules.Core.Billing.Contracts;
using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Shared;
using MediatR;

namespace Library.Modules.Core.Billing.Features.IssueFine;

public record IssueFineRequest(
    int AccountId,
    long? LoanSlipDetailId,
    long? IncidentId,
    FineType FineType,
    decimal Amount,
    DateOnly? PaymentDueDate,
    int? OverdueDays = null,
    DateOnly? DueDateSnapshot = null,
    decimal? BookValueSnapshot = null,
    int? BookCopyId = null,
    string? BookTitleSnapshot = null,
    string? BarcodeSnapshot = null,
    string? Notes = null
) : IRequest<ApiResponse<long>>;
