using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Persistence;
using MediatR;

namespace Library.Modules.Core.Billing.Features.IssueConsolidatedFine;

public record IssueConsolidatedFineBody(
    int AccountId,
    List<long> LoanSlipDetailIds,
    DateOnly? PaymentDueDate = null,
    string? Notes = null
);

public record IssueConsolidatedFineCommand(
    int AccountId,
    int LibrarianId,
    List<long> LoanSlipDetailIds,
    DateOnly? PaymentDueDate = null,
    string? Notes = null
) : IRequest<ApiResponse<long>>, ITransactionalCommand;
