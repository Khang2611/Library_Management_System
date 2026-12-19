using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.GetMyIncidentReports;

public sealed class GetMyIncidentReportsHandler : IRequestHandler<GetMyIncidentReportsRequest, ApiResponse<List<MyIncidentReportDto>>>
{
    private readonly CirculationDbContext _db;
    private readonly ISender _sender;

    public GetMyIncidentReportsHandler(CirculationDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task<ApiResponse<List<MyIncidentReportDto>>> Handle(GetMyIncidentReportsRequest request, CancellationToken ct)
    {
        var reports = await _db.IncidentReports
            .AsNoTracking()
            .Include(r => r.LoanSlipDetail)
            .Where(r => r.ReporterAccountId == request.AccountId)
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(ct);

        var copyIds = reports.Select(r => r.LoanSlipDetail.BookCopyId).Distinct().ToList();
        var copyMap = copyIds.Count > 0
            ? await _sender.Send(new GetCopyInfosQuery(copyIds), ct)
            : new Dictionary<int, CopyInfo>();

        var result = reports.Select(r =>
        {
            copyMap.TryGetValue(r.LoanSlipDetail.BookCopyId, out var copy);
            return new MyIncidentReportDto(
                r.Id,
                r.LoanSlipDetailId,
                r.LoanSlipDetail.LoanSlipId,
                r.LoanSlipDetail.BookCopyId,
                copy?.BookTitle,
                copy?.Barcode,
                r.IncidentType.ToString(),
                r.Description,
                r.OccurredOn,
                r.EvidenceUrls,
                r.Status.ToString(),
                r.RejectReason,
                r.IncidentId,
                VietnamTime.SpecifyUtc(r.CreatedAt),
                r.ReviewedAt.HasValue ? VietnamTime.SpecifyUtc(r.ReviewedAt.Value) : null);
        }).ToList();

        return ApiResponse<List<MyIncidentReportDto>>.Ok(result);
    }
}

