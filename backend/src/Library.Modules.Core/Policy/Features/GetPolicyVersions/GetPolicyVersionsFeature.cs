using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Services;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Library.Modules.Core.Policy.Features.GetPolicyVersions;

public sealed record PolicyVersionSummaryDto(
    int Id,
    int VersionNumber,
    DateOnly EffectiveFrom,
    string Status,
    string DisplayStatus,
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
    int DueSoonRemindDays,
    string Reason,
    int CreatedBy,
    DateTime CreatedAt,
    int? UpdatedBy,
    DateTime? UpdatedAt,
    string? CancelReason,
    DateTime? PublishedAt,
    DateTime? AppliedAt,
    DateTime? AppliedNotifiedAt,
    uint RowVersion,
    IReadOnlyList<PolicyChange> Changes
);

public sealed record GetPolicyVersionsRequest(bool IncludeDrafts)
    : IRequest<ApiResponse<List<PolicyVersionSummaryDto>>>;

public sealed record GetPolicyVersionByIdRequest(int Id, bool IncludeDrafts)
    : IRequest<ApiResponse<PolicyVersionSummaryDto>>;

public sealed class GetPolicyVersionsHandler :
    IRequestHandler<GetPolicyVersionsRequest, ApiResponse<List<PolicyVersionSummaryDto>>>,
    IRequestHandler<GetPolicyVersionByIdRequest, ApiResponse<PolicyVersionSummaryDto>>
{
    private readonly PolicyDbContext _db;
    private readonly IClock _clock;

    public GetPolicyVersionsHandler(PolicyDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<ApiResponse<List<PolicyVersionSummaryDto>>> Handle(
        GetPolicyVersionsRequest request,
        CancellationToken ct)
    {
        var today = _clock.Today();
        var all = await _db.PolicyVersions
            .AsNoTracking()
            .OrderByDescending(v => v.EffectiveFrom)
            .ThenByDescending(v => v.VersionNumber)
            .ToListAsync(ct);

        var scheduled = all.Where(v => v.Status == PolicyVersionStatus.Scheduled).ToList();
        var activeId = PolicyDisplayHelper.FindCurrentActiveVersionId(scheduled, today);

        var filtered = request.IncludeDrafts
            ? all
            : all.Where(v => v.Status != PolicyVersionStatus.Draft).ToList();

        var result = filtered
            .Select(v => ToSummaryDto(v, today, activeId, scheduled))
            .ToList();

        return ApiResponse<List<PolicyVersionSummaryDto>>.Ok(result);
    }

    public async Task<ApiResponse<PolicyVersionSummaryDto>> Handle(
        GetPolicyVersionByIdRequest request,
        CancellationToken ct)
    {
        var today = _clock.Today();
        var all = await _db.PolicyVersions
            .AsNoTracking()
            .ToListAsync(ct);

        var target = all.FirstOrDefault(v => v.Id == request.Id);
        if (target is null || (!request.IncludeDrafts && target.Status == PolicyVersionStatus.Draft))
        {
            return ApiResponse<PolicyVersionSummaryDto>.Fail("Không tìm thấy phiên bản quy định.");
        }

        var scheduled = all.Where(v => v.Status == PolicyVersionStatus.Scheduled).ToList();
        var activeId = PolicyDisplayHelper.FindCurrentActiveVersionId(scheduled, today);

        return ApiResponse<PolicyVersionSummaryDto>.Ok(ToSummaryDto(target, today, activeId, scheduled));
    }

    private static PolicyVersionSummaryDto ToSummaryDto(
        PolicyVersion v,
        DateOnly today,
        int? activeId,
        List<PolicyVersion> scheduled)
    {
        return new PolicyVersionSummaryDto(
            Id: v.Id,
            VersionNumber: v.VersionNumber,
            EffectiveFrom: v.EffectiveFrom,
            Status: v.Status.ToString(),
            DisplayStatus: PolicyDisplayHelper.ComputeDisplayStatus(v, today, activeId),
            MaxActiveLoans: v.MaxActiveLoans,
            MaxRenewals: v.MaxRenewals,
            RenewalExtensionDays: v.RenewalExtensionDays,
            StandardLoanDays: v.StandardLoanDays,
            MaxActiveReservations: v.MaxActiveReservations,
            ReservationHoldHours: v.ReservationHoldHours,
            ReservationHandoverHoldHours: v.ReservationHandoverHoldHours,
            FineDailyRate: v.FineDailyRate,
            FineCapMultiplier: v.FineCapMultiplier,
            FinePaymentDueDays: v.FinePaymentDueDays,
            FineGraceDays: v.FineGraceDays,
            DueSoonRemindDays: v.DueSoonRemindDays,
            Reason: v.Reason,
            CreatedBy: v.CreatedBy,
            CreatedAt: v.CreatedAt,
            UpdatedBy: v.UpdatedBy,
            UpdatedAt: v.UpdatedAt,
            CancelReason: v.CancelReason,
            PublishedAt: v.PublishedAt,
            AppliedAt: v.AppliedAt,
            AppliedNotifiedAt: v.AppliedNotifiedAt,
            RowVersion: v.RowVersion,
            Changes: PolicyDisplayHelper.ComputeChangesAgainstPrevious(v, scheduled)
        );
    }
}

public static class GetPolicyVersionsEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/policy/versions",
            async (ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                var isAdmin = user.IsInRole("Admin");
                return Results.Ok(await mediator.Send(new GetPolicyVersionsRequest(isAdmin), ct));
            })
            .WithTags("Policy")
            .WithSummary("Get all policy versions (Staff only; Drafts visible to Admin only)")
            .RequireAuthorization("StaffOnly");

        app.MapGet("/api/policy/versions/{id:int}",
            async (int id, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                var isAdmin = user.IsInRole("Admin");
                return Results.Ok(await mediator.Send(new GetPolicyVersionByIdRequest(id, isAdmin), ct));
            })
            .WithTags("Policy")
            .WithSummary("Get a policy version by id (Staff only; Drafts visible to Admin only)")
            .RequireAuthorization("StaffOnly");

        return app;
    }
}

