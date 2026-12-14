using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Billing.Features.GetMyFines;

public sealed class GetMyFinesHandler : IRequestHandler<GetMyFinesRequest, ApiResponse<List<FineDto>>>
{
    private readonly BillingDbContext _db;
    public GetMyFinesHandler(BillingDbContext db) => _db = db;

    public async Task<ApiResponse<List<FineDto>>> Handle(GetMyFinesRequest request, CancellationToken ct)
    {
        var fines = await _db.Fines
            .AsNoTracking()
            .Where(f => f.AccountId == request.AccountId)
            .OrderByDescending(f => f.IssuedAt)
            .Select(f => new FineDto(
                f.Id,
                f.FineType.ToString(),
                f.Amount,
                f.Status.ToString(),
                f.PaymentDueDate,
                f.IssuedAt,
                f.Notes,
                f.LoanSlipDetailId,
                f.IncidentId))
            .ToListAsync(ct);

        if (fines.Count > 0)
        {
            var detailsByFine = await FineDetailQueries.LoadByFineIdsAsync(_db, fines.Select(f => f.Id).ToList(), ct);

            fines = fines.Select(f =>
            {
                var fineDetails = detailsByFine.GetValueOrDefault(f.Id) ?? [];
                return f with
                {
                    DetailCount = fineDetails.Count,
                    Details = fineDetails
                };
            }).ToList();
        }

        return ApiResponse<List<FineDto>>.Ok(fines);
    }
}
