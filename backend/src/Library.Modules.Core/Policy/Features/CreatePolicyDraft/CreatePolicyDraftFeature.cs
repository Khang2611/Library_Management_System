using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Services;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Library.Modules.Core.Policy.Features.CreatePolicyDraft;

public sealed record CreatePolicyDraftBody(
    DateOnly EffectiveFrom,
    string Reason,
    int MaxActiveLoans,
    int MaxRenewals,
    int RenewalExtensionDays,
    int StandardLoanDays,
    int MaxActiveReservations,
    int ReservationHoldHours,
    int ReservationHandoverHoldHours,
    decimal FineDailyRate,
    decimal FineCapMultiplier,
    int FinePaymentDueDays,
    int FineGraceDays,
    int DueSoonRemindDays
);

public sealed record CreatePolicyDraftRequest(
    int AdminAccountId,
    DateOnly EffectiveFrom,
    string Reason,
    int MaxActiveLoans,
    int MaxRenewals,
    int RenewalExtensionDays,
    int StandardLoanDays,
    int MaxActiveReservations,
    int ReservationHoldHours,
    int ReservationHandoverHoldHours,
    decimal FineDailyRate,
    decimal FineCapMultiplier,
    int FinePaymentDueDays,
    int FineGraceDays,
    int DueSoonRemindDays
) : IRequest<ApiResponse<int>>;

public sealed class CreatePolicyDraftHandler : IRequestHandler<CreatePolicyDraftRequest, ApiResponse<int>>
{
    private readonly PolicyDbContext _db;

    public CreatePolicyDraftHandler(PolicyDbContext db) => _db = db;

    public async Task<ApiResponse<int>> Handle(CreatePolicyDraftRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500)
        {
            return ApiResponse<int>.Fail("Lý do thay đổi là bắt buộc và không vượt quá 500 ký tự.");
        }

        var values = new PolicyParameterValues(
            request.MaxActiveLoans,
            request.MaxRenewals,
            request.RenewalExtensionDays,
            request.StandardLoanDays,
            request.MaxActiveReservations,
            request.ReservationHoldHours,
            request.ReservationHandoverHoldHours,
            request.FineDailyRate,
            request.FineCapMultiplier,
            request.FinePaymentDueDays,
            request.FineGraceDays,
            request.DueSoonRemindDays);

        var errors = PolicyParameterCatalog.Validate(values);
        if (errors.Count > 0)
        {
            return ApiResponse<int>.Fail(string.Join(" ", errors));
        }

        var maxVersion = await _db.PolicyVersions
            .MaxAsync(v => (int?)v.VersionNumber, ct) ?? 0;

        var entity = new PolicyVersion
        {
            VersionNumber = maxVersion + 1,
            EffectiveFrom = request.EffectiveFrom,
            Status = PolicyVersionStatus.Draft,
            MaxActiveLoans = request.MaxActiveLoans,
            MaxRenewals = request.MaxRenewals,
            RenewalExtensionDays = request.RenewalExtensionDays,
            StandardLoanDays = request.StandardLoanDays,
            MaxActiveReservations = request.MaxActiveReservations,
            ReservationHoldHours = request.ReservationHoldHours,
            ReservationHandoverHoldHours = request.ReservationHandoverHoldHours,
            FineDailyRate = request.FineDailyRate,
            FineCapMultiplier = request.FineCapMultiplier,
            FinePaymentDueDays = request.FinePaymentDueDays,
            FineGraceDays = request.FineGraceDays,
            DueSoonRemindDays = request.DueSoonRemindDays,
            Reason = request.Reason.Trim(),
            CreatedBy = request.AdminAccountId,
            CreatedAt = DateTime.UtcNow
        };

        _db.PolicyVersions.Add(entity);
        await _db.SaveChangesAsync(ct);

        return ApiResponse<int>.Ok(entity.Id);
    }
}

public static class CreatePolicyDraftEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/policy/versions",
            async (CreatePolicyDraftBody body, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                var req = new CreatePolicyDraftRequest(
                    user.GetAccountId(),
                    body.EffectiveFrom,
                    body.Reason,
                    body.MaxActiveLoans,
                    body.MaxRenewals,
                    body.RenewalExtensionDays,
                    body.StandardLoanDays,
                    body.MaxActiveReservations,
                    body.ReservationHoldHours,
                    body.ReservationHandoverHoldHours,
                    body.FineDailyRate,
                    body.FineCapMultiplier,
                    body.FinePaymentDueDays,
                    body.FineGraceDays,
                    body.DueSoonRemindDays);
                return Results.Ok(await mediator.Send(req, ct));
            })
            .WithTags("Policy")
            .WithSummary("Create a draft policy version (Admin only)")
            .RequireAuthorization("AdminOnly");

        return app;
    }
}

