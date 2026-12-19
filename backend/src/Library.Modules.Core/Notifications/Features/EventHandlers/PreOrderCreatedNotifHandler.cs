using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Shared.Events;
using MediatR;

namespace Library.Modules.Core.Notifications.Features.EventHandlers;

public class PreOrderCreatedNotifHandler : INotificationHandler<PreOrderCreatedEvent>
{
    private readonly NotificationsDbContext _db;
    private readonly ISender _sender;

    public PreOrderCreatedNotifHandler(NotificationsDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task Handle(PreOrderCreatedEvent notification, CancellationToken ct)
    {
        var books = await _sender.Send(new GetBookInfosQuery([notification.BookId]), ct);
        var bookTitle = books.TryGetValue(notification.BookId, out var info) ? info.Title : $"Sách #{notification.BookId}";

        var releaseNote = notification.ExpectedReleaseDate.HasValue
            ? $" Ngày dự kiến về kho: {notification.ExpectedReleaseDate.Value:dd/MM/yyyy}."
            : "";

        _db.Notifications.Add(new Notification
        {
            AccountId = notification.AccountId,
            Title = "Đăng ký đặt trước sách mới thành công",
            Content = $"Bạn đã đăng ký đặt trước cuốn \"{bookTitle}\" (thứ tự FIFO #{notification.QueuePosition}).{releaseNote} Hệ thống sẽ thông báo ngay khi sách về quầy.",
            NotificationType = NotificationType.Reserve,
            CreatedAt = DateTime.UtcNow,
            IsRead = false
        });

        await _db.SaveChangesAsync(ct);
    }
}

