using System.Security.Claims;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Library.Modules.Core.Circulation.Features.PreOrders;

public static class BookLaunchEventsEndpoint
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/circulation/events",
            async (ClaimsPrincipal user, bool? includeAll, IMediator mediator, CancellationToken ct) =>
            {
                int? accountId = null;
                var isStaff = user.IsInRole("Librarian") || user.IsInRole("Admin");
                if (user.Identity?.IsAuthenticated == true)
                {
                    accountId = user.GetAccountId();
                }

                var result = await mediator.Send(
                    new GetBookLaunchEventsQuery(isStaff && (includeAll ?? true), accountId), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation Events")
            .WithSummary("Get book launch events for pre-ordering")
            .AllowAnonymous();

        app.MapGet("/api/circulation/events/{id:long}",
            async (long id, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                int? accountId = user.Identity?.IsAuthenticated == true ? user.GetAccountId() : null;
                var result = await mediator.Send(new GetBookLaunchEventDetailQuery(id, accountId), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation Events")
            .WithSummary("Get detail of a book launch event")
            .AllowAnonymous();

        app.MapPost("/api/circulation/events",
            async (CreateEventBody body, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                var result = await mediator.Send(new CreateBookLaunchEventRequest(
                    body.Title,
                    body.Description,
                    body.StartAt,
                    body.EndAt,
                    body.ExpectedReleaseDate,
                    body.PublishNow,
                    user.GetAccountId(),
                    body.Books), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation Events")
            .WithSummary("Create a book launch pre-order event (Staff only)")
            .RequireAuthorization("StaffOnly");

        app.MapPost("/api/circulation/events/{id:long}/publish",
            async (long id, IMediator mediator, CancellationToken ct) =>
            {
                var result = await mediator.Send(new PublishBookLaunchEventRequest(id), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation Events")
            .WithSummary("Publish a book launch event and notify all active readers (Staff only)")
            .RequireAuthorization("StaffOnly");

        app.MapPost("/api/circulation/events/{id:long}/close",
            async (long id, IMediator mediator, CancellationToken ct) =>
            {
                var result = await mediator.Send(new CloseBookLaunchEventRequest(id), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation Events")
            .WithSummary("Close a book launch event (Staff only)")
            .RequireAuthorization("StaffOnly");

        app.MapGet("/api/circulation/events/{id:long}/pre-orders",
            async (long id, IMediator mediator, CancellationToken ct) =>
            {
                var result = await mediator.Send(new GetEventPreOrdersQuery(id), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation Events")
            .WithSummary("List FIFO pre-orders for a book launch event (Staff only)")
            .RequireAuthorization("StaffOnly");

        app.MapPatch("/api/circulation/events/{id:long}/schedule",
            async (long id, UpdateScheduleBody body, IMediator mediator, CancellationToken ct) =>
            {
                var result = await mediator.Send(new UpdateBookLaunchEventScheduleRequest(
                    id, body.StartAt, body.EndAt, body.ExpectedReleaseDate, body.Note), ct);
                return Results.Ok(result);
            })
            .WithTags("Circulation Events")
            .WithSummary("Update event schedule / expected release date and notify waiting readers (Staff only)")
            .RequireAuthorization("StaffOnly");
    }

    public record UpdateScheduleBody(
        DateTime? StartAt,
        DateTime? EndAt,
        DateOnly? ExpectedReleaseDate,
        string? Note
    );

    public record CreateEventBody(
        string Title,
        string? Description,
        DateTime? StartAt,
        DateTime? EndAt,
        DateOnly? ExpectedReleaseDate,
        bool PublishNow,
        List<EventBookInput> Books
    );
}

