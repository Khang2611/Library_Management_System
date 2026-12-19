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
/// Gửi email thông báo cho các độc giả đang hoạt động khi thư viện công bố sự kiện ra mắt & đặt trước sách mới.
/// Thực hiện gửi nền theo lô (batch) qua IServiceScopeFactory để không chặn thao tác của Admin.
/// </summary>
public sealed class BookLaunchEventPublishedEmailHandler : INotificationHandler<BookLaunchEventPublishedEvent>
{
    private const int BatchSize = 100;
    private readonly ISender _sender;
    private readonly IConfiguration _config;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BookLaunchEventPublishedEmailHandler> _logger;

    public BookLaunchEventPublishedEmailHandler(
        ISender sender,
        IConfiguration config,
        IServiceScopeFactory scopeFactory,
        ILogger<BookLaunchEventPublishedEmailHandler> logger)
    {
        _sender = sender;
        _config = config;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task Handle(BookLaunchEventPublishedEvent notification, CancellationToken ct)
    {
        try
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

            var appUrl = _config["FrontendUrl"] ?? _config["FRONTEND_URL"] ?? Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://libri.id.vn";
            var subject = $"[Libri] Sự kiện đặt trước sách mới: {notification.Title}";

            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var scopedSender = scope.ServiceProvider.GetRequiredService<ISender>();
                    var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

                    for (var i = 0; i < readerIds.Count; i += BatchSize)
                    {
                        var batchIds = readerIds.Skip(i).Take(BatchSize).ToList();
                        var contacts = await scopedSender.Send(new GetAccountContactsQuery(batchIds), CancellationToken.None);

                        foreach (var contact in contacts.Values)
                        {
                            if (string.IsNullOrWhiteSpace(contact.Email)) continue;

                            try
                            {
                                var html = EmailTemplates.BookLaunchEventPublished(
                                    readerName: contact.FullName,
                                    eventTitle: notification.Title,
                                    bookSummary: bookSummary,
                                    expectedReleaseDate: notification.ExpectedReleaseDate,
                                    appUrl: appUrl);

                                await emailService.SendEmailAsync(contact.Email, subject, html, CancellationToken.None);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Background: Lỗi gửi email sự kiện sách mới tới {Email}", contact.Email);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Background: Lỗi gửi email hàng loạt cho BookLaunchEvent {EventId}", notification.EventId);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xảy ra trong BookLaunchEventPublishedEmailHandler (EventId: {EventId})", notification.EventId);
        }
    }
}

