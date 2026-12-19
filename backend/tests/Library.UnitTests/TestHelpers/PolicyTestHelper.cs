using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Services;
using Library.Modules.Core.Shared;
using MediatR;
using NSubstitute;

namespace Library.UnitTests.TestHelpers;

public sealed class FakeClock : IClock
{
    public DateOnly CurrentDate { get; set; }

    public FakeClock(DateOnly initialDate)
    {
        CurrentDate = initialDate;
    }

    public DateOnly Today() => CurrentDate;
}

public static class PolicyTestHelper
{
    public static LibraryPolicyDto DefaultPolicy => PolicyParameterCatalog.DefaultPolicy;

    public static IReadOnlyList<PolicyTimelineSegmentDto> SingleSegmentTimeline(
        DateOnly from,
        DateOnly to,
        LibraryPolicyDto? policy = null)
    {
        return [new PolicyTimelineSegmentDto(from, to, policy ?? DefaultPolicy)];
    }

    public static void MockDefaultPolicy(ISender sender, LibraryPolicyDto? policy = null)
    {
        var dto = policy ?? DefaultPolicy;
        sender.Send(Arg.Any<GetLibraryPolicyQuery>(), Arg.Any<CancellationToken>())
            .Returns(dto);

        sender.Send(Arg.Any<GetPolicyTimelineQuery>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var q = callInfo.Arg<GetPolicyTimelineQuery>();
                return (IReadOnlyList<PolicyTimelineSegmentDto>)
                    [new PolicyTimelineSegmentDto(q.From, q.To, dto)];
            });
    }
}

