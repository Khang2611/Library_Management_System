using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Shared.Events;
using Library.Modules.Core.Shared.Services;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Notifications.Features.EmailHandlers;

/// <summary>
/// Xử lý gửi email thông báo khi yêu cầu đặt mượn hết hạn do bạn đọc chưa đến nhận sách đúng hạn.
/// Gửi nền (non-blocking) qua IServiceScopeFactory để không làm chậm worker xử lý hết hạn.
/// </summary>
public sealed class ReservationExpiredEmailHandler : INotificationHandler<ReservationExpiredEvent>
{
    private readonly ISender _sender;
    private readonly IConfiguration _config;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReservationExpiredEmailHandler> _logger;

    public ReservationExpiredEmailHandler(
        ISender sender,
        IConfiguration config,
        IServiceScopeFactory scopeFactory,
        ILogger<ReservationExpiredEmailHandler> logger)
    {
        _sender = sender;
        _config = config;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task Handle(ReservationExpiredEvent notification, CancellationToken ct)
    {
        try
        {
            var account = await _sender.Send(new GetAccountContactQuery(notification.AccountId), ct);
            if (account == null || string.IsNullOrWhiteSpace(account.Email))
            {
                _logger.LogWarning("Không tìm thấy thông tin tài khoản hoặc email cho AccountId {AccountId}", notification.AccountId);
                return;
            }

            var bookTitle = "Sách đặt mượn";
            if (notification.BookId.HasValue)
            {
                var books = await _sender.Send(new GetBookInfosQuery(new[] { notification.BookId.Value }), ct);
                if (books.TryGetValue(notification.BookId.Value, out var book))
                {
                    bookTitle = book.Title;
                }
            }

            var appUrl = _config["FrontendUrl"] ?? _config["FRONTEND_URL"] ?? Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://libri.id.vn";
            var subject = $"[Libri] Yêu cầu đặt mượn '{bookTitle}' đã hết hạn";
            var html = EmailTemplates.ReservationExpired(
                readerName: account.FullName,
                bookTitle: bookTitle,
                appUrl: appUrl);

            var toEmail = account.Email;
            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                    await emailService.SendEmailAsync(toEmail, subject, html, CancellationToken.None);
                    _logger.LogInformation("Background: Đã gửi email thông báo hết hạn đặt mượn tới {Email} (Sách: {Title})", toEmail, bookTitle);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Background: Lỗi khi gửi email thông báo hết hạn đặt mượn tới {Email}", toEmail);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xảy ra trong ReservationExpiredEmailHandler (AccountId: {AccountId})", notification.AccountId);
        }
    }
}

