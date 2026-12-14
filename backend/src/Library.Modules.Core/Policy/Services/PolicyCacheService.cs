using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Policy.Services;

public sealed class PolicyCacheService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    private readonly object _gate = new();
    private IReadOnlyList<LibraryPolicyDto>? _cachedScheduled;
    private DateTime _expiresAtUtc = DateTime.MinValue;
    private IReadOnlyList<LibraryPolicyDto>? _lastKnownGood;

    public void Invalidate()
    {
        lock (_gate)
        {
            _cachedScheduled = null;
            _expiresAtUtc = DateTime.MinValue;
        }
    }

    public async Task<IReadOnlyList<LibraryPolicyDto>> GetScheduledVersionsAsync(
        PolicyDbContext db,
        ILogger logger,
        CancellationToken ct)
    {
        var nowUtc = DateTime.UtcNow;
        lock (_gate)
        {
            if (_cachedScheduled is not null && nowUtc < _expiresAtUtc)
            {
                return _cachedScheduled;
            }
        }

        try
        {
            var versions = await db.PolicyVersions
                .AsNoTracking()
                .Where(v => v.Status == PolicyVersionStatus.Scheduled)
                .OrderBy(v => v.EffectiveFrom)
                .ThenBy(v => v.VersionNumber)
                .Select(v => v.ToDto())
                .ToListAsync(ct);

            lock (_gate)
            {
                _cachedScheduled = versions;
                _expiresAtUtc = DateTime.UtcNow.Add(CacheTtl);
                if (versions.Count > 0)
                {
                    _lastKnownGood = versions;
                }
            }

            return versions;
        }
        catch (Exception ex)
        {
            IReadOnlyList<LibraryPolicyDto>? fallback;
            lock (_gate)
            {
                fallback = _lastKnownGood;
            }

            if (fallback is { Count: > 0 })
            {
                logger.LogWarning(
                    ex,
                    "Không thể đọc cấu hình quy định từ CSDL; sử dụng bản đọc thành công gần nhất trong bộ nhớ (last known good).");
                return fallback;
            }

            logger.LogError(
                ex,
                "Không thể đọc cấu hình quy định từ CSDL và chưa có bản lưu trong bộ nhớ; sử dụng giá trị mặc định của PolicyParameterCatalog.");
            return [PolicyParameterCatalog.DefaultPolicy];
        }
    }

    public static LibraryPolicyDto ResolveForDate(
        IReadOnlyList<LibraryPolicyDto> scheduledVersions,
        DateOnly date)
    {
        if (scheduledVersions.Count == 0)
        {
            return PolicyParameterCatalog.DefaultPolicy;
        }

        LibraryPolicyDto? matched = null;
        for (var i = 0; i < scheduledVersions.Count; i++)
        {
            var v = scheduledVersions[i];
            if (v.EffectiveFrom <= date && (matched is null || v.EffectiveFrom >= matched.EffectiveFrom))
            {
                matched = v;
            }
        }

        if (matched is not null)
        {
            return matched;
        }

        // Nếu ngày truy vấn nhỏ hơn EffectiveFrom của phiên bản đầu tiên, dùng phiên bản đầu tiên.
        return scheduledVersions.OrderBy(v => v.EffectiveFrom).First();
    }

    public static IReadOnlyList<PolicyTimelineSegmentDto> BuildTimeline(
        IReadOnlyList<LibraryPolicyDto> scheduledVersions,
        DateOnly from,
        DateOnly to)
    {
        if (to < from)
        {
            return [];
        }

        var ordered = scheduledVersions
            .OrderBy(v => v.EffectiveFrom)
            .ThenBy(v => v.VersionNumber)
            .ToList();

        if (ordered.Count == 0)
        {
            return [new PolicyTimelineSegmentDto(from, to, PolicyParameterCatalog.DefaultPolicy)];
        }

        var segments = new List<PolicyTimelineSegmentDto>();
        var cursor = from;

        while (cursor <= to)
        {
            var active = ResolveForDate(ordered, cursor);
            var next = ordered.FirstOrDefault(v =>
                v.EffectiveFrom > cursor &&
                v.EffectiveFrom > active.EffectiveFrom &&
                v.EffectiveFrom <= to);

            var segEnd = next is not null ? next.EffectiveFrom.AddDays(-1) : to;
            segments.Add(new PolicyTimelineSegmentDto(cursor, segEnd, active));
            cursor = segEnd.AddDays(1);
        }

        return segments;
    }
}

