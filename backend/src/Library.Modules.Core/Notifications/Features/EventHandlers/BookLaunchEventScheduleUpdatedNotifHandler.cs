using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Shared.Events;
using MediatR;

namespace Library.Modules.Core.Notifications.Features.EventHandlers;

/// <summary>
/// Gửi thông báo tới các độc giả đang chờ đặt trước trong sự kiện khi Thủ thư/Admin cập nhật lịch hoặc ngày dự kiến sách về.
/// </summary>
public class BookLaunchEventScheduleUpdatedNotifHandler : INotificationHandler<BookLaunchEventScheduleUpdatedEvent>
{
    private readonly NotificationsDbContext _db;
    private readonly ISender _sender;

    public BookLaunchEventScheduleUpdatedNotifHandler(NotificationsDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task Handle(BookLaunchEventScheduleUpdatedEvent notification, CancellationToken ct)
    {
        var accountIds = await _sender.Send(new GetWaitingPreOrderAccountIdsQuery(notification.EventId), ct);
        if (accountIds.Count == 0) return;

        var releasePart = notification.ExpectedReleaseDate.HasValue
            ? $" Ngày dự kiến sách về kho mới: {notification.ExpectedReleaseDate.Value:dd/MM/yyyy}."
            : "";
        var endPart = notification.EndAt.HasValue
            ? $" Hạn kết thúc đăng ký: {notification.EndAt.Value.AddHours(7):HH:mm dd/MM/yyyy}."
            : "";
        var notePart = !string.IsNullOrWhiteSpace(notification.Note)
            ? $" Ghi chú: {notification.Note.Trim()}"
            : "";

        var now = DateTime.UtcNow;
        var title = $"Cập nhật lịch sự kiện đặt trước: {notification.Title}";
        var content = $"Sự kiện đặt trước \"{notification.Title}\" vừa có thay đổi về thời gian.{releasePart}{endPart}{notePart}";

        var items = accountIds.Select(accountId => new Notification
        {
            AccountId = accountId,
            Title = title,
            Content = content,
            NotificationType = NotificationType.Reserve,
            CreatedAt = now,
            IsRead = false
        }).ToList();

        _db.Notifications.AddRange(items);
        await _db.SaveChangesAsync(ct);
    }
}

