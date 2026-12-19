using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.ProcessOverdueLoans;

public sealed class ProcessOverdueLoansHandler : IRequestHandler<ProcessOverdueLoansCommand, int>
{
    private readonly CirculationDbContext _db;
    private readonly IMediator _mediator;

    public ProcessOverdueLoansHandler(CirculationDbContext db, IMediator mediator)
    {
        _db = db;
        _mediator = mediator;
    }

    public async Task<int> Handle(ProcessOverdueLoansCommand request, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var overdueDetails = await _db.LoanSlipDetails
            .Include(d => d.LoanSlip)
            .Where(d => d.Status == LoanDetailStatus.Borrowing &&
                        (d.DueDate != null ? d.DueDate < today : d.LoanSlip.DueDate < today))
            .ToListAsync(ct);

        var hasSlipStatusChanged = false;
        foreach (var detail in overdueDetails)
        {
            if (detail.LoanSlip.Status != LoanStatus.Overdue)
            {
                detail.LoanSlip.Status = LoanStatus.Overdue;
                detail.LoanSlip.UpdatedAt = DateTime.UtcNow;
                hasSlipStatusChanged = true;
            }
        }

        if (hasSlipStatusChanged)
        {
            await _db.SaveChangesAsync(ct);
        }

        foreach (var detail in overdueDetails)
        {
            await _mediator.Publish(new LoanOverdueEvent(
                detail.Id,
                detail.LoanSlip.AccountId,
                detail.BookCopyId,
                detail.DueDate ?? detail.LoanSlip.DueDate), ct);
        }

        return overdueDetails.Count;
    }
}

