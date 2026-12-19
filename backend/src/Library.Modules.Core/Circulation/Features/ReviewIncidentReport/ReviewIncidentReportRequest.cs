using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Persistence;
using MediatR;

namespace Library.Modules.Core.Circulation.Features.ReviewIncidentReport;

public record ReviewIncidentReportRequest(
    long ReportId,
    int LibrarianId,
    bool Approved,
    IncidentSeverity? Severity = null,
    decimal? CompensationAmount = null,
    string? RejectReason = null
) : IRequest<ApiResponse<long>>, ITransactionalCommand;

