using System.Security.Claims;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Library.Modules.Core.Billing.Features.IssueConsolidatedFine;

public static class IssueConsolidatedFineEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/billing/fines/consolidated",
            async (IssueConsolidatedFineBody body, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                var librarianId = user.GetAccountId();
                var cmd = new IssueConsolidatedFineCommand(
                    body.AccountId,
                    librarianId,
                    body.LoanSlipDetailIds,
                    body.PaymentDueDate,
                    body.Notes);

                var res = await mediator.Send(cmd, ct);
                if (!res.Success && res.Error != null &&
                    res.Error.StartsWith(IssueConsolidatedFineHandler.DuplicateConflictPrefix, StringComparison.Ordinal))
                {
                    var cleanError = res.Error
                        .Substring(IssueConsolidatedFineHandler.DuplicateConflictPrefix.Length)
                        .Trim();
                    return Results.Conflict(ApiResponse<long>.Fail(cleanError));
                }

                return Results.Ok(res);
            })
           .WithTags("Billing")
           .WithSummary("Issue a consolidated overdue fine for multiple overdue loan items (StaffOnly)")
           .RequireAuthorization("StaffOnly");

        return app;
    }
}
