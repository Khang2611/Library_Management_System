using Library.Modules.Core.Billing.Contracts;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using Library.Modules.Core.Shared.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.PreOrders;

public record CreatePreOrderRequest(int AccountId, long EventId, int BookId)
    : IRequest<ApiResponse<long>>, ITransactionalCommand;

public sealed class CreatePreOrderHandler : IRequestHandler<CreatePreOrderRequest, ApiResponse<long>>
{
    public const int MaxActivePreOrdersPerReader = 3;

    private readonly CirculationDbContext _db;
    private readonly ISender _sender;
    private readonly IMediator _mediator;

    public CreatePreOrderHandler(CirculationDbContext db, ISender sender, IMediator mediator)
    {
        _db = db;
        _sender = sender;
        _mediator = mediator;
    }

    public async Task<ApiResponse<long>> Handle(CreatePreOrderRequest request, CancellationToken ct)
    {
        if (request.EventId <= 0 || request.BookId <= 0)
            return ApiResponse<long>.Fail("Thông tin sự kiện hoặc đầu sách không hợp lệ.");

        // 1. Kiểm tra trạng thái tài khoản
        var account = await _sender.Send(new GetAccountSummaryQuery(request.AccountId), ct);
        if (account is null)
            return ApiResponse<long>.Fail("Tài khoản không tồn tại.");

        if (!account.IsActive || account.Status == "Locked" || account.Status == "Inactive")
            return ApiResponse<long>.Fail("Tài khoản bị khóa hoặc không hoạt động, không thể đặt trước sách.");

        // 2. Kiểm tra sách quá hạn trả
        var today = VietnamTime.Today();
        var hasOverdue = await _db.LoanSlipDetails.AnyAsync(d =>
            d.LoanSlip.AccountId == request.AccountId &&
            d.Status == LoanDetailStatus.Borrowing &&
            (d.DueDate != null ? d.DueDate < today : d.LoanSlip.DueDate < today), ct);

        if (hasOverdue)
            return ApiResponse<long>.Fail("Bạn đang có sách quá hạn trả. Chức năng đặt trước tạm thời bị khóa cho đến khi hoàn trả sách quá hạn.");

        // 3. Kiểm tra khoản phạt quá hạn thanh toán
        var fineRestriction = await _sender.Send(new CheckCirculationFineRestrictionQuery(request.AccountId), ct);
        if (fineRestriction.IsRestricted)
            return ApiResponse<long>.Fail(fineRestriction.Reason ?? "Tài khoản của bạn đang bị khóa chức năng đặt trước do có khoản phạt quá hạn thanh toán.");

        // 4. Kiểm tra sự kiện và đầu sách trong sự kiện
        var ev = await _db.BookLaunchEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == request.EventId, ct);

        if (ev is null)
            return ApiResponse<long>.Fail("Sự kiện đặt trước không tồn tại.");

        if (ev.Status != BookLaunchEventStatus.Published)
            return ApiResponse<long>.Fail("Sự kiện đặt trước hiện không mở đăng ký.");

        var now = DateTime.UtcNow;
        if (ev.StartAt.HasValue && now < ev.StartAt.Value)
            return ApiResponse<long>.Fail("Sự kiện đặt trước chưa bắt đầu.");
        if (ev.EndAt.HasValue && now > ev.EndAt.Value)
            return ApiResponse<long>.Fail("Sự kiện đặt trước đã kết thúc.");

        var eventBook = await _db.BookLaunchEventBooks
            .FirstOrDefaultAsync(eb => eb.EventId == request.EventId && eb.BookId == request.BookId, ct);

        if (eventBook is null)
            return ApiResponse<long>.Fail("Đầu sách này không nằm trong sự kiện đặt trước đã chọn.");

        // 5. Ràng buộc 1 bản sao / 1 đầu sách cho mỗi độc giả
        var alreadyPreOrderedBook = await _db.PreOrders.AnyAsync(p =>
            p.AccountId == request.AccountId &&
            p.BookId == request.BookId &&
            p.Status == PreOrderStatus.Waiting, ct);

        if (alreadyPreOrderedBook)
            return ApiResponse<long>.Fail("Bạn đã đăng ký đặt trước cho đầu sách này rồi (tối đa 1 bản sao cho mỗi đầu sách).");

        // 6. Ràng buộc tối đa 3 cuốn đặt trước đang chờ mỗi độc giả
        var activePreOrdersCount = await _db.PreOrders.CountAsync(p =>
            p.AccountId == request.AccountId &&
            p.Status == PreOrderStatus.Waiting, ct);

        if (activePreOrdersCount >= MaxActivePreOrdersPerReader)
            return ApiResponse<long>.Fail(
                $"Bạn đã đạt giới hạn tối đa {MaxActivePreOrdersPerReader} cuốn đặt trước đang chờ. Vui lòng chờ nhận sách hoặc hủy bớt yêu cầu trước khi đặt thêm.");

        // 7. Giữ suất theo giới hạn MaxPreOrders (cập nhật nguyên tử trên DB quan hệ)
        if (_db.Database.IsRelational())
        {
            var affected = await _db.BookLaunchEventBooks
                .Where(eb => eb.Id == eventBook.Id && eb.CurrentPreOrders < eb.MaxPreOrders)
                .ExecuteUpdateAsync(s => s.SetProperty(eb => eb.CurrentPreOrders, eb => eb.CurrentPreOrders + 1), ct);

            if (affected == 0)
                return ApiResponse<long>.Fail("Đầu sách này trong sự kiện đã hết suất đặt trước.");
        }
        else
        {
            if (eventBook.CurrentPreOrders >= eventBook.MaxPreOrders)
                return ApiResponse<long>.Fail("Đầu sách này trong sự kiện đã hết suất đặt trước.");
            eventBook.CurrentPreOrders += 1;
        }

        // 8. Tạo bản ghi PreOrder FIFO
        var preOrder = new PreOrder
        {
            EventBookId = eventBook.Id,
            EventId = ev.Id,
            BookId = request.BookId,
            AccountId = request.AccountId,
            CreatedAt = now,
            Status = PreOrderStatus.Waiting
        };

        _db.PreOrders.Add(preOrder);
        await _db.SaveChangesAsync(ct);

        var queuePosition = await _db.PreOrders.CountAsync(p =>
            p.EventBookId == eventBook.Id &&
            p.Status == PreOrderStatus.Waiting &&
            (p.CreatedAt < preOrder.CreatedAt || (p.CreatedAt == preOrder.CreatedAt && p.Id <= preOrder.Id)), ct);

        await _mediator.Publish(new PreOrderCreatedEvent(
            preOrder.Id,
            ev.Id,
            request.AccountId,
            request.BookId,
            queuePosition,
            ev.ExpectedReleaseDate), ct);

        return ApiResponse<long>.Ok(preOrder.Id);
    }
}

public record CancelPreOrderRequest(long PreOrderId, int AccountId, bool IsStaff)
    : IRequest<ApiResponse<bool>>, ITransactionalCommand;

public sealed class CancelPreOrderHandler : IRequestHandler<CancelPreOrderRequest, ApiResponse<bool>>
{
    private readonly CirculationDbContext _db;

    public CancelPreOrderHandler(CirculationDbContext db) => _db = db;

    public async Task<ApiResponse<bool>> Handle(CancelPreOrderRequest request, CancellationToken ct)
    {
        var preOrder = await _db.PreOrders.FirstOrDefaultAsync(p => p.Id == request.PreOrderId, ct);
        if (preOrder is null)
            return ApiResponse<bool>.Fail("Yêu cầu đặt trước không tồn tại.");

        if (preOrder.AccountId != request.AccountId && !request.IsStaff)
            return ApiResponse<bool>.Fail("Bạn không có quyền hủy yêu cầu đặt trước này.");

        if (preOrder.Status != PreOrderStatus.Waiting)
            return ApiResponse<bool>.Fail("Chỉ có thể hủy yêu cầu đặt trước đang ở trạng thái chờ.");

        preOrder.Status = PreOrderStatus.Cancelled;
        preOrder.CancelledAt = DateTime.UtcNow;

        if (_db.Database.IsRelational())
        {
            await _db.BookLaunchEventBooks
                .Where(eb => eb.Id == preOrder.EventBookId && eb.CurrentPreOrders > 0)
                .ExecuteUpdateAsync(s => s.SetProperty(eb => eb.CurrentPreOrders, eb => eb.CurrentPreOrders - 1), ct);
        }
        else
        {
            var eb = await _db.BookLaunchEventBooks.FirstOrDefaultAsync(x => x.Id == preOrder.EventBookId, ct);
            if (eb is not null && eb.CurrentPreOrders > 0)
                eb.CurrentPreOrders -= 1;
        }

        await _db.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true);
    }
}

public record MyPreOrderDto(
    long Id,
    long EventId,
    string EventTitle,
    DateOnly? ExpectedReleaseDate,
    int BookId,
    string BookTitle,
    string? CoverImageUrl,
    string Authors,
    int? QueuePosition,
    string Status,
    DateTime CreatedAt,
    DateTime? ConvertedAt,
    long? ReservationId
);

public record GetMyPreOrdersQuery(int AccountId) : IRequest<ApiResponse<List<MyPreOrderDto>>>;

public sealed class GetMyPreOrdersHandler : IRequestHandler<GetMyPreOrdersQuery, ApiResponse<List<MyPreOrderDto>>>
{
    private readonly CirculationDbContext _db;
    private readonly ISender _sender;

    public GetMyPreOrdersHandler(CirculationDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task<ApiResponse<List<MyPreOrderDto>>> Handle(GetMyPreOrdersQuery request, CancellationToken ct)
    {
        var items = await _db.PreOrders
            .AsNoTracking()
            .Where(p => p.AccountId == request.AccountId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);

        if (items.Count == 0)
            return ApiResponse<List<MyPreOrderDto>>.Ok([]);

        var eventIds = items.Select(p => p.EventId).Distinct().ToList();
        var bookIds = items.Select(p => p.BookId).Distinct().ToList();

        var events = await _db.BookLaunchEvents
            .AsNoTracking()
            .Where(e => eventIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, ct);

        var books = await _sender.Send(new GetBookCatalogSummariesQuery(bookIds), ct);

        var result = new List<MyPreOrderDto>(items.Count);
        foreach (var p in items)
        {
            int? queuePos = null;
            if (p.Status == PreOrderStatus.Waiting)
            {
                queuePos = await _db.PreOrders.CountAsync(x =>
                    x.EventBookId == p.EventBookId &&
                    x.Status == PreOrderStatus.Waiting &&
                    (x.CreatedAt < p.CreatedAt || (x.CreatedAt == p.CreatedAt && x.Id <= p.Id)), ct);
            }

            events.TryGetValue(p.EventId, out var ev);
            books.TryGetValue(p.BookId, out var book);

            result.Add(new MyPreOrderDto(
                p.Id,
                p.EventId,
                ev?.Title ?? $"Sự kiện #{p.EventId}",
                ev?.ExpectedReleaseDate,
                p.BookId,
                book?.Title ?? $"Sách #{p.BookId}",
                book?.CoverImageUrl,
                book?.Authors ?? "Chưa rõ tác giả",
                queuePos,
                p.Status.ToString(),
                p.CreatedAt,
                p.ConvertedAt,
                p.ReservationId));
        }

        return ApiResponse<List<MyPreOrderDto>>.Ok(result);
    }
}

public sealed class ProcessPreOrderRemindersHandler : IRequestHandler<ProcessPreOrderRemindersCommand, int>
{
    private readonly CirculationDbContext _circulationDb;
    private readonly NotificationsDbContext _notificationsDb;
    private readonly ISender _sender;

    public ProcessPreOrderRemindersHandler(
        CirculationDbContext circulationDb,
        NotificationsDbContext notificationsDb,
        ISender sender)
    {
        _circulationDb = circulationDb;
        _notificationsDb = notificationsDb;
        _sender = sender;
    }

    public async Task<int> Handle(ProcessPreOrderRemindersCommand request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var count = 0;

        // 1. Tự động đóng các sự kiện đã hết hạn đăng ký
        var expiredEvents = await _circulationDb.BookLaunchEvents
            .Where(e => e.Status == BookLaunchEventStatus.Published && e.EndAt != null && e.EndAt < now)
            .ToListAsync(ct);

        if (expiredEvents.Count > 0)
        {
            foreach (var ev in expiredEvents)
            {
                ev.Status = BookLaunchEventStatus.Closed;
            }
            await _circulationDb.SaveChangesAsync(ct);
            count += expiredEvents.Count;
        }

        // 2. Nhắc nhở độc giả sắp hết hạn nhận sách (trong vòng 12h tới) đối với các suất đặt trước đã chuyển sang Ready
        var reminderWindow = now.AddHours(12);
        var convertedPreOrders = await _circulationDb.PreOrders
            .AsNoTracking()
            .Where(p => p.Status == PreOrderStatus.Converted && p.ReservationId != null)
            .ToListAsync(ct);

        if (convertedPreOrders.Count == 0)
            return count;

        var resIds = convertedPreOrders.Select(p => p.ReservationId!.Value).Distinct().ToList();
        var soonExpiringReservations = await _circulationDb.Reservations
            .AsNoTracking()
            .Where(r => resIds.Contains(r.Id)
                        && r.Status == ReservationStatus.Ready
                        && r.ExpiresAt != null
                        && r.ExpiresAt > now
                        && r.ExpiresAt <= reminderWindow)
            .ToListAsync(ct);

        if (soonExpiringReservations.Count == 0)
            return count;

        var bookIds = soonExpiringReservations.Select(r => r.BookId).Distinct().ToList();
        var books = await _sender.Send(new GetBookInfosQuery(bookIds), ct);

        foreach (var res in soonExpiringReservations)
        {
            var bookTitle = books.TryGetValue(res.BookId, out var b) ? b.Title : $"Sách #{res.BookId}";
            var notifTitle = $"Nhắc nhở nhận sách đặt trước: {bookTitle}";

            var alreadySent = await _notificationsDb.Notifications.AnyAsync(n =>
                n.AccountId == res.AccountId &&
                n.Title == notifTitle &&
                n.CreatedAt >= res.ReservedAt, ct);

            if (alreadySent) continue;

            var deadline = res.ExpiresAt!.Value.AddHours(7).ToString("HH:mm dd/MM/yyyy");
            _notificationsDb.Notifications.Add(new Notification
            {
                AccountId = res.AccountId,
                Title = notifTitle,
                Content = $"Sách \"{bookTitle}\" bạn đặt trước sắp hết hạn giữ tại quầy vào lúc {deadline}. Vui lòng đến nhận sách trước thời hạn trên.",
                NotificationType = NotificationType.Reserve,
                CreatedAt = now,
                IsRead = false
            });
            count++;
        }

        if (_notificationsDb.ChangeTracker.HasChanges())
        {
            await _notificationsDb.SaveChangesAsync(ct);
        }

        return count;
    }
}

