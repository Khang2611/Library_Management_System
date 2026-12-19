using Library.Modules.Core.Shared;
using MediatR;

namespace Library.Modules.Core.Circulation.Features.GetMyIncidentReports;

public record MyIncidentReportDto(
    long Id,
    long LoanSlipDetailId,
    long LoanSlipId,
    int BookCopyId,
    string? BookTitle,
    string? Barcode,
    string IncidentType,
    string Description,
    DateOnly OccurredOn,
    List<string> EvidenceUrls,
    string Status,
    string? RejectReason,
    long? IncidentId,
    DateTime CreatedAt,
    DateTime? ReviewedAt
);

public record GetMyIncidentReportsRequest(int AccountId) : IRequest<ApiResponse<List<MyIncidentReportDto>>>;

