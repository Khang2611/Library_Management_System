using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Notifications.Features.EventHandlers;

/// <summary>
/// Tạo thông báo trong ứng dụng khi yêu cầu đặt mượn sắp hết hạn giữ sách.
/// </summary>
public class ReservationExpiringSoonNotifHandler : INotificationHandler<ReservationExpiringSoonEvent>
{
    private readonly NotificationsDbContext _db;
    private readonly ISender _sender;

    public ReservationExpiringSoonNotifHandler(NotificationsDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task Handle(ReservationExpiringSoonEvent notification, CancellationToken ct)
    {
        var bookTitle = "Sách đặt mượn";
        if (notification.BookCopyId.HasValue)
        {
            var copies = await _sender.Send(new GetCopyInfosQuery([notification.BookCopyId.Value]), ct);
            if (copies.TryGetValue(notification.BookCopyId.Value, out var copy))
            {
                bookTitle = copy.BookTitle;
            }
        }

        var deadlineStr = notification.ExpiresAt.AddHours(7).ToString("HH:mm dd/MM/yyyy");
        var cutoff = DateTime.UtcNow.AddHours(-24);

        var alreadyNotified = await _db.Notifications.AnyAsync(n =>
            n.AccountId == notification.AccountId &&
            n.NotificationType == NotificationType.Reserve &&
            n.Title == "Yêu cầu đặt mượn sắp hết hạn" &&
            n.Content.Contains(deadlineStr) &&
            n.CreatedAt >= cutoff, ct);

        if (alreadyNotified) return;

        _db.Notifications.Add(new Notification
        {
            AccountId = notification.AccountId,
            Title = "Yêu cầu đặt mượn sắp hết hạn",
            Content = $"Sách \"{bookTitle}\" bạn đặt mượn sắp hết hạn giữ tại quầy vào lúc {deadlineStr}. Vui lòng đến thư viện nhận sách trước thời điểm này.",
            NotificationType = NotificationType.Reserve,
            CreatedAt = DateTime.UtcNow,
            IsRead = false
        });

        await _db.SaveChangesAsync(ct);
    }
}

