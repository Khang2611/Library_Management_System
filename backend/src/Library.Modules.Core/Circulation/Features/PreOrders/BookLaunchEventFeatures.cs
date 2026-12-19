using FluentValidation;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using Library.Modules.Core.Shared.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.PreOrders;

public record EventBookInput(int BookId, int MaxPreOrders);

public record CreateBookLaunchEventRequest(
    string Title,
    string? Description,
    DateTime? StartAt,
    DateTime? EndAt,
    DateOnly? ExpectedReleaseDate,
    bool PublishNow,
    int CreatedBy,
    List<EventBookInput> Books
) : IRequest<ApiResponse<long>>, ITransactionalCommand;

public sealed class CreateBookLaunchEventValidator : AbstractValidator<CreateBookLaunchEventRequest>
{
    public CreateBookLaunchEventValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Tiêu đề sự kiện không được để trống.")
            .MaximumLength(200).WithMessage("Tiêu đề sự kiện tối đa 200 ký tự.");

        RuleFor(x => x.Description)
            .MaximumLength(2000).WithMessage("Mô tả sự kiện tối đa 2000 ký tự.");

        RuleFor(x => x.Books)
            .NotEmpty().WithMessage("Sự kiện phải có ít nhất 1 đầu sách.");

        RuleForEach(x => x.Books).ChildRules(b =>
        {
            b.RuleFor(x => x.BookId).GreaterThan(0).WithMessage("Mã sách không hợp lệ.");
            b.RuleFor(x => x.MaxPreOrders).GreaterThan(0).WithMessage("Số lượng đặt trước tối đa phải lớn hơn 0.");
        });

        RuleFor(x => x)
            .Must(x => !x.StartAt.HasValue || !x.EndAt.HasValue || x.EndAt.Value > x.StartAt.Value)
            .WithMessage("Thời gian kết thúc sự kiện phải sau thời gian bắt đầu.");
    }
}

public sealed class CreateBookLaunchEventHandler : IRequestHandler<CreateBookLaunchEventRequest, ApiResponse<long>>
{
    private readonly CirculationDbContext _db;
    private readonly ISender _sender;
    private readonly IMediator _mediator;
    private readonly IValidator<CreateBookLaunchEventRequest> _validator;

    public CreateBookLaunchEventHandler(
        CirculationDbContext db,
        ISender sender,
        IMediator mediator,
        IValidator<CreateBookLaunchEventRequest> validator)
    {
        _db = db;
        _sender = sender;
        _mediator = mediator;
        _validator = validator;
    }

    public async Task<ApiResponse<long>> Handle(CreateBookLaunchEventRequest request, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return ApiResponse<long>.Fail(string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));

        var distinctBookIds = request.Books.Select(b => b.BookId).Distinct().ToList();
        if (distinctBookIds.Count != request.Books.Count)
            return ApiResponse<long>.Fail("Danh sách đầu sách trong sự kiện không được trùng lặp.");

        var bookInfos = await _sender.Send(new GetBookInfosQuery(distinctBookIds), ct);
        var missingIds = distinctBookIds.Where(id => !bookInfos.ContainsKey(id)).ToList();
        if (missingIds.Count > 0)
            return ApiResponse<long>.Fail($"Không tìm thấy đầu sách có Id: {string.Join(", ", missingIds)}.");

        var now = DateTime.UtcNow;
        var ev = new BookLaunchEvent
        {
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            StartAt = request.StartAt,
            EndAt = request.EndAt,
            ExpectedReleaseDate = request.ExpectedReleaseDate,
            Status = request.PublishNow ? BookLaunchEventStatus.Published : BookLaunchEventStatus.Draft,
            CreatedBy = request.CreatedBy,
            CreatedAt = now,
            PublishedAt = request.PublishNow ? now : null,
            Books = request.Books.Select(b => new BookLaunchEventBook
            {
                BookId = b.BookId,
                MaxPreOrders = b.MaxPreOrders,
                CurrentPreOrders = 0
            }).ToList()
        };

        _db.BookLaunchEvents.Add(ev);
        await _db.SaveChangesAsync(ct);

        if (request.PublishNow)
        {
            await _mediator.Publish(new BookLaunchEventPublishedEvent(
                ev.Id,
                ev.Title,
                ev.Description,
                ev.ExpectedReleaseDate,
                distinctBookIds), ct);
        }

        return ApiResponse<long>.Ok(ev.Id);
    }
}

public record PublishBookLaunchEventRequest(long EventId) : IRequest<ApiResponse<bool>>, ITransactionalCommand;

public sealed class PublishBookLaunchEventHandler : IRequestHandler<PublishBookLaunchEventRequest, ApiResponse<bool>>
{
    private readonly CirculationDbContext _db;
    private readonly IMediator _mediator;

    public PublishBookLaunchEventHandler(CirculationDbContext db, IMediator mediator)
    {
        _db = db;
        _mediator = mediator;
    }

    public async Task<ApiResponse<bool>> Handle(PublishBookLaunchEventRequest request, CancellationToken ct)
    {
        var ev = await _db.BookLaunchEvents
            .Include(e => e.Books)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, ct);

        if (ev is null)
            return ApiResponse<bool>.Fail($"Không tìm thấy sự kiện #{request.EventId}.");

        if (ev.Status != BookLaunchEventStatus.Draft)
            return ApiResponse<bool>.Fail("Chỉ có thể công bố sự kiện đang ở trạng thái Nháp (Draft).");

        if (ev.Books.Count == 0)
            return ApiResponse<bool>.Fail("Sự kiện chưa có đầu sách nào.");

        ev.Status = BookLaunchEventStatus.Published;
        ev.PublishedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _mediator.Publish(new BookLaunchEventPublishedEvent(
            ev.Id,
            ev.Title,
            ev.Description,
            ev.ExpectedReleaseDate,
            ev.Books.Select(b => b.BookId).ToList()), ct);

        return ApiResponse<bool>.Ok(true);
    }
}

public record CloseBookLaunchEventRequest(long EventId) : IRequest<ApiResponse<bool>>, ITransactionalCommand;

public sealed class CloseBookLaunchEventHandler : IRequestHandler<CloseBookLaunchEventRequest, ApiResponse<bool>>
{
    private readonly CirculationDbContext _db;

    public CloseBookLaunchEventHandler(CirculationDbContext db) => _db = db;

    public async Task<ApiResponse<bool>> Handle(CloseBookLaunchEventRequest request, CancellationToken ct)
    {
        var ev = await _db.BookLaunchEvents.FirstOrDefaultAsync(e => e.Id == request.EventId, ct);
        if (ev is null)
            return ApiResponse<bool>.Fail($"Không tìm thấy sự kiện #{request.EventId}.");

        if (ev.Status != BookLaunchEventStatus.Published && ev.Status != BookLaunchEventStatus.Draft)
            return ApiResponse<bool>.Fail("Sự kiện đã được đóng hoặc hủy trước đó.");

        ev.Status = BookLaunchEventStatus.Closed;
        await _db.SaveChangesAsync(ct);

        return ApiResponse<bool>.Ok(true);
    }
}

public record EventBookItemDto(
    long Id,
    int BookId,
    string BookTitle,
    string? CoverImageUrl,
    string Authors,
    short? PublishedYear,
    int MaxPreOrders,
    int CurrentPreOrders,
    int RemainingSlots,
    long? MyPreOrderId,
    int? MyQueuePosition,
    string? MyPreOrderStatus
);

public record BookLaunchEventDto(
    long Id,
    string Title,
    string? Description,
    DateTime? StartAt,
    DateTime? EndAt,
    DateOnly? ExpectedReleaseDate,
    string Status,
    DateTime CreatedAt,
    DateTime? PublishedAt,
    List<EventBookItemDto> Books
);

public record GetBookLaunchEventsQuery(bool IncludeAllStatuses, int? CurrentAccountId)
    : IRequest<ApiResponse<List<BookLaunchEventDto>>>;

public sealed class GetBookLaunchEventsHandler
    : IRequestHandler<GetBookLaunchEventsQuery, ApiResponse<List<BookLaunchEventDto>>>
{
    private readonly CirculationDbContext _db;
    private readonly ISender _sender;

    public GetBookLaunchEventsHandler(CirculationDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task<ApiResponse<List<BookLaunchEventDto>>> Handle(GetBookLaunchEventsQuery request, CancellationToken ct)
    {
        var query = _db.BookLaunchEvents
            .AsNoTracking()
            .Include(e => e.Books)
            .AsQueryable();

        if (!request.IncludeAllStatuses)
        {
            query = query.Where(e => e.Status == BookLaunchEventStatus.Published || e.Status == BookLaunchEventStatus.Closed);
        }

        var events = await query
            .OrderByDescending(e => e.PublishedAt ?? e.CreatedAt)
            .ToListAsync(ct);

        var allBookIds = events.SelectMany(e => e.Books.Select(b => b.BookId)).Distinct().ToList();
        var bookSummaries = await _sender.Send(new GetBookCatalogSummariesQuery(allBookIds), ct);

        Dictionary<long, PreOrder> myPreOrdersByEventBook = new();
        if (request.CurrentAccountId.HasValue && events.Count > 0)
        {
            var eventIds = events.Select(e => e.Id).ToList();
            var myPreOrders = await _db.PreOrders
                .AsNoTracking()
                .Where(p => p.AccountId == request.CurrentAccountId.Value
                            && eventIds.Contains(p.EventId)
                            && (p.Status == PreOrderStatus.Waiting || p.Status == PreOrderStatus.Converted))
                .ToListAsync(ct);

            myPreOrdersByEventBook = myPreOrders
                .GroupBy(p => p.EventBookId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedAt).First());
        }

        var result = events.Select(e => new BookLaunchEventDto(
            e.Id,
            e.Title,
            e.Description,
            e.StartAt,
            e.EndAt,
            e.ExpectedReleaseDate,
            e.Status.ToString(),
            e.CreatedAt,
            e.PublishedAt,
            e.Books.Select(b =>
            {
                bookSummaries.TryGetValue(b.BookId, out var summary);
                myPreOrdersByEventBook.TryGetValue(b.Id, out var myPo);
                return new EventBookItemDto(
                    b.Id,
                    b.BookId,
                    summary?.Title ?? $"Sách #{b.BookId}",
                    summary?.CoverImageUrl,
                    summary?.Authors ?? "Chưa rõ tác giả",
                    summary?.PublishedYear,
                    b.MaxPreOrders,
                    b.CurrentPreOrders,
                    Math.Max(0, b.MaxPreOrders - b.CurrentPreOrders),
                    myPo?.Id,
                    null,
                    myPo?.Status.ToString());
            }).ToList()
        )).ToList();

        return ApiResponse<List<BookLaunchEventDto>>.Ok(result);
    }
}

public record GetBookLaunchEventDetailQuery(long EventId, int? CurrentAccountId)
    : IRequest<ApiResponse<BookLaunchEventDto>>;

public sealed class GetBookLaunchEventDetailHandler
    : IRequestHandler<GetBookLaunchEventDetailQuery, ApiResponse<BookLaunchEventDto>>
{
    private readonly CirculationDbContext _db;
    private readonly ISender _sender;

    public GetBookLaunchEventDetailHandler(CirculationDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task<ApiResponse<BookLaunchEventDto>> Handle(GetBookLaunchEventDetailQuery request, CancellationToken ct)
    {
        var ev = await _db.BookLaunchEvents
            .AsNoTracking()
            .Include(e => e.Books)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, ct);

        if (ev is null)
            return ApiResponse<BookLaunchEventDto>.Fail($"Không tìm thấy sự kiện #{request.EventId}.");

        var bookIds = ev.Books.Select(b => b.BookId).Distinct().ToList();
        var bookSummaries = await _sender.Send(new GetBookCatalogSummariesQuery(bookIds), ct);

        Dictionary<long, (PreOrder PreOrder, int? QueuePosition)> myByEventBook = new();
        if (request.CurrentAccountId.HasValue)
        {
            var myPreOrders = await _db.PreOrders
                .AsNoTracking()
                .Where(p => p.AccountId == request.CurrentAccountId.Value
                            && p.EventId == ev.Id
                            && (p.Status == PreOrderStatus.Waiting || p.Status == PreOrderStatus.Converted))
                .ToListAsync(ct);

            foreach (var po in myPreOrders)
            {
                int? queuePos = null;
                if (po.Status == PreOrderStatus.Waiting)
                {
                    queuePos = await _db.PreOrders.CountAsync(p =>
                        p.EventBookId == po.EventBookId &&
                        p.Status == PreOrderStatus.Waiting &&
                        (p.CreatedAt < po.CreatedAt || (p.CreatedAt == po.CreatedAt && p.Id <= po.Id)), ct);
                }
                myByEventBook[po.EventBookId] = (po, queuePos);
            }
        }

        var dto = new BookLaunchEventDto(
            ev.Id,
            ev.Title,
            ev.Description,
            ev.StartAt,
            ev.EndAt,
            ev.ExpectedReleaseDate,
            ev.Status.ToString(),
            ev.CreatedAt,
            ev.PublishedAt,
            ev.Books.Select(b =>
            {
                bookSummaries.TryGetValue(b.BookId, out var summary);
                myByEventBook.TryGetValue(b.Id, out var myInfo);
                return new EventBookItemDto(
                    b.Id,
                    b.BookId,
                    summary?.Title ?? $"Sách #{b.BookId}",
                    summary?.CoverImageUrl,
                    summary?.Authors ?? "Chưa rõ tác giả",
                    summary?.PublishedYear,
                    b.MaxPreOrders,
                    b.CurrentPreOrders,
                    Math.Max(0, b.MaxPreOrders - b.CurrentPreOrders),
                    myInfo.PreOrder?.Id,
                    myInfo.QueuePosition,
                    myInfo.PreOrder?.Status.ToString());
            }).ToList());

        return ApiResponse<BookLaunchEventDto>.Ok(dto);
    }
}

public record EventPreOrderDto(
    long Id,
    long EventId,
    int BookId,
    string BookTitle,
    int AccountId,
    string ReaderName,
    int QueuePosition,
    string Status,
    DateTime CreatedAt,
    DateTime? ConvertedAt,
    long? ReservationId
);

public record GetEventPreOrdersQuery(long EventId) : IRequest<ApiResponse<List<EventPreOrderDto>>>;

public sealed class GetEventPreOrdersHandler
    : IRequestHandler<GetEventPreOrdersQuery, ApiResponse<List<EventPreOrderDto>>>
{
    private readonly CirculationDbContext _db;
    private readonly ISender _sender;

    public GetEventPreOrdersHandler(CirculationDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task<ApiResponse<List<EventPreOrderDto>>> Handle(GetEventPreOrdersQuery request, CancellationToken ct)
    {
        var exists = await _db.BookLaunchEvents.AnyAsync(e => e.Id == request.EventId, ct);
        if (!exists)
            return ApiResponse<List<EventPreOrderDto>>.Fail($"Không tìm thấy sự kiện #{request.EventId}.");

        var preOrders = await _db.PreOrders
            .AsNoTracking()
            .Where(p => p.EventId == request.EventId)
            .OrderBy(p => p.BookId)
            .ThenBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);

        var bookIds = preOrders.Select(p => p.BookId).Distinct().ToList();
        var accountIds = preOrders.Select(p => p.AccountId).Distinct().ToList();

        var books = await _sender.Send(new GetBookInfosQuery(bookIds), ct);
        var accounts = await _sender.Send(new GetAccountNamesQuery(accountIds), ct);

        var waitingRankByBook = new Dictionary<int, int>();
        var items = preOrders.Select(p =>
        {
            var rank = 0;
            if (p.Status == PreOrderStatus.Waiting)
            {
                waitingRankByBook[p.BookId] = waitingRankByBook.GetValueOrDefault(p.BookId) + 1;
                rank = waitingRankByBook[p.BookId];
            }

            return new EventPreOrderDto(
                p.Id,
                p.EventId,
                p.BookId,
                books.TryGetValue(p.BookId, out var b) ? b.Title : $"Sách #{p.BookId}",
                p.AccountId,
                accounts.TryGetValue(p.AccountId, out var name) ? name : $"Độc giả #{p.AccountId}",
                rank,
                p.Status.ToString(),
                p.CreatedAt,
                p.ConvertedAt,
                p.ReservationId);
        }).ToList();

        return ApiResponse<List<EventPreOrderDto>>.Ok(items);
    }
}

public record UpdateBookLaunchEventScheduleRequest(
    long EventId,
    DateTime? StartAt,
    DateTime? EndAt,
    DateOnly? ExpectedReleaseDate,
    string? Note
) : IRequest<ApiResponse<bool>>, ITransactionalCommand;

public sealed class UpdateBookLaunchEventScheduleValidator : AbstractValidator<UpdateBookLaunchEventScheduleRequest>
{
    public UpdateBookLaunchEventScheduleValidator()
    {
        RuleFor(x => x.Note)
            .MaximumLength(500).WithMessage("Ghi chú tối đa 500 ký tự.");

        RuleFor(x => x)
            .Must(x => !x.StartAt.HasValue || !x.EndAt.HasValue || x.EndAt.Value > x.StartAt.Value)
            .WithMessage("Thời gian kết thúc sự kiện phải sau thời gian bắt đầu.");
    }
}

public sealed class UpdateBookLaunchEventScheduleHandler
    : IRequestHandler<UpdateBookLaunchEventScheduleRequest, ApiResponse<bool>>
{
    private readonly CirculationDbContext _db;
    private readonly IMediator _mediator;
    private readonly IValidator<UpdateBookLaunchEventScheduleRequest> _validator;

    public UpdateBookLaunchEventScheduleHandler(
        CirculationDbContext db,
        IMediator mediator,
        IValidator<UpdateBookLaunchEventScheduleRequest> validator)
    {
        _db = db;
        _mediator = mediator;
        _validator = validator;
    }

    public async Task<ApiResponse<bool>> Handle(UpdateBookLaunchEventScheduleRequest request, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return ApiResponse<bool>.Fail(string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));

        var ev = await _db.BookLaunchEvents.FirstOrDefaultAsync(e => e.Id == request.EventId, ct);
        if (ev is null)
            return ApiResponse<bool>.Fail($"Không tìm thấy sự kiện #{request.EventId}.");

        if (ev.Status == BookLaunchEventStatus.Closed || ev.Status == BookLaunchEventStatus.Cancelled)
            return ApiResponse<bool>.Fail("Không thể thay đổi thời gian của sự kiện đã đóng hoặc đã hủy.");

        ev.StartAt = request.StartAt;
        ev.EndAt = request.EndAt;
        ev.ExpectedReleaseDate = request.ExpectedReleaseDate;
        await _db.SaveChangesAsync(ct);

        if (ev.Status == BookLaunchEventStatus.Published)
        {
            await _mediator.Publish(new BookLaunchEventScheduleUpdatedEvent(
                ev.Id,
                ev.Title,
                ev.StartAt,
                ev.EndAt,
                ev.ExpectedReleaseDate,
                request.Note), ct);
        }

        return ApiResponse<bool>.Ok(true);
    }
}

public sealed class GetWaitingPreOrderAccountIdsHandler
    : IRequestHandler<GetWaitingPreOrderAccountIdsQuery, List<int>>
{
    private readonly CirculationDbContext _db;
    public GetWaitingPreOrderAccountIdsHandler(CirculationDbContext db) => _db = db;

    public async Task<List<int>> Handle(GetWaitingPreOrderAccountIdsQuery request, CancellationToken ct)
    {
        return await _db.PreOrders
            .AsNoTracking()
            .Where(p => p.EventId == request.EventId && p.Status == PreOrderStatus.Waiting)
            .Select(p => p.AccountId)
            .Distinct()
            .ToListAsync(ct);
    }
}

public sealed class GetActiveLoanCountHandler : IRequestHandler<GetActiveLoanCountQuery, int>
{
    private readonly CirculationDbContext _db;
    public GetActiveLoanCountHandler(CirculationDbContext db) => _db = db;

    public async Task<int> Handle(GetActiveLoanCountQuery request, CancellationToken ct)
    {
        return await _db.LoanSlipDetails
            .AsNoTracking()
            .CountAsync(d => d.LoanSlip.AccountId == request.AccountId && d.Status == LoanDetailStatus.Borrowing, ct);
    }
}

