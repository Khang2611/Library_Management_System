using Library.Modules.Core.Circulation.Data;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Library.Modules.Core.Circulation.Features.GetAllIncidentReports;

public static class GetAllIncidentReportsEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/circulation/incident-reports", async (
            string? status,
            int page = 1,
            int pageSize = 20,
            IMediator mediator = null!,
            CancellationToken ct = default) =>
        {
            IncidentReportStatus? parsedStatus = null;
            if (!string.IsNullOrWhiteSpace(status) &&
                Enum.TryParse<IncidentReportStatus>(status.Trim(), ignoreCase: true, out var s) &&
                Enum.IsDefined(s))
            {
                parsedStatus = s;
            }

            return Results.Ok(await mediator.Send(new GetAllIncidentReportsRequest(parsedStatus, page, pageSize), ct));
        })
        .WithTags("Circulation")
        .WithSummary("Thủ thư xem danh sách báo cáo mất/hỏng sách của bạn đọc")
        .RequireAuthorization("StaffOnly");

        return app;
    }
}

