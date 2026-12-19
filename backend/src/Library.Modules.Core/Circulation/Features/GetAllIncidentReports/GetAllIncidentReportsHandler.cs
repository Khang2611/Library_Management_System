using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.GetAllIncidentReports;

public sealed class GetAllIncidentReportsHandler : IRequestHandler<GetAllIncidentReportsRequest, ApiResponse<GetAllIncidentReportsResult>>
{
    private readonly CirculationDbContext _db;
    private readonly ISender _sender;

    public GetAllIncidentReportsHandler(CirculationDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task<ApiResponse<GetAllIncidentReportsResult>> Handle(GetAllIncidentReportsRequest request, CancellationToken ct)
    {
        var query = _db.IncidentReports
            .AsNoTracking()
            .Include(r => r.LoanSlipDetail)
            .AsQueryable();

        if (request.Status.HasValue)
        {
            query = query.Where(r => r.Status == request.Status.Value);
        }

        var page = Math.Max(request.Page, 1);
        var pageSize = request.PageSize <= 0 ? 20 : Math.Min(request.PageSize, 100);

        var totalCount = await query.CountAsync(ct);
        var reports = await query
            .OrderByDescending(r => r.Status == IncidentReportStatus.Pending)
            .ThenByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var accountIds = reports.Select(r => r.ReporterAccountId).Distinct().ToList();
        var nameMap = accountIds.Count > 0
            ? await _sender.Send(new GetAccountNamesQuery(accountIds), ct)
            : new Dictionary<int, string>();

        var copyIds = reports.Select(r => r.LoanSlipDetail.BookCopyId).Distinct().ToList();
        var copyMap = copyIds.Count > 0
            ? await _sender.Send(new GetCopyInfosQuery(copyIds), ct)
            : new Dictionary<int, CopyInfo>();

        var items = reports.Select(r =>
        {
            copyMap.TryGetValue(r.LoanSlipDetail.BookCopyId, out var copy);
            return new AdminIncidentReportDto(
                r.Id,
                r.LoanSlipDetailId,
                r.LoanSlipDetail.LoanSlipId,
                r.ReporterAccountId,
                nameMap.GetValueOrDefault(r.ReporterAccountId),
                r.LoanSlipDetail.BookCopyId,
                copy?.BookTitle,
                copy?.Barcode,
                copy?.BookValue,
                r.IncidentType.ToString(),
                r.Description,
                r.OccurredOn,
                r.EvidenceUrls,
                r.Status.ToString(),
                r.LibrarianId,
                r.RejectReason,
                r.IncidentId,
                VietnamTime.SpecifyUtc(r.CreatedAt),
                r.ReviewedAt.HasValue ? VietnamTime.SpecifyUtc(r.ReviewedAt.Value) : null);
        }).ToList();

        return ApiResponse<GetAllIncidentReportsResult>.Ok(new GetAllIncidentReportsResult(items, totalCount));
    }
}

