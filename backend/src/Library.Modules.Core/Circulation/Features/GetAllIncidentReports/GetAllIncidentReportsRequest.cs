using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Shared;
using MediatR;

namespace Library.Modules.Core.Circulation.Features.GetAllIncidentReports;

public record AdminIncidentReportDto(
    long Id,
    long LoanSlipDetailId,
    long LoanSlipId,
    int ReporterAccountId,
    string? ReaderName,
    int BookCopyId,
    string? BookTitle,
    string? Barcode,
    decimal? BookValue,
    string IncidentType,
    string Description,
    DateOnly OccurredOn,
    List<string> EvidenceUrls,
    string Status,
    int? LibrarianId,
    string? RejectReason,
    long? IncidentId,
    DateTime CreatedAt,
    DateTime? ReviewedAt
);

public record GetAllIncidentReportsResult(List<AdminIncidentReportDto> Items, int TotalCount);

public record GetAllIncidentReportsRequest(
    IncidentReportStatus? Status = null,
    int Page = 1,
    int PageSize = 20
) : IRequest<ApiResponse<GetAllIncidentReportsResult>>;

