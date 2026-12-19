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
/// Xử lý gửi email xác nhận khi bạn đọc đăng ký đặt trước sách mới thành công (PreOrderCreatedEvent).
/// Gửi nền (non-blocking) qua IServiceScopeFactory.
/// </summary>
public sealed class PreOrderCreatedEmailHandler : INotificationHandler<PreOrderCreatedEvent>
{
    private readonly ISender _sender;
    private readonly IConfiguration _config;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PreOrderCreatedEmailHandler> _logger;

    public PreOrderCreatedEmailHandler(
        ISender sender,
        IConfiguration config,
        IServiceScopeFactory scopeFactory,
        ILogger<PreOrderCreatedEmailHandler> logger)
    {
        _sender = sender;
        _config = config;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task Handle(PreOrderCreatedEvent notification, CancellationToken ct)
    {
        try
        {
            var account = await _sender.Send(new GetAccountContactQuery(notification.AccountId), ct);
            if (account is null || string.IsNullOrWhiteSpace(account.Email))
            {
                _logger.LogWarning("Không tìm thấy email cho AccountId {AccountId} để gửi xác nhận đặt trước sách mới.", notification.AccountId);
                return;
            }

            var books = await _sender.Send(new GetBookInfosQuery([notification.BookId]), ct);
            var bookTitle = books.TryGetValue(notification.BookId, out var info) ? info.Title : $"Sách #{notification.BookId}";

            var appUrl = _config["FrontendUrl"] ?? _config["FRONTEND_URL"] ?? Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://libri.id.vn";
            var subject = $"[Libri] Xác nhận đăng ký đặt trước sách mới: {bookTitle}";
            var html = EmailTemplates.PreOrderCreated(
                readerName: account.FullName,
                bookTitle: bookTitle,
                queuePosition: notification.QueuePosition,
                expectedReleaseDate: notification.ExpectedReleaseDate,
                appUrl: appUrl);

            var toEmail = account.Email;
            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                    await emailService.SendEmailAsync(toEmail, subject, html, CancellationToken.None);
                    _logger.LogInformation("Background: Đã gửi email xác nhận đặt trước sách mới tới {Email} (Sách: {Title}, FIFO #{Pos})",
                        toEmail, bookTitle, notification.QueuePosition);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Background: Lỗi khi gửi email xác nhận đặt trước sách mới tới {Email}", toEmail);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xảy ra trong PreOrderCreatedEmailHandler (AccountId: {AccountId}, PreOrderId: {PreOrderId})",
                notification.AccountId, notification.PreOrderId);
        }
    }
}

