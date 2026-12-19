using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Shared.Events;
using MediatR;

namespace Library.Modules.Core.Notifications.Features.EventHandlers;

public class PreOrderConvertedNotifHandler : INotificationHandler<PreOrderConvertedEvent>
{
    private readonly NotificationsDbContext _db;
    private readonly ISender _sender;

    public PreOrderConvertedNotifHandler(NotificationsDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task Handle(PreOrderConvertedEvent notification, CancellationToken ct)
    {
        var books = await _sender.Send(new GetBookInfosQuery([notification.BookId]), ct);
        var bookTitle = books.TryGetValue(notification.BookId, out var info) ? info.Title : $"Sách #{notification.BookId}";
        var deadline = notification.ExpiresAt.AddHours(7).ToString("HH:mm dd/MM/yyyy");
        var activeLoans = await _sender.Send(new GetActiveLoanCountQuery(notification.AccountId), ct);
        var limitNote = activeLoans >= 5
            ? $" Lưu ý: Bạn đang mượn {activeLoans}/5 cuốn, vui lòng hoàn trả bớt sách đang mượn tại quầy trước khi nhận sách mới trong vòng 48 giờ."
            : "";

        _db.Notifications.Add(new Notification
        {
            AccountId = notification.AccountId,
            Title = "Sách đặt trước đã về thư viện",
            Content = $"Cuốn \"{bookTitle}\" bạn đặt trước đã về kho và được giữ riêng cho bạn tại quầy đến {deadline}. Vui lòng đến nhận sách đúng hạn.{limitNote}",
            NotificationType = NotificationType.Reserve,
            CreatedAt = DateTime.UtcNow,
            IsRead = false
        });

        await _db.SaveChangesAsync(ct);
    }
}

