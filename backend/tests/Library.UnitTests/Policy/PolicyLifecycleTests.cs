using FluentAssertions;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Features.CancelPolicyVersion;
using Library.Modules.Core.Policy.Features.CreatePolicyDraft;
using Library.Modules.Core.Policy.Features.DeletePolicyDraft;
using Library.Modules.Core.Policy.Features.GetPolicyVersions;
using Library.Modules.Core.Policy.Features.PublishPolicyVersion;
using Library.Modules.Core.Policy.Features.SeedDefaultPolicy;
using Library.Modules.Core.Policy.Features.UpdatePolicyVersion;
using Library.Modules.Core.Policy.Services;
using Library.Modules.Core.Shared.Events;
using Library.UnitTests.TestHelpers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Library.UnitTests.Policy;

public class PolicyLifecycleTests
{
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly PolicyCacheService _cache = new();

    private static CreatePolicyDraftRequest ValidDraftRequest(
        DateOnly effectiveFrom,
        string reason = "Điều chỉnh quy định",
        decimal fineDailyRate = 7000m,
        int maxActiveLoans = 5,
        int maxRenewals = 3,
        int renewalExtensionDays = 7,
        int standardLoanDays = 14,
        int reservationHoldHours = 48,
        int reservationHandoverHoldHours = 72,
        int dueSoonRemindDays = 5) =>
        new(
            AdminAccountId: 1,
            EffectiveFrom: effectiveFrom,
            Reason: reason,
            MaxActiveLoans: maxActiveLoans,
            MaxRenewals: maxRenewals,
            RenewalExtensionDays: renewalExtensionDays,
            StandardLoanDays: standardLoanDays,
            MaxActiveReservations: 3,
            ReservationHoldHours: reservationHoldHours,
            ReservationHandoverHoldHours: reservationHandoverHoldHours,
            FineDailyRate: fineDailyRate,
            FineCapMultiplier: 1.5m,
            FinePaymentDueDays: 7,
            FineGraceDays: 2,
            DueSoonRemindDays: dueSoonRemindDays);

    [Fact]
    public async Task CreateDraft_Should_Not_Publish_Event()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var handler = new CreatePolicyDraftHandler(db);

        var res = await handler.Handle(ValidDraftRequest(new DateOnly(2026, 12, 20)), CancellationToken.None);

        res.Success.Should().BeTrue();
        await _mediator.DidNotReceive().Publish(Arg.Any<INotification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publish_Should_Succeed_And_Publish_Single_Event()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var clock = new FakeClock(new DateOnly(2026, 12, 13));
        await new SeedDefaultPolicyHandler(db, _cache, NullLogger<SeedDefaultPolicyHandler>.Instance)
            .Handle(new SeedDefaultPolicyCommand(), CancellationToken.None);

        var draftRes = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(new DateOnly(2026, 12, 16), fineDailyRate: 7000m), CancellationToken.None);

        var pubRes = await new PublishPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new PublishPolicyVersionRequest(draftRes.Data, 1), CancellationToken.None);

        pubRes.Success.Should().BeTrue();
        await _mediator.Received(1).Publish(
            Arg.Is<LibraryPolicyScheduledEvent>(e => e.VersionId == draftRes.Data && !e.IsUpdate && e.Changes.Count == 1),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(2)] // < today + 3
    [InlineData(0)]
    public async Task Publish_Should_Fail_When_EffectiveFrom_Less_Than_Today_Plus_3(int daysAhead)
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var today = new DateOnly(2026, 12, 13);
        var clock = new FakeClock(today);
        await new SeedDefaultPolicyHandler(db, _cache, NullLogger<SeedDefaultPolicyHandler>.Instance)
            .Handle(new SeedDefaultPolicyCommand(), CancellationToken.None);

        var draftRes = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(today.AddDays(daysAhead), fineDailyRate: 7000m), CancellationToken.None);

        var pubRes = await new PublishPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new PublishPolicyVersionRequest(draftRes.Data, 1), CancellationToken.None);

        pubRes.Success.Should().BeFalse();
        await _mediator.DidNotReceive().Publish(Arg.Any<LibraryPolicyScheduledEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publish_Should_Fail_When_Another_Upcoming_Scheduled_Exists_Or_No_Changes()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var today = new DateOnly(2026, 12, 13);
        var clock = new FakeClock(today);
        await new SeedDefaultPolicyHandler(db, _cache, NullLogger<SeedDefaultPolicyHandler>.Instance)
            .Handle(new SeedDefaultPolicyCommand(), CancellationToken.None);

        // No changes compared to default
        var noChangeDraft = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(today.AddDays(5), fineDailyRate: 5000m), CancellationToken.None);
        var noChangePub = await new PublishPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new PublishPolicyVersionRequest(noChangeDraft.Data, 1), CancellationToken.None);
        noChangePub.Success.Should().BeFalse();
        noChangePub.Error.Should().Contain("Không có thay đổi nào");

        // Publish one valid upcoming version
        var d1 = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(today.AddDays(5), fineDailyRate: 6000m), CancellationToken.None);
        (await new PublishPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new PublishPolicyVersionRequest(d1.Data, 1), CancellationToken.None)).Success.Should().BeTrue();

        // Second upcoming version should be rejected
        var d2 = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(today.AddDays(10), fineDailyRate: 7000m), CancellationToken.None);
        var p2 = await new PublishPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new PublishPolicyVersionRequest(d2.Data, 1), CancellationToken.None);
        p2.Success.Should().BeFalse();
    }

    [Fact]
    public async Task CreateDraft_Should_Reject_Out_Of_Range_Missing_Reason_And_Cross_Checks()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var handler = new CreatePolicyDraftHandler(db);
        var date = new DateOnly(2026, 12, 20);

        (await handler.Handle(ValidDraftRequest(date, reason: "  "), CancellationToken.None)).Success.Should().BeFalse();
        (await handler.Handle(ValidDraftRequest(date, maxActiveLoans: 0), CancellationToken.None)).Success.Should().BeFalse();
        (await handler.Handle(ValidDraftRequest(date, reservationHoldHours: 48, reservationHandoverHoldHours: 24), CancellationToken.None)).Success.Should().BeFalse();
        (await handler.Handle(ValidDraftRequest(date, maxRenewals: 10, renewalExtensionDays: 30), CancellationToken.None)).Success.Should().BeFalse();
        (await handler.Handle(ValidDraftRequest(date, standardLoanDays: 5, dueSoonRemindDays: 5), CancellationToken.None)).Success.Should().BeFalse();
    }

    [Fact]
    public async Task Update_And_Cancel_Should_Follow_Date_Rules_And_Delete_Only_For_Draft()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var clock = new FakeClock(new DateOnly(2026, 12, 13));
        await new SeedDefaultPolicyHandler(db, _cache, NullLogger<SeedDefaultPolicyHandler>.Instance)
            .Handle(new SeedDefaultPolicyCommand(), CancellationToken.None);

        // Create & publish for Dec 20
        var d1 = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(new DateOnly(2026, 12, 20), fineDailyRate: 6000m), CancellationToken.None);
        await new PublishPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new PublishPolicyVersionRequest(d1.Data, 1), CancellationToken.None);

        // Cannot delete Scheduled
        var delScheduled = await new DeletePolicyDraftHandler(db)
            .Handle(new DeletePolicyDraftRequest(d1.Data), CancellationToken.None);
        delScheduled.Success.Should().BeFalse();

        // Advance clock to Dec 18 (within 3 days of Dec 20): update rejected, cancel allowed
        clock.CurrentDate = new DateOnly(2026, 12, 18);
        var updateTooLate = await new UpdatePolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new UpdatePolicyVersionRequest(d1.Data, 1, new DateOnly(2026, 12, 22), "Sửa", 5, 3, 7, 14, 3, 48, 72, 7000m, 1.5m, 7, 2, 5), CancellationToken.None);
        updateTooLate.Success.Should().BeFalse();

        // Advance clock to Dec 20 (EffectiveFrom == today): both update and cancel rejected
        clock.CurrentDate = new DateOnly(2026, 12, 20);
        var cancelToday = await new CancelPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new CancelPolicyVersionRequest(d1.Data, 1, "Hủy"), CancellationToken.None);
        cancelToday.Success.Should().BeFalse();

        // Move back to Dec 18 (EffectiveFrom > today): cancel succeeds
        clock.CurrentDate = new DateOnly(2026, 12, 18);
        var cancelOk = await new CancelPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new CancelPolicyVersionRequest(d1.Data, 1, "Hoãn áp dụng"), CancellationToken.None);
        cancelOk.Success.Should().BeTrue();
        await _mediator.Received(1).Publish(Arg.Is<LibraryPolicyCancelledEvent>(e => e.VersionId == d1.Data), Arg.Any<CancellationToken>());

        // Draft can be hard deleted
        var d2 = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(new DateOnly(2026, 12, 25), fineDailyRate: 6500m), CancellationToken.None);
        var delDraft = await new DeletePolicyDraftHandler(db)
            .Handle(new DeletePolicyDraftRequest(d2.Data), CancellationToken.None);
        delDraft.Success.Should().BeTrue();
    }

    [Fact]
    public async Task GetPolicyVersions_Should_Hide_Drafts_From_Librarian_And_Endpoints_Have_Correct_Auth()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var clock = new FakeClock(new DateOnly(2026, 12, 13));
        await new SeedDefaultPolicyHandler(db, _cache, NullLogger<SeedDefaultPolicyHandler>.Instance)
            .Handle(new SeedDefaultPolicyCommand(), CancellationToken.None);
        await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(new DateOnly(2026, 12, 25), fineDailyRate: 6500m), CancellationToken.None);

        var queryHandler = new GetPolicyVersionsHandler(db, clock);
        var librarianView = await queryHandler.Handle(new GetPolicyVersionsRequest(IncludeDrafts: false), CancellationToken.None);
        var adminView = await queryHandler.Handle(new GetPolicyVersionsRequest(IncludeDrafts: true), CancellationToken.None);

        librarianView.Data.Should().HaveCount(1);
        librarianView.Data![0].DisplayStatus.Should().Be(PolicyDisplayHelper.StatusActive);
        adminView.Data.Should().HaveCount(2);
        adminView.Data!.Should().Contain(v => v.DisplayStatus == PolicyDisplayHelper.StatusDraft);

        // Verify endpoint authorization metadata
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton(_mediator);
        var app = builder.Build();
        Library.Modules.Core.Policy.Features.GetPublicPolicy.GetPublicPolicyEndpoint.Map(app);
        GetPolicyVersionsEndpoint.Map(app);
        CreatePolicyDraftEndpoint.Map(app);
        UpdatePolicyVersionEndpoint.Map(app);
        DeletePolicyDraftEndpoint.Map(app);
        PublishPolicyVersionEndpoint.Map(app);
        CancelPolicyVersionEndpoint.Map(app);

        var routes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(ds => ds.Endpoints).OfType<RouteEndpoint>().ToList();
        routes.First(r => r.RoutePattern.RawText == "/api/policy/public")
            .Metadata.GetMetadata<IAllowAnonymous>().Should().NotBeNull();
        routes.First(r => r.RoutePattern.RawText == "/api/policy/versions" && r.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("GET"))
            .Metadata.GetMetadata<IAuthorizeData>()!.Policy.Should().Be("StaffOnly");
        routes.First(r => r.RoutePattern.RawText == "/api/policy/versions" && r.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("POST"))
            .Metadata.GetMetadata<IAuthorizeData>()!.Policy.Should().Be("AdminOnly");
    }

    [Fact]
    public async Task D1_Publish_Should_Fail_When_EffectiveFrom_Not_Greater_Than_Existing_Scheduled()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var today = new DateOnly(2026, 12, 13);
        var clock = new FakeClock(today);
        // Existing active Scheduled version effective in the future relative to 2026-12-13? No, effective today+5, then clock moves to today+5
        await new SeedDefaultPolicyHandler(db, _cache, NullLogger<SeedDefaultPolicyHandler>.Instance)
            .Handle(new SeedDefaultPolicyCommand(), CancellationToken.None);

        var d1 = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(today.AddDays(5), fineDailyRate: 6000m), CancellationToken.None);
        (await new PublishPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new PublishPolicyVersionRequest(d1.Data, 1), CancellationToken.None)).Success.Should().BeTrue();

        // Advance clock to today+5 so d1 is now active (no longer upcoming), then try to publish d2 with EffectiveFrom == today+5
        clock.CurrentDate = today.AddDays(5);
        var d2 = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(today.AddDays(5), fineDailyRate: 7000m), CancellationToken.None);
        var pub2 = await new PublishPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new PublishPolicyVersionRequest(d2.Data, 1), CancellationToken.None);

        pub2.Success.Should().BeFalse();
    }

    [Fact]
    public async Task D2_Librarian_Should_Not_See_Draft_In_List_Or_Detail()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var clock = new FakeClock(new DateOnly(2026, 12, 13));
        var draftRes = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(new DateOnly(2026, 12, 25), fineDailyRate: 6500m), CancellationToken.None);

        var queryHandler = new GetPolicyVersionsHandler(db, clock);
        var listRes = await queryHandler.Handle(new GetPolicyVersionsRequest(IncludeDrafts: false), CancellationToken.None);
        var detailRes = await queryHandler.Handle(new GetPolicyVersionByIdRequest(draftRes.Data, IncludeDrafts: false), CancellationToken.None);

        listRes.Data.Should().BeEmpty();
        detailRes.Success.Should().BeFalse();
        detailRes.Error.Should().Contain("Không tìm thấy phiên bản quy định");
    }

    [Fact]
    public async Task D3_Update_And_Cancel_Should_Fail_When_EffectiveFrom_Is_Today_Even_If_Status_Is_Scheduled()
    {
        using var db = TestDbContextFactory.CreatePolicyDbContext();
        var today = new DateOnly(2026, 12, 13);
        var clock = new FakeClock(today);
        await new SeedDefaultPolicyHandler(db, _cache, NullLogger<SeedDefaultPolicyHandler>.Instance)
            .Handle(new SeedDefaultPolicyCommand(), CancellationToken.None);

        var d1 = await new CreatePolicyDraftHandler(db)
            .Handle(ValidDraftRequest(today.AddDays(4), fineDailyRate: 6500m), CancellationToken.None);
        await new PublishPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new PublishPolicyVersionRequest(d1.Data, 1), CancellationToken.None);

        // Simulate effective date reached (Status is still Scheduled)
        clock.CurrentDate = today.AddDays(4);

        var updateRes = await new UpdatePolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new UpdatePolicyVersionRequest(d1.Data, 1, today.AddDays(10), "Sửa", 5, 3, 7, 14, 3, 48, 72, 7000m, 1.5m, 7, 2, 5), CancellationToken.None);
        var cancelRes = await new CancelPolicyVersionHandler(db, _cache, clock, _mediator)
            .Handle(new CancelPolicyVersionRequest(d1.Data, 1, "Hủy"), CancellationToken.None);

        updateRes.Success.Should().BeFalse();
        cancelRes.Success.Should().BeFalse();
    }
}
