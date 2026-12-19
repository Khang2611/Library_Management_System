using System.Security.Claims;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Library.Modules.Core.Circulation.Features.SubmitIncidentReport;

public static class SubmitIncidentReportEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/circulation/incident-reports", async (
            SubmitIncidentReportRequest req,
            ClaimsPrincipal user,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var finalReq = req with { AccountId = user.GetAccountId() };
            return Results.Ok(await mediator.Send(finalReq, ct));
        })
        .WithTags("Circulation")
        .WithSummary("Bạn đọc gửi báo cáo tự khai báo mất/hỏng sách")
        .RequireAuthorization();

        return app;
    }
}

