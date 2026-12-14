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

namespace Library.Modules.Core.Policy.Features.UpdatePolicyVersion;

public sealed record UpdatePolicyVersionBody(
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
    int DueSoonRemindDays,
    uint? RowVersion = null
);

public sealed record UpdatePolicyVersionRequest(
    int Id,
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
    int DueSoonRemindDays,
    uint? RowVersion = null
) : IRequest<ApiResponse<bool>>;

public sealed class UpdatePolicyVersionHandler : IRequestHandler<UpdatePolicyVersionRequest, ApiResponse<bool>>
{
    private readonly PolicyDbContext _db;
    private readonly PolicyCacheService _cache;
    private readonly IClock _clock;
    private readonly IMediator _mediator;

    public UpdatePolicyVersionHandler(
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

    public async Task<ApiResponse<bool>> Handle(UpdatePolicyVersionRequest request, CancellationToken ct)
    {
        var entity = await _db.PolicyVersions.FirstOrDefaultAsync(v => v.Id == request.Id, ct);
        if (entity is null)
        {
            return ApiResponse<bool>.Fail("Không tìm thấy phiên bản quy định.");
        }

        if (entity.Status == PolicyVersionStatus.Cancelled)
        {
            return ApiResponse<bool>.Fail("Không thể chỉnh sửa phiên bản đã hủy.");
        }

        if (request.RowVersion.HasValue)
        {
            _db.Entry(entity).Property(v => v.RowVersion).OriginalValue = request.RowVersion.Value;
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

        IReadOnlyList<PolicyChange> scheduledChanges = [];
        var wasScheduled = entity.Status == PolicyVersionStatus.Scheduled;

        if (!wasScheduled)
        {
            if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500)
            {
                return ApiResponse<bool>.Fail("Lý do thay đổi là bắt buộc và không vượt quá 500 ký tự.");
            }

            var errors = PolicyParameterCatalog.Validate(values);
            if (errors.Count > 0)
            {
                return ApiResponse<bool>.Fail(string.Join(" ", errors));
            }
        }
        else
        {
            var today = _clock.Today();
            if (entity.EffectiveFrom <= today)
            {
                return ApiResponse<bool>.Fail("Phiên bản đã hoặc đang có hiệu lực là bất biến, không thể chỉnh sửa.");
            }

            if (entity.EffectiveFrom < today.AddDays(PolicyParameterCatalog.MinNoticeDays))
            {
                return ApiResponse<bool>.Fail(
                    $"Chỉ có thể chỉnh sửa phiên bản đã lên lịch khi còn ít nhất {PolicyParameterCatalog.MinNoticeDays} ngày trước ngày hiệu lực.");
            }

            var candidateDto = new Contracts.LibraryPolicyDto(
                entity.Id,
                entity.VersionNumber,
                request.EffectiveFrom,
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

            var (ok, error, changes) = await PolicyScheduleValidator.ValidateForScheduleAsync(
                _db,
                entity.Id,
                request.EffectiveFrom,
                request.Reason,
                values,
                candidateDto,
                today,
                ct);

            if (!ok)
            {
                return ApiResponse<bool>.Fail(error!);
            }

            scheduledChanges = changes;
        }

        entity.EffectiveFrom = request.EffectiveFrom;
        entity.Reason = request.Reason.Trim();
        entity.MaxActiveLoans = request.MaxActiveLoans;
        entity.MaxRenewals = request.MaxRenewals;
        entity.RenewalExtensionDays = request.RenewalExtensionDays;
        entity.StandardLoanDays = request.StandardLoanDays;
        entity.MaxActiveReservations = request.MaxActiveReservations;
        entity.ReservationHoldHours = request.ReservationHoldHours;
        entity.ReservationHandoverHoldHours = request.ReservationHandoverHoldHours;
        entity.FineDailyRate = request.FineDailyRate;
        entity.FineCapMultiplier = request.FineCapMultiplier;
        entity.FinePaymentDueDays = request.FinePaymentDueDays;
        entity.FineGraceDays = request.FineGraceDays;
        entity.DueSoonRemindDays = request.DueSoonRemindDays;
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

        if (wasScheduled)
        {
            _cache.Invalidate();
            await _mediator.Publish(new LibraryPolicyScheduledEvent(
                entity.Id,
                entity.VersionNumber,
                entity.EffectiveFrom,
                scheduledChanges,
                IsUpdate: true), ct);
        }

        return ApiResponse<bool>.Ok(true);
    }
}

public static class UpdatePolicyVersionEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapPut("/api/policy/versions/{id:int}",
            async (int id, UpdatePolicyVersionBody body, ClaimsPrincipal user, IMediator mediator, CancellationToken ct) =>
            {
                var req = new UpdatePolicyVersionRequest(
                    id,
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
                    body.DueSoonRemindDays,
                    body.RowVersion);
                return Results.Ok(await mediator.Send(req, ct));
            })
            .WithTags("Policy")
            .WithSummary("Update a draft or eligible scheduled policy version (Admin only)")
            .RequireAuthorization("AdminOnly");

        return app;
    }
}

