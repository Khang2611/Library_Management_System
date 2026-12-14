using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Services;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Policy.Features.GetLibraryPolicy;

public sealed class GetLibraryPolicyHandler : IRequestHandler<GetLibraryPolicyQuery, LibraryPolicyDto>
{
    private readonly PolicyDbContext _db;
    private readonly PolicyCacheService _cache;
    private readonly IClock _clock;
    private readonly ILogger<GetLibraryPolicyHandler> _logger;

    public GetLibraryPolicyHandler(
        PolicyDbContext db,
        PolicyCacheService cache,
        IClock clock,
        ILogger<GetLibraryPolicyHandler> logger)
    {
        _db = db;
        _cache = cache;
        _clock = clock;
        _logger = logger;
    }

    public async Task<LibraryPolicyDto> Handle(GetLibraryPolicyQuery request, CancellationToken ct)
    {
        var asOf = request.AsOf ?? _clock.Today();
        var versions = await _cache.GetScheduledVersionsAsync(_db, _logger, ct);
        return PolicyCacheService.ResolveForDate(versions, asOf);
    }
}

