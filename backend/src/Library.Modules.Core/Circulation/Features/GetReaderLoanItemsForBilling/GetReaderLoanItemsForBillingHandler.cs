using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Circulation.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.GetReaderLoanItemsForBilling;

public sealed class GetReaderLoanItemsForBillingHandler
    : IRequestHandler<GetReaderLoanItemsForBillingQuery, List<ReaderLoanItemForBillingDto>>
{
    private readonly CirculationDbContext _db;

    public GetReaderLoanItemsForBillingHandler(CirculationDbContext db)
    {
        _db = db;
    }

    public async Task<List<ReaderLoanItemForBillingDto>> Handle(
        GetReaderLoanItemsForBillingQuery request,
        CancellationToken ct)
    {
        var filterIds = request.FilterLoanSlipDetailIds?
            .Where(id => id > 0)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        if (filterIds is { Length: 0 })
        {
            return [];
        }

        if (request.LockForUpdate && filterIds != null && _db.Database.IsNpgsql())
        {
            // Serialize concurrent ReturnBook / ReportIncident / IssueConsolidatedFine on the same rows
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT \"Id\" FROM circulation.\"LoanSlipDetails\" WHERE \"Id\" = ANY({filterIds}) ORDER BY \"Id\" FOR UPDATE",
                ct);
        }

        var query = _db.LoanSlipDetails
            .AsNoTracking()
            .Include(d => d.LoanSlip)
            .Include(d => d.Renewals)
            .Where(d =>
                d.LoanSlip.AccountId == request.AccountId &&
                (d.LoanSlip.Status == LoanStatus.Borrowing || d.LoanSlip.Status == LoanStatus.Overdue) &&
                d.Status == LoanDetailStatus.Borrowing &&
                d.ActualReturnDate == null &&
                !_db.Incidents.Any(i => i.LoanSlipDetailId == d.Id && i.Status != IncidentStatus.Cancelled));

        if (filterIds != null)
        {
            query = query.Where(d => filterIds.Contains(d.Id));
        }

        var details = await query
            .OrderBy(d => d.LoanSlip.BorrowedAt)
            .ThenBy(d => d.Id)
            .ToListAsync(ct);

        return details
            .Select(d => new ReaderLoanItemForBillingDto(
                d.Id,
                d.LoanSlipId,
                d.LoanSlip.AccountId,
                d.BookCopyId,
                d.LoanSlip.BorrowedAt,
                d.GetEffectiveDueDate()))
            .ToList();
    }
}

