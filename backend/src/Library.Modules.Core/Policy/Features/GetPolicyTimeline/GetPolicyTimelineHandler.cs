using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Services;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Policy.Features.GetPolicyTimeline;

public sealed class GetPolicyTimelineHandler
    : IRequestHandler<GetPolicyTimelineQuery, IReadOnlyList<PolicyTimelineSegmentDto>>
{
    private readonly PolicyDbContext _db;
    private readonly PolicyCacheService _cache;
    private readonly ILogger<GetPolicyTimelineHandler> _logger;

    public GetPolicyTimelineHandler(
        PolicyDbContext db,
        PolicyCacheService cache,
        ILogger<GetPolicyTimelineHandler> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IReadOnlyList<PolicyTimelineSegmentDto>> Handle(
        GetPolicyTimelineQuery request,
        CancellationToken ct)
    {
        var versions = await _cache.GetScheduledVersionsAsync(_db, _logger, ct);
        return PolicyCacheService.BuildTimeline(versions, request.From, request.To);
    }
}

