using FluentAssertions;
using Library.Modules.Core.Billing.Contracts;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Catalog.Data;
using Library.Modules.Core.Catalog.Features.AddBook;
using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Circulation.Features.PreOrders;
using Library.Modules.Core.Circulation.Features.ReleaseCopy;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Shared.Events;
using Library.UnitTests.TestHelpers;
using MediatR;
using NSubstitute;

namespace Library.UnitTests.Circulation;

public class PreOrderHandlerTests
{
    private readonly ISender _sender = Substitute.For<ISender>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    public PreOrderHandlerTests()
    {
        PolicyTestHelper.MockDefaultPolicy(_sender);
        PolicyTestHelper.MockDefaultPolicy(_mediator);
    }

    private void SetupEligibleAccount(int accountId)
    {
        _sender.Send(Arg.Is<GetAccountSummaryQuery>(q => q.AccountId == accountId), Arg.Any<CancellationToken>())
            .Returns(new AccountSummary(accountId, $"Reader {accountId}", true, $"reader{accountId}", "Active"));
        _sender.Send(Arg.Is<CheckCirculationFineRestrictionQuery>(q => q.AccountId == accountId), Arg.Any<CancellationToken>())
            .Returns(new CirculationFineRestrictionResult(false));
    }

    [Fact]
    public async Task CreateEvent_Should_Publish_Event_With_Multiple_Books()
    {
        using var db = TestDbContextFactory.CreateCirculationDbContext();
        _sender.Send(Arg.Any<GetBookInfosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, BookInfo>
            {
                [10] = new BookInfo(10, "Book A", true),
                [20] = new BookInfo(20, "Book B", true),
            });

        var handler = new CreateBookLaunchEventHandler(db, _sender, _mediator, new CreateBookLaunchEventValidator());
        var req = new CreateBookLaunchEventRequest(
            "Sách mới tháng 12",
            "Sự kiện ra mắt",
            null,
            null,
            new DateOnly(2026, 12, 20),
            PublishNow: true,
            CreatedBy: 1,
            Books: [new EventBookInput(10, 5), new EventBookInput(20, 3)]);

        var res = await handler.Handle(req, CancellationToken.None);

        res.Success.Should().BeTrue();
        db.BookLaunchEvents.Should().ContainSingle(e => e.Status == BookLaunchEventStatus.Published);
        db.BookLaunchEventBooks.Should().HaveCount(2);
        await _mediator.Received(1).Publish(Arg.Any<BookLaunchEventPublishedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreatePreOrder_Should_Fail_When_Fine_Restricted()
    {
        using var db = TestDbContextFactory.CreateCirculationDbContext();
        _sender.Send(Arg.Is<GetAccountSummaryQuery>(q => q.AccountId == 1), Arg.Any<CancellationToken>())
            .Returns(new AccountSummary(1, "Reader 1", true, "reader1", "Active"));
        _sender.Send(Arg.Is<CheckCirculationFineRestrictionQuery>(q => q.AccountId == 1), Arg.Any<CancellationToken>())
            .Returns(new CirculationFineRestrictionResult(true, "Chức năng mượn sách và đặt mượn tạm thời bị khóa."));

        var handler = new CreatePreOrderHandler(db, _sender, _mediator);
        var res = await handler.Handle(new CreatePreOrderRequest(1, 1, 10), CancellationToken.None);

        res.Success.Should().BeFalse();
        res.Error.Should().Contain("tạm thời bị khóa");
    }

    [Fact]
    public async Task CreatePreOrder_Should_Enforce_One_Per_Book_And_Max_Three_Books()
    {
        using var db = TestDbContextFactory.CreateCirculationDbContext();
        SetupEligibleAccount(1);

        var ev = new BookLaunchEvent
        {
            Title = "Event 1",
            Status = BookLaunchEventStatus.Published,
            CreatedBy = 99,
            Books =
            [
                new BookLaunchEventBook { BookId = 1, MaxPreOrders = 5 },
                new BookLaunchEventBook { BookId = 2, MaxPreOrders = 5 },
                new BookLaunchEventBook { BookId = 3, MaxPreOrders = 5 },
                new BookLaunchEventBook { BookId = 4, MaxPreOrders = 5 },
            ]
        };
        db.BookLaunchEvents.Add(ev);
        await db.SaveChangesAsync();

        var handler = new CreatePreOrderHandler(db, _sender, _mediator);

        (await handler.Handle(new CreatePreOrderRequest(1, ev.Id, 1), CancellationToken.None)).Success.Should().BeTrue();
        // Trùng đầu sách 1
        var dup = await handler.Handle(new CreatePreOrderRequest(1, ev.Id, 1), CancellationToken.None);
        dup.Success.Should().BeFalse();
        dup.Error.Should().Contain("tối đa 1 bản sao cho mỗi đầu sách");

        (await handler.Handle(new CreatePreOrderRequest(1, ev.Id, 2), CancellationToken.None)).Success.Should().BeTrue();
        (await handler.Handle(new CreatePreOrderRequest(1, ev.Id, 3), CancellationToken.None)).Success.Should().BeTrue();

        // Vượt giới hạn 3 cuốn
        var over = await handler.Handle(new CreatePreOrderRequest(1, ev.Id, 4), CancellationToken.None);
        over.Success.Should().BeFalse();
        over.Error.Should().Contain("tối đa 3 cuốn đặt trước");
    }

    [Fact]
    public async Task CreatePreOrder_Should_Fail_When_EventBook_Slots_Full()
    {
        using var db = TestDbContextFactory.CreateCirculationDbContext();
        SetupEligibleAccount(1);
        SetupEligibleAccount(2);

        var ev = new BookLaunchEvent
        {
            Title = "Limited Event",
            Status = BookLaunchEventStatus.Published,
            CreatedBy = 99,
            Books = [new BookLaunchEventBook { BookId = 10, MaxPreOrders = 1 }]
        };
        db.BookLaunchEvents.Add(ev);
        await db.SaveChangesAsync();

        var handler = new CreatePreOrderHandler(db, _sender, _mediator);
        (await handler.Handle(new CreatePreOrderRequest(1, ev.Id, 10), CancellationToken.None)).Success.Should().BeTrue();

        var second = await handler.Handle(new CreatePreOrderRequest(2, ev.Id, 10), CancellationToken.None);
        second.Success.Should().BeFalse();
        second.Error.Should().Contain("hết suất đặt trước");
    }

    [Fact]
    public async Task AssignCopyToNextWaiter_Should_Convert_Earliest_FIFO_PreOrder_To_Ready_Reservation()
    {
        using var db = TestDbContextFactory.CreateCirculationDbContext();
        var ev = new BookLaunchEvent
        {
            Title = "Arrival Event",
            Status = BookLaunchEventStatus.Published,
            CreatedBy = 99,
            Books = [new BookLaunchEventBook { BookId = 50, MaxPreOrders = 5, CurrentPreOrders = 2 }]
        };
        db.BookLaunchEvents.Add(ev);
        await db.SaveChangesAsync();

        var ebId = ev.Books.First().Id;
        var first = new PreOrder { EventBookId = ebId, EventId = ev.Id, BookId = 50, AccountId = 101, CreatedAt = DateTime.UtcNow.AddMinutes(-10), Status = PreOrderStatus.Waiting };
        var second = new PreOrder { EventBookId = ebId, EventId = ev.Id, BookId = 50, AccountId = 102, CreatedAt = DateTime.UtcNow.AddMinutes(-5), Status = PreOrderStatus.Waiting };
        db.PreOrders.AddRange(first, second);
        await db.SaveChangesAsync();

        var releaseHandler = new ReleaseCopyHandler(db, _mediator);
        var copyStatus = await releaseHandler.Handle(new AssignCopyToNextWaiterCommand(50, 999), CancellationToken.None);

        copyStatus.Should().Be(CopyStatus.Reserved);
        first.Status.Should().Be(PreOrderStatus.Converted);
        first.ReservationId.Should().NotBeNull();
        second.Status.Should().Be(PreOrderStatus.Waiting);

        var res = await db.Reservations.FindAsync(first.ReservationId);
        res.Should().NotBeNull();
        res!.AccountId.Should().Be(101);
        res.BookCopyId.Should().Be(999);
        res.Status.Should().Be(ReservationStatus.Ready);

        await _mediator.Received(1).Publish(Arg.Any<PreOrderConvertedEvent>(), Arg.Any<CancellationToken>());
        await _mediator.Received(1).Publish(Arg.Any<ReservationReadyEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelPreOrder_Should_Decrement_CurrentPreOrders()
    {
        using var db = TestDbContextFactory.CreateCirculationDbContext();
        var eb = new BookLaunchEventBook { EventId = 1, BookId = 10, MaxPreOrders = 5, CurrentPreOrders = 1 };
        db.BookLaunchEvents.Add(new BookLaunchEvent
        {
            Title = "Event",
            Status = BookLaunchEventStatus.Published,
            CreatedBy = 1,
            Books = [eb]
        });
        await db.SaveChangesAsync();

        var po = new PreOrder { EventBookId = eb.Id, EventId = eb.EventId, BookId = 10, AccountId = 5, Status = PreOrderStatus.Waiting };
        db.PreOrders.Add(po);
        await db.SaveChangesAsync();

        var handler = new CancelPreOrderHandler(db);
        var res = await handler.Handle(new CancelPreOrderRequest(po.Id, 5, false), CancellationToken.None);

        res.Success.Should().BeTrue();
        po.Status.Should().Be(PreOrderStatus.Cancelled);
        eb.CurrentPreOrders.Should().Be(0);
    }

    [Fact]
    public async Task UpdateEventSchedule_Should_Update_Dates_And_Publish_Notification_Event()
    {
        using var db = TestDbContextFactory.CreateCirculationDbContext();
        var ev = new BookLaunchEvent
        {
            Title = "Event Dời Lịch",
            Status = BookLaunchEventStatus.Published,
            ExpectedReleaseDate = new DateOnly(2026, 12, 20),
            CreatedBy = 1
        };
        db.BookLaunchEvents.Add(ev);
        await db.SaveChangesAsync();

        var newRelease = new DateOnly(2026, 12, 25);
        var handler = new UpdateBookLaunchEventScheduleHandler(db, _mediator, new UpdateBookLaunchEventScheduleValidator());
        var res = await handler.Handle(
            new UpdateBookLaunchEventScheduleRequest(ev.Id, null, null, newRelease, "Vận chuyển trễ"),
            CancellationToken.None);

        res.Success.Should().BeTrue();
        ev.ExpectedReleaseDate.Should().Be(newRelease);
        await _mediator.Received(1).Publish(
            Arg.Is<BookLaunchEventScheduleUpdatedEvent>(e =>
                e.EventId == ev.Id && e.ExpectedReleaseDate == newRelease && e.Note == "Vận chuyển trễ"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddBook_With_Inactive_InitialStatus_Should_Create_Inactive_Book()
    {
        using var db = TestDbContextFactory.CreateCatalogDbContext();
        var handler = new AddBookHandler(db, new AddBookValidator());
        var res = await handler.Handle(
            new AddBookRequest("Sách Event Mới", null, null, 2026, null, "vi", null, null, null, [], [], BookStatus.Inactive),
            CancellationToken.None);

        res.Success.Should().BeTrue();
        var book = await db.Books.FindAsync(res.Data);
        book.Should().NotBeNull();
        book!.Status.Should().Be(BookStatus.Inactive);
    }
}

