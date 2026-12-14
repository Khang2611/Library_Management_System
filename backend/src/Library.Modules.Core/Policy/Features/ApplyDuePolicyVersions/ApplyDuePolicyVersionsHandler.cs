using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Services;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Policy.Features.ApplyDuePolicyVersions;

public sealed class ApplyDuePolicyVersionsHandler : IRequestHandler<ApplyDuePolicyVersionsCommand, int>
{
    private readonly PolicyDbContext _db;
    private readonly PolicyCacheService _cache;
    private readonly IClock _clock;
    private readonly IMediator _mediator;
    private readonly ILogger<ApplyDuePolicyVersionsHandler> _logger;

    public ApplyDuePolicyVersionsHandler(
        PolicyDbContext db,
        PolicyCacheService cache,
        IClock clock,
        IMediator mediator,
        ILogger<ApplyDuePolicyVersionsHandler> logger)
    {
        _db = db;
        _cache = cache;
        _clock = clock;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<int> Handle(ApplyDuePolicyVersionsCommand request, CancellationToken ct)
    {
        var today = _clock.Today();

        var dueVersions = await _db.PolicyVersions
            .Where(v => v.Status == PolicyVersionStatus.Scheduled
                     && v.EffectiveFrom <= today
                     && v.AppliedNotifiedAt == null)
            .OrderBy(v => v.EffectiveFrom)
            .ThenBy(v => v.VersionNumber)
            .ToListAsync(ct);

        if (dueVersions.Count == 0)
        {
            return 0;
        }

        var allScheduled = await _db.PolicyVersions
            .AsNoTracking()
            .Where(v => v.Status == PolicyVersionStatus.Scheduled)
            .ToListAsync(ct);

        var appliedCount = 0;

        foreach (var version in dueVersions)
        {
            _cache.Invalidate();
            var changes = PolicyDisplayHelper.ComputeChangesAgainstPrevious(version, allScheduled);

            try
            {
                await _mediator.Publish(new LibraryPolicyAppliedEvent(
                    version.Id,
                    version.VersionNumber,
                    version.EffectiveFrom,
                    changes), ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi phát LibraryPolicyAppliedEvent cho PolicyVersion #{VersionId} (v{VersionNumber}). Sẽ thử lại ở lần chạy sau.",
                    version.Id,
                    version.VersionNumber);
                continue;
            }

            var now = DateTime.UtcNow;
            version.AppliedAt ??= now;
            version.AppliedNotifiedAt = now;

            try
            {
                await _db.SaveChangesAsync(ct);
                appliedCount++;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Xung đột đồng thời khi đánh dấu AppliedNotifiedAt cho PolicyVersion #{VersionId}.",
                    version.Id);
            }
        }

        return appliedCount;
    }
}

