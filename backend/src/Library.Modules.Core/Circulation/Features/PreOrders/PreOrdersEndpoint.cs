using System.Security.Claims;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Library.Modules.Core.Circulation.Features.PreOrders;

public static class PreOrdersEndpoint
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/circulation/pre-orders",
            async (CreatePreOrderBody body, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                var result = await mediator.Send(
                    new CreatePreOrderRequest(user.GetAccountId(), body.EventId, body.BookId), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation PreOrders")
            .WithSummary("Register a FIFO pre-order for a book in a published launch event")
            .RequireAuthorization();

        app.MapGet("/api/circulation/my-pre-orders",
            async (ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                var result = await mediator.Send(new GetMyPreOrdersQuery(user.GetAccountId()), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation PreOrders")
            .WithSummary("Get current user's pre-order list with FIFO queue positions")
            .RequireAuthorization();

        app.MapDelete("/api/circulation/pre-orders/{id:long}",
            async (long id, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                var isStaff = user.IsInRole("Librarian") || user.IsInRole("Admin");
                var result = await mediator.Send(new CancelPreOrderRequest(id, user.GetAccountId(), isStaff), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation PreOrders")
            .WithSummary("Cancel a waiting pre-order")
            .RequireAuthorization();
    }

    public record CreatePreOrderBody(long EventId, int BookId);
}

