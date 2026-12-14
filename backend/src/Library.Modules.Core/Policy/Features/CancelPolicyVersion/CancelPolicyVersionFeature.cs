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

namespace Library.Modules.Core.Policy.Features.CancelPolicyVersion;

public sealed record CancelPolicyVersionBody(string CancelReason);

public sealed record CancelPolicyVersionRequest(
    int Id,
    int AdminAccountId,
    string CancelReason
) : IRequest<ApiResponse<bool>>;

public sealed class CancelPolicyVersionHandler : IRequestHandler<CancelPolicyVersionRequest, ApiResponse<bool>>
{
    private readonly PolicyDbContext _db;
    private readonly PolicyCacheService _cache;
    private readonly IClock _clock;
    private readonly IMediator _mediator;

    public CancelPolicyVersionHandler(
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

    public async Task<ApiResponse<bool>> Handle(CancelPolicyVersionRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.CancelReason) || request.CancelReason.Trim().Length > 500)
        {
            return ApiResponse<bool>.Fail("Lý do hủy là bắt buộc và không vượt quá 500 ký tự.");
        }

        var entity = await _db.PolicyVersions.FirstOrDefaultAsync(v => v.Id == request.Id, ct);
        if (entity is null)
        {
            return ApiResponse<bool>.Fail("Không tìm thấy phiên bản quy định.");
        }

        if (entity.Status != PolicyVersionStatus.Scheduled)
        {
            return ApiResponse<bool>.Fail("Chỉ có thể hủy phiên bản đã lên lịch.");
        }

        var today = _clock.Today();
        if (entity.EffectiveFrom <= today)
        {
            return ApiResponse<bool>.Fail("Phiên bản đã hoặc đang có hiệu lực là bất biến, không thể hủy.");
        }

        entity.Status = PolicyVersionStatus.Cancelled;
        entity.CancelReason = request.CancelReason.Trim();
        entity.UpdatedBy = request.AdminAccountId;
        entity.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApiResponse<bool>.Fail("Dữ liệu vừa được người khác cập nhật, vui lòng tải lại.");
        }

        _cache.Invalidate();

        await _mediator.Publish(new LibraryPolicyCancelledEvent(entity.Id, entity.EffectiveFrom), ct);

        return ApiResponse<bool>.Ok(true);
    }
}

public static class CancelPolicyVersionEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/policy/versions/{id:int}/cancel",
            async (int id, CancelPolicyVersionBody body, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
                Results.Ok(await mediator.Send(new CancelPolicyVersionRequest(id, user.GetAccountId(), body.CancelReason), ct)))
            .WithTags("Policy")
            .WithSummary("Cancel a future scheduled policy version (Admin only)")
            .RequireAuthorization("AdminOnly");

        return app;
    }
}

