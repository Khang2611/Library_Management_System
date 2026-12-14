using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Policy.Features.SeedDefaultPolicy;

public sealed class SeedDefaultPolicyHandler : IRequestHandler<SeedDefaultPolicyCommand, bool>
{
    private readonly PolicyDbContext _db;
    private readonly PolicyCacheService _cache;
    private readonly ILogger<SeedDefaultPolicyHandler> _logger;

    public SeedDefaultPolicyHandler(
        PolicyDbContext db,
        PolicyCacheService cache,
        ILogger<SeedDefaultPolicyHandler> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    public async Task<bool> Handle(SeedDefaultPolicyCommand request, CancellationToken ct)
    {
        if (await _db.PolicyVersions.AnyAsync(ct))
        {
            var legacyDefault = await _db.PolicyVersions
                .FirstOrDefaultAsync(v =>
                    v.VersionNumber == 1 &&
                    v.EffectiveFrom == new DateOnly(2000, 1, 1) &&
                    v.Reason == PolicyParameterCatalog.DefaultReason, ct);

            if (legacyDefault is not null)
            {
                var targetExists = await _db.PolicyVersions
                    .AnyAsync(v => v.Id != legacyDefault.Id && v.Status == PolicyVersionStatus.Scheduled && v.EffectiveFrom == PolicyParameterCatalog.DefaultEffectiveFrom, ct);
                if (!targetExists)
                {
                    legacyDefault.EffectiveFrom = PolicyParameterCatalog.DefaultEffectiveFrom;
                    await _db.SaveChangesAsync(ct);
                    _cache.Invalidate();
                }
            }

            return false;
        }

        var d = PolicyParameterCatalog.DefaultPolicy;
        var now = DateTime.UtcNow;

        var initial = new PolicyVersion
        {
            VersionNumber = 1,
            EffectiveFrom = PolicyParameterCatalog.DefaultEffectiveFrom,
            Status = PolicyVersionStatus.Scheduled,
            MaxActiveLoans = d.MaxActiveLoans,
            MaxRenewals = d.MaxRenewals,
            RenewalExtensionDays = d.RenewalExtensionDays,
            StandardLoanDays = d.StandardLoanDays,
            MaxActiveReservations = d.MaxActiveReservations,
            ReservationHoldHours = d.ReservationHoldHours,
            ReservationHandoverHoldHours = d.ReservationHandoverHoldHours,
            FineDailyRate = d.FineDailyRate,
            FineCapMultiplier = d.FineCapMultiplier,
            FinePaymentDueDays = d.FinePaymentDueDays,
            FineGraceDays = d.FineGraceDays,
            DueSoonRemindDays = d.DueSoonRemindDays,
            Reason = PolicyParameterCatalog.DefaultReason,
            CreatedBy = 0,
            CreatedAt = now,
            PublishedAt = now,
            AppliedAt = now,
            AppliedNotifiedAt = now
        };

        _db.PolicyVersions.Add(initial);
        await _db.SaveChangesAsync(ct);
        _cache.Invalidate();

        _logger.LogInformation("[Seed] Default policy version v1 seeded (EffectiveFrom={EffectiveFrom}).", initial.EffectiveFrom);
        return true;
    }
}

