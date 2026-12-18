using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Notifications.Features.EventHandlers;

/// <summary>
/// Tạo thông báo trong ứng dụng khi sách mượn sắp đến hạn trả.
/// </summary>
public class LoanDueSoonNotifHandler : INotificationHandler<LoanDueSoonEvent>
{
    private readonly NotificationsDbContext _db;
    private readonly ISender _sender;

    public LoanDueSoonNotifHandler(NotificationsDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task Handle(LoanDueSoonEvent notification, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddHours(-24);

        var copies = await _sender.Send(new GetCopyInfosQuery([notification.BookCopyId]), ct);
        var bookTitle = copies.TryGetValue(notification.BookCopyId, out var copy) ? copy.BookTitle : "Sách mượn";

        var daysText = notification.DaysUntilDue <= 0
            ? "hôm nay"
            : $"còn {notification.DaysUntilDue} ngày";

        var alreadyNotified = await _db.Notifications.AnyAsync(n =>
            n.AccountId == notification.AccountId &&
            n.NotificationType == NotificationType.Borrow &&
            n.Title == "Sách sắp đến hạn trả" &&
            n.Content.Contains(bookTitle) &&
            n.Content.Contains(daysText) &&
            n.CreatedAt >= cutoff, ct);

        if (alreadyNotified) return;

        _db.Notifications.Add(new Notification
        {
            AccountId = notification.AccountId,
            Title = "Sách sắp đến hạn trả",
            Content = $"Cuốn \"{bookTitle}\" sắp đến hạn trả vào ngày {notification.DueDate:dd/MM/yyyy} ({daysText}). Vui lòng trả hoặc gia hạn đúng hạn.",
            NotificationType = NotificationType.Borrow,
            CreatedAt = DateTime.UtcNow,
            IsRead = false
        });

        await _db.SaveChangesAsync(ct);
    }
}

