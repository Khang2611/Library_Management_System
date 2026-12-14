using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Services;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Policy.Features.GetPublicPolicy;

public sealed record UpcomingPolicyDto(
    int VersionId,
    int VersionNumber,
    DateOnly EffectiveFrom,
    IReadOnlyList<PolicyChange> Changes
);

public sealed record PublicPolicyResponseDto(
    LibraryPolicyDto Current,
    UpcomingPolicyDto? Upcoming
);

public sealed record GetPublicPolicyRequest() : IRequest<ApiResponse<PublicPolicyResponseDto>>;

public sealed class GetPublicPolicyHandler
    : IRequestHandler<GetPublicPolicyRequest, ApiResponse<PublicPolicyResponseDto>>
{
    private readonly PolicyDbContext _db;
    private readonly ISender _sender;
    private readonly IClock _clock;

    public GetPublicPolicyHandler(PolicyDbContext db, ISender sender, IClock clock)
    {
        _db = db;
        _sender = sender;
        _clock = clock;
    }

    public async Task<ApiResponse<PublicPolicyResponseDto>> Handle(
        GetPublicPolicyRequest request,
        CancellationToken ct)
    {
        var today = _clock.Today();
        var current = await _sender.Send(new GetLibraryPolicyQuery(today), ct);

        var upcomingEntity = await _db.PolicyVersions
            .AsNoTracking()
            .Where(v => v.Status == PolicyVersionStatus.Scheduled && v.EffectiveFrom > today)
            .OrderBy(v => v.EffectiveFrom)
            .ThenBy(v => v.VersionNumber)
            .FirstOrDefaultAsync(ct);

        UpcomingPolicyDto? upcoming = null;
        if (upcomingEntity is not null)
        {
            var changes = PolicyParameterCatalog.ComputeChanges(current, upcomingEntity.ToDto());
            upcoming = new UpcomingPolicyDto(
                upcomingEntity.Id,
                upcomingEntity.VersionNumber,
                upcomingEntity.EffectiveFrom,
                changes);
        }

        return ApiResponse<PublicPolicyResponseDto>.Ok(new PublicPolicyResponseDto(current, upcoming));
    }
}

public static class GetPublicPolicyEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/policy/public",
            async (IMediator mediator, CancellationToken ct) =>
                Results.Ok(await mediator.Send(new GetPublicPolicyRequest(), ct)))
            .WithTags("Policy")
            .WithSummary("Get current active library policy and upcoming scheduled change (Public)")
            .AllowAnonymous();

        return app;
    }
}

