using FluentAssertions;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Features.ApplyDuePolicyVersions;
using Library.Modules.Core.Policy.Services;
using Library.Modules.Core.Shared.Events;
using Library.UnitTests.TestHelpers;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Library.UnitTests.Policy;

public class PolicyActivationWorkerTests
{
    private static PolicyVersion MakeDueVersion(int versionNumber, DateOnly effectiveFrom, decimal rate)
    {
        var d = PolicyParameterCatalog.DefaultPolicy;
        return new PolicyVersion
        {
            VersionNumber = versionNumber,
            EffectiveFrom = effectiveFrom,
            Status = PolicyVersionStatus.Scheduled,
            MaxActiveLoans = d.MaxActiveLoans,
            MaxRenewals = d.MaxRenewals,
            RenewalExtensionDays = d.RenewalExtensionDays,
            StandardLoanDays = d.StandardLoanDays,
            MaxActiveReservations = d.MaxActiveReservations,
            ReservationHoldHours = d.ReservationHoldHours,
            ReservationHandoverHoldHours = d.ReservationHandoverHoldHours,
            FineDailyRate = rate,
            FineCapMultiplier = d.FineCapMultiplier,
            FinePaymentDueDays = d.FinePaymentDueDays,
            FineGraceDays = d.FineGraceDays,
            DueSoonRemindDays = d.DueSoonRemindDays,
            Reason = "Test",
            PublishedAt = DateTime.UtcNow
        };
    }

    [Fact]
    public async Task ApplyDuePolicyVersions_Should_Apply_Once_And_Not_Reapply()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var cache = new PolicyCacheService();
        var clock = new FakeClock(new DateOnly(2026, 12, 13));
        var mediator = Substitute.For<IMediator>();

        var v1 = MakeDueVersion(1, new DateOnly(2000, 1, 1), 5000m);
        v1.AppliedAt = DateTime.UtcNow;
        v1.AppliedNotifiedAt = DateTime.UtcNow;
        var v2 = MakeDueVersion(2, new DateOnly(2026, 12, 13), 7000m);
        db.PolicyVersions.AddRange(v1, v2);
        await db.SaveChangesAsync();

        var handler = new ApplyDuePolicyVersionsHandler(db, cache, clock, mediator, NullLogger<ApplyDuePolicyVersionsHandler>.Instance);

        var firstRun = await handler.Handle(new ApplyDuePolicyVersionsCommand(), CancellationToken.None);
        var secondRun = await handler.Handle(new ApplyDuePolicyVersionsCommand(), CancellationToken.None);

        firstRun.Should().Be(1);
        secondRun.Should().Be(0);
        await mediator.Received(1).Publish(
            Arg.Is<LibraryPolicyAppliedEvent>(e => e.VersionNumber == 2 && e.Changes.Count == 1),
            Arg.Any<CancellationToken>());

        var updated = await db.PolicyVersions.FirstAsync(v => v.VersionNumber == 2);
        updated.AppliedAt.Should().NotBeNull();
        updated.AppliedNotifiedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task ApplyDuePolicyVersions_Should_Retry_When_Publish_Fails()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var cache = new PolicyCacheService();
        var clock = new FakeClock(new DateOnly(2026, 12, 13));
        var mediator = Substitute.For<IMediator>();

        db.PolicyVersions.Add(MakeDueVersion(1, new DateOnly(2026, 12, 13), 6000m));
        await db.SaveChangesAsync();

        mediator.Publish(Arg.Any<LibraryPolicyAppliedEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new InvalidOperationException("Transient error")), _ => Task.CompletedTask);

        var handler = new ApplyDuePolicyVersionsHandler(db, cache, clock, mediator, NullLogger<ApplyDuePolicyVersionsHandler>.Instance);

        var firstRun = await handler.Handle(new ApplyDuePolicyVersionsCommand(), CancellationToken.None);
        firstRun.Should().Be(0);
        (await db.PolicyVersions.FirstAsync()).AppliedNotifiedAt.Should().BeNull();

        var secondRun = await handler.Handle(new ApplyDuePolicyVersionsCommand(), CancellationToken.None);
        secondRun.Should().Be(1);
        (await db.PolicyVersions.FirstAsync()).AppliedNotifiedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task ApplyDuePolicyVersions_Should_Handle_Empty_Table_Without_Error()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var handler = new ApplyDuePolicyVersionsHandler(
            db, new PolicyCacheService(), new FakeClock(new DateOnly(2026, 12, 13)),
            Substitute.For<IMediator>(), NullLogger<ApplyDuePolicyVersionsHandler>.Instance);

        var count = await handler.Handle(new ApplyDuePolicyVersionsCommand(), CancellationToken.None);
        count.Should().Be(0);
    }
}

