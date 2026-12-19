using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Persistence;
using MediatR;

namespace Library.Modules.Core.Circulation.Features.SubmitIncidentReport;

public record SubmitIncidentReportRequest(
    long LoanSlipDetailId,
    int AccountId,
    IncidentType IncidentType,
    string Description,
    DateOnly OccurredOn,
    List<string>? EvidenceUrls = null
) : IRequest<ApiResponse<long>>, ITransactionalCommand;

