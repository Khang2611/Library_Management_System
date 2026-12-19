using FluentAssertions;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Features.GetLibraryPolicy;
using Library.Modules.Core.Policy.Features.GetPolicyTimeline;
using Library.Modules.Core.Policy.Features.SeedDefaultPolicy;
using Library.Modules.Core.Policy.Services;
using Library.UnitTests.TestHelpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Library.UnitTests.Policy;

public class PolicyResolutionTests
{
    private static PolicyVersion MakeVersion(
        int versionNumber,
        DateOnly effectiveFrom,
        PolicyVersionStatus status,
        decimal fineDailyRate = 5000m,
        int maxActiveLoans = 5)
    {
        var d = PolicyParameterCatalog.DefaultPolicy;
        return new PolicyVersion
        {
            VersionNumber = versionNumber,
            EffectiveFrom = effectiveFrom,
            Status = status,
            MaxActiveLoans = maxActiveLoans,
            MaxRenewals = d.MaxRenewals,
            RenewalExtensionDays = d.RenewalExtensionDays,
            StandardLoanDays = d.StandardLoanDays,
            MaxActiveReservations = d.MaxActiveReservations,
            ReservationHoldHours = d.ReservationHoldHours,
            ReservationHandoverHoldHours = d.ReservationHandoverHoldHours,
            FineDailyRate = fineDailyRate,
            FineCapMultiplier = d.FineCapMultiplier,
            FinePaymentDueDays = d.FinePaymentDueDays,
            FineGraceDays = d.FineGraceDays,
            DueSoonRemindDays = d.DueSoonRemindDays,
            Reason = "Test"
        };
    }

    [Fact]
    public async Task GetLibraryPolicy_Should_Resolve_By_Date_And_Ignore_Draft_And_Cancelled()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        db.PolicyVersions.AddRange(
            MakeVersion(1, new DateOnly(2026, 1, 1), PolicyVersionStatus.Scheduled, fineDailyRate: 5000m),
            MakeVersion(2, new DateOnly(2026, 12, 5), PolicyVersionStatus.Draft, fineDailyRate: 9000m),
            MakeVersion(3, new DateOnly(2026, 12, 6), PolicyVersionStatus.Cancelled, fineDailyRate: 8000m),
            MakeVersion(4, new DateOnly(2026, 12, 10), PolicyVersionStatus.Scheduled, fineDailyRate: 7000m)
        );
        await db.SaveChangesAsync();

        var cache = new PolicyCacheService();
        var clock = new FakeClock(new DateOnly(2026, 12, 7));
        var handler = new GetLibraryPolicyHandler(db, cache, clock, NullLogger<GetLibraryPolicyHandler>.Instance);

        // Before first version -> uses first version (v1)
        var beforeFirst = await handler.Handle(new GetLibraryPolicyQuery(new DateOnly(2025, 12, 31)), CancellationToken.None);
        beforeFirst.VersionNumber.Should().Be(1);
        beforeFirst.FineDailyRate.Should().Be(5000m);

        // Between v1 and v4 (ignoring Draft v2 and Cancelled v3) -> uses v1
        var between = await handler.Handle(new GetLibraryPolicyQuery(null), CancellationToken.None);
        between.VersionNumber.Should().Be(1);
        between.FineDailyRate.Should().Be(5000m);

        // On exact effective date of v4 -> uses v4
        var exact = await handler.Handle(new GetLibraryPolicyQuery(new DateOnly(2026, 12, 10)), CancellationToken.None);
        exact.VersionNumber.Should().Be(4);
        exact.FineDailyRate.Should().Be(7000m);

        // After v4 -> uses v4
        var after = await handler.Handle(new GetLibraryPolicyQuery(new DateOnly(2026, 12, 20)), CancellationToken.None);
        after.VersionNumber.Should().Be(4);
    }

    [Fact]
    public async Task GetPolicyTimeline_Should_Cover_Full_Range_With_Contiguous_Segments()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        db.PolicyVersions.AddRange(
            MakeVersion(1, new DateOnly(2026, 1, 1), PolicyVersionStatus.Scheduled, fineDailyRate: 5000m),
            MakeVersion(2, new DateOnly(2026, 12, 5), PolicyVersionStatus.Scheduled, fineDailyRate: 6000m),
            MakeVersion(3, new DateOnly(2026, 12, 8), PolicyVersionStatus.Scheduled, fineDailyRate: 8000m)
        );
        await db.SaveChangesAsync();

        var cache = new PolicyCacheService();
        var handler = new GetPolicyTimelineHandler(db, cache, NullLogger<GetPolicyTimelineHandler>.Instance);

        var timeline = await handler.Handle(
            new GetPolicyTimelineQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10)),
            CancellationToken.None);

        timeline.Should().HaveCount(3);
        timeline[0].Should().BeEquivalentTo(new { FromDate = new DateOnly(2026, 12, 1), ToDate = new DateOnly(2026, 12, 4) });
        timeline[0].Policy.VersionNumber.Should().Be(1);
        timeline[1].Should().BeEquivalentTo(new { FromDate = new DateOnly(2026, 12, 5), ToDate = new DateOnly(2026, 12, 7) });
        timeline[1].Policy.VersionNumber.Should().Be(2);
        timeline[2].Should().BeEquivalentTo(new { FromDate = new DateOnly(2026, 12, 8), ToDate = new DateOnly(2026, 12, 10) });
        timeline[2].Policy.VersionNumber.Should().Be(3);
    }

    [Fact]
    public async Task PolicyCacheService_Should_Fallback_To_LastKnownGood_When_Db_Fails()
    {
        var dbName = Guid.NewGuid().ToString();
        var cache = new PolicyCacheService();

        using (var db1 = TestDbContextFactory.CreatePolicyDbContext(dbName))
        {
            db1.PolicyVersions.Add(MakeVersion(1, new DateOnly(2026, 1, 1), PolicyVersionStatus.Scheduled, fineDailyRate: 7500m));
            await db1.SaveChangesAsync();

            var firstLoad = await cache.GetScheduledVersionsAsync(db1, NullLogger.Instance, CancellationToken.None);
            firstLoad.Should().ContainSingle(v => v.FineDailyRate == 7500m);
        }

        // Invalidate TTL and pass a disposed DbContext to simulate DB failure
        cache.Invalidate();
        var disposedDb = TestDbContextFactory.CreatePolicyDbContext(dbName);
        await disposedDb.DisposeAsync();

        var fallback = await cache.GetScheduledVersionsAsync(disposedDb, NullLogger.Instance, CancellationToken.None);
        fallback.Should().ContainSingle(v => v.FineDailyRate == 7500m);
    }

    [Fact]
    public async Task SeedDefaultPolicy_Should_Be_Idempotent_And_Seed_Version_1()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var cache = new PolicyCacheService();
        var handler = new SeedDefaultPolicyHandler(db, cache, NullLogger<SeedDefaultPolicyHandler>.Instance);

        var first = await handler.Handle(new SeedDefaultPolicyCommand(), CancellationToken.None);
        var second = await handler.Handle(new SeedDefaultPolicyCommand(), CancellationToken.None);

        first.Should().BeTrue();
        second.Should().BeFalse();
        var all = await db.PolicyVersions.ToListAsync();
        all.Should().ContainSingle();
        all[0].VersionNumber.Should().Be(1);
        all[0].Status.Should().Be(PolicyVersionStatus.Scheduled);
        all[0].EffectiveFrom.Should().Be(new DateOnly(2026, 11, 11));
    }
}

