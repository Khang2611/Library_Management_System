using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Shared.Events;
using MediatR;

namespace Library.Modules.Core.Notifications.Features.EventHandlers;

/// <summary>
/// Gửi thông báo đến tất cả tài khoản Reader đang hoạt động khi Thủ thư/Admin công bố sự kiện đặt trước sách mới.
/// </summary>
public class BookLaunchEventPublishedNotifHandler : INotificationHandler<BookLaunchEventPublishedEvent>
{
    private readonly NotificationsDbContext _db;
    private readonly ISender _sender;

    public BookLaunchEventPublishedNotifHandler(NotificationsDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task Handle(BookLaunchEventPublishedEvent notification, CancellationToken ct)
    {
        var readerIds = await _sender.Send(new GetActiveReaderIdsQuery(), ct);
        if (readerIds.Count == 0) return;

        var books = await _sender.Send(new GetBookInfosQuery(notification.BookIds), ct);
        var bookNames = notification.BookIds
            .Select(id => books.TryGetValue(id, out var info) ? info.Title : null)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Take(3)
            .ToList();

        var bookSummary = bookNames.Count > 0
            ? string.Join(", ", bookNames) + (notification.BookIds.Count > 3 ? $" và {notification.BookIds.Count - 3} cuốn khác" : "")
            : $"{notification.BookIds.Count} đầu sách mới";

        var releaseInfo = notification.ExpectedReleaseDate.HasValue
            ? $" Dự kiến có sách tại quầy: {notification.ExpectedReleaseDate.Value:dd/MM/yyyy}."
            : "";

        var now = DateTime.UtcNow;
        var title = $"Sự kiện đặt trước sách mới: {notification.Title}";
        var content = $"Thư viện vừa mở đăng ký đặt trước cho: {bookSummary}.{releaseInfo} Hãy chọn cuốn sách bạn quan tâm để đăng ký đặt trước theo thứ tự FIFO.";

        var items = readerIds.Select(readerId => new Notification
        {
            AccountId = readerId,
            Title = title,
            Content = content,
            NotificationType = NotificationType.System,
            CreatedAt = now,
            IsRead = false
        }).ToList();

        _db.Notifications.AddRange(items);
        await _db.SaveChangesAsync(ct);
    }
}

