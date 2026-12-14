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

namespace Library.Modules.Core.Policy.Features.PublishPolicyVersion;

public sealed record PublishPolicyVersionRequest(int Id, int AdminAccountId) : IRequest<ApiResponse<bool>>;

public sealed class PublishPolicyVersionHandler : IRequestHandler<PublishPolicyVersionRequest, ApiResponse<bool>>
{
    private readonly PolicyDbContext _db;
    private readonly PolicyCacheService _cache;
    private readonly IClock _clock;
    private readonly IMediator _mediator;

    public PublishPolicyVersionHandler(
        PolicyDbContext db,
        PolicyCacheService cache,
        IClock clock,
        IMediator mediator)
    {
        _db = db;
        _cache = cache;
        _clock = clock;
        _mediator = mediator;
    }

    public async Task<ApiResponse<bool>> Handle(PublishPolicyVersionRequest request, CancellationToken ct)
    {
        var entity = await _db.PolicyVersions.FirstOrDefaultAsync(v => v.Id == request.Id, ct);
        if (entity is null)
        {
            return ApiResponse<bool>.Fail("Không tìm thấy phiên bản quy định.");
        }

        if (entity.Status != PolicyVersionStatus.Draft)
        {
            return ApiResponse<bool>.Fail("Chỉ có thể phát hành phiên bản đang ở trạng thái Nháp (Chưa phát hành).");
        }

        var values = new PolicyParameterValues(
            entity.MaxActiveLoans,
            entity.MaxRenewals,
            entity.RenewalExtensionDays,
            entity.StandardLoanDays,
            entity.MaxActiveReservations,
            entity.ReservationHoldHours,
            entity.ReservationHandoverHoldHours,
            entity.FineDailyRate,
            entity.FineCapMultiplier,
            entity.FinePaymentDueDays,
            entity.FineGraceDays,
            entity.DueSoonRemindDays);

        var today = _clock.Today();
        var (ok, error, changes) = await PolicyScheduleValidator.ValidateForScheduleAsync(
            _db,
            entity.Id,
            entity.EffectiveFrom,
            entity.Reason,
            values,
            entity.ToDto(),
            today,
            ct);

        if (!ok)
        {
            return ApiResponse<bool>.Fail(error!);
        }

        var now = DateTime.UtcNow;
        entity.Status = PolicyVersionStatus.Scheduled;
        entity.PublishedAt = now;
        entity.UpdatedBy = request.AdminAccountId;
        entity.UpdatedAt = now;

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApiResponse<bool>.Fail("Dữ liệu vừa được người khác cập nhật, vui lòng tải lại.");
        }

        _cache.Invalidate();

        await _mediator.Publish(new LibraryPolicyScheduledEvent(
            entity.Id,
            entity.VersionNumber,
            entity.EffectiveFrom,
            changes,
            IsUpdate: false), ct);

        return ApiResponse<bool>.Ok(true);
    }
}

public static class PublishPolicyVersionEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/policy/versions/{id:int}/publish",
            async (int id, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
                Results.Ok(await mediator.Send(new PublishPolicyVersionRequest(id, user.GetAccountId()), ct)))
            .WithTags("Policy")
            .WithSummary("Publish a draft policy version to Scheduled (Admin only)")
            .RequireAuthorization("AdminOnly");

        return app;
    }
}

