using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Shared.Events;
using Library.Modules.Core.Shared.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Notifications.Features.EmailHandlers;

/// <summary>
/// Xử lý gửi email nhắc nhở khi yêu cầu đặt mượn đã sẵn sàng (Ready) sắp hết hạn giữ tại quầy.
/// Có cơ chế chống spam để không gửi lặp mỗi 15 phút khi ReservationExpiryWorker chạy lại.
/// Gửi email nền qua IServiceScopeFactory (non-blocking).
/// </summary>
public sealed class ReservationExpiringSoonEmailHandler : INotificationHandler<ReservationExpiringSoonEvent>
{
    private readonly ISender _sender;
    private readonly NotificationsDbContext _db;
    private readonly IConfiguration _config;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReservationExpiringSoonEmailHandler> _logger;

    public ReservationExpiringSoonEmailHandler(
        ISender sender,
        NotificationsDbContext db,
        IConfiguration config,
        IServiceScopeFactory scopeFactory,
        ILogger<ReservationExpiringSoonEmailHandler> logger)
    {
        _sender = sender;
        _db = db;
        _config = config;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task Handle(ReservationExpiringSoonEvent notification, CancellationToken ct)
    {
        try
        {
            // 1. Chống spam: bỏ qua nếu đã gửi thông báo sắp hết hạn cho mốc ExpiresAt này trong 24h qua
            // (Chừa khoảng đệm 2 phút để không bị đụng bản ghi vừa được ReservationExpiringSoonNotifHandler tạo trong cùng đợt quét)
            var deadlineStr = notification.ExpiresAt.AddHours(7).ToString("HH:mm dd/MM/yyyy");
            var cutoff = DateTime.UtcNow.AddHours(-24);
            var recentThreshold = DateTime.UtcNow.AddMinutes(-2);

            var alreadySentPreviously = await _db.Notifications.AnyAsync(n =>
                n.AccountId == notification.AccountId &&
                n.NotificationType == NotificationType.Reserve &&
                n.Title == "Yêu cầu đặt mượn sắp hết hạn" &&
                n.Content.Contains(deadlineStr) &&
                n.CreatedAt >= cutoff &&
                n.CreatedAt < recentThreshold, ct);

            if (alreadySentPreviously)
            {
                _logger.LogInformation(
                    "Bỏ qua gửi email nhắc đặt mượn sắp hết hạn cho AccountId {AccountId} (đã thông báo mốc {Deadline})",
                    notification.AccountId, deadlineStr);
                return;
            }

            // 2. Lấy thông tin liên hệ độc giả
            var account = await _sender.Send(new GetAccountContactQuery(notification.AccountId), ct);
            if (account == null || string.IsNullOrWhiteSpace(account.Email))
            {
                _logger.LogWarning("Không tìm thấy thông tin tài khoản hoặc email cho AccountId {AccountId}", notification.AccountId);
                return;
            }

            // 3. Lấy tên sách từ bản sao nếu có
            var bookTitle = "Sách đặt mượn";
            if (notification.BookCopyId.HasValue)
            {
                var copies = await _sender.Send(new GetCopyInfosQuery(new[] { notification.BookCopyId.Value }), ct);
                if (copies.TryGetValue(notification.BookCopyId.Value, out var copy))
                {
                    bookTitle = copy.BookTitle;
                }
            }

            // 4. Soạn email nhắc nhở
            var appUrl = _config["FrontendUrl"] ?? _config["FRONTEND_URL"] ?? Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://libri.id.vn";
            var subject = $"[Libri] Nhắc nhở: Sách '{bookTitle}' sắp hết hạn giữ tại quầy";
            var html = EmailTemplates.ReservationExpiringSoon(
                readerName: account.FullName,
                bookTitle: bookTitle,
                expiresAt: notification.ExpiresAt,
                appUrl: appUrl);

            // 5. Gửi email bất đồng bộ nền (Non-blocking)
            var toEmail = account.Email;
            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                    await emailService.SendEmailAsync(toEmail, subject, html, CancellationToken.None);
                    _logger.LogInformation(
                        "Background: Đã gửi email nhắc đặt mượn sắp hết hạn tới {Email} (Sách: {Title}, Hạn: {Deadline})",
                        toEmail, bookTitle, deadlineStr);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Background: Lỗi khi gửi email nhắc đặt mượn sắp hết hạn tới {Email}", toEmail);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xảy ra trong ReservationExpiringSoonEmailHandler (AccountId: {AccountId}, ReservationId: {ReservationId})",
                notification.AccountId, notification.ReservationId);
        }
    }
}

