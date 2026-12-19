using System.Security.Claims;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Library.Modules.Core.Circulation.Features.GetMyIncidentReports;

public static class GetMyIncidentReportsEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/circulation/my-incident-reports", async (
            ClaimsPrincipal user,
            IMediator mediator,
            CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetMyIncidentReportsRequest(user.GetAccountId()), ct)))
        .WithTags("Circulation")
        .WithSummary("Bạn đọc xem danh sách báo cáo mất/hỏng sách đã gửi")
        .RequireAuthorization();

        return app;
    }
}

