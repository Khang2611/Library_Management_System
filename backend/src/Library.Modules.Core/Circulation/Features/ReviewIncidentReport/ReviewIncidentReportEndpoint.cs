using System.Security.Claims;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Library.Modules.Core.Circulation.Features.ReviewIncidentReport;

public static class ReviewIncidentReportEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/circulation/incident-reports/{reportId:long}/review", async (
            long reportId,
            ReviewIncidentReportRequest req,
            ClaimsPrincipal user,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var finalReq = req with
            {
                ReportId = reportId,
                LibrarianId = user.GetAccountId()
            };
            return Results.Ok(await mediator.Send(finalReq, ct));
        })
        .WithTags("Circulation")
        .WithSummary("Thủ thư duyệt hoặc từ chối báo cáo mất/hỏng sách của bạn đọc")
        .RequireAuthorization("StaffOnly");

        return app;
    }
}

