using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Notifications.Features.EmailHandlers;
using Library.Modules.Core.Shared.Events;
using Library.Modules.Core.Shared.Services;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Notifications.Features.EventHandlers;

public sealed class IncidentReportReviewedHandler : INotificationHandler<IncidentReportReviewedEvent>
{
    private readonly ISender _sender;
    private readonly NotificationsDbContext _db;
    private readonly IConfiguration _config;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<IncidentReportReviewedHandler> _logger;

    public IncidentReportReviewedHandler(
        ISender sender,
        NotificationsDbContext db,
        IConfiguration config,
        IServiceScopeFactory scopeFactory,
        ILogger<IncidentReportReviewedHandler> logger)
    {
        _sender = sender;
        _db = db;
        _config = config;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task Handle(IncidentReportReviewedEvent notification, CancellationToken ct)
    {
        try
        {
            var reader = await _sender.Send(new GetAccountContactQuery(notification.ReporterAccountId), ct);
            var copyMap = await _sender.Send(new GetCopyInfosQuery([notification.BookCopyId]), ct);
            copyMap.TryGetValue(notification.BookCopyId, out var copyInfo);

            var readerName = reader?.FullName ?? $"Độc giả #{notification.ReporterAccountId}";
            var bookTitle = copyInfo?.BookTitle ?? $"Bản sao #{notification.BookCopyId}";
            var typeLabel = notification.IncidentType == "Lost" ? "Mất sách" : "Hỏng sách";

            var title = notification.Approved
                ? "Báo cáo sự cố sách đã được xác nhận"
                : "Báo cáo sự cố sách bị từ chối";

            var content = notification.Approved
                ? $"Báo cáo {typeLabel.ToLowerInvariant()} cho cuốn \"{bookTitle}\" đã được thủ thư xác nhận. Mức bồi thường: {(notification.CompensationAmount ?? 0):N0} VNĐ."
                : $"Báo cáo {typeLabel.ToLowerInvariant()} cho cuốn \"{bookTitle}\" đã bị từ chối. Lý do: {notification.RejectReason}";

            _db.Notifications.Add(new Notification
            {
                AccountId = notification.ReporterAccountId,
                Title = title,
                Content = content,
                NotificationType = NotificationType.System,
                CreatedAt = DateTime.UtcNow,
                IsRead = false
            });

            await _db.SaveChangesAsync(ct);

            if (reader != null && !string.IsNullOrWhiteSpace(reader.Email))
            {
                var appUrl = _config["FrontendUrl"] ?? _config["FRONTEND_URL"] ?? Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://libri.id.vn";
                var subject = notification.Approved
                    ? "[Libri] Báo cáo sự cố sách đã được xác nhận"
                    : "[Libri] Báo cáo sự cố sách bị từ chối";
                var html = EmailTemplates.IncidentReportReviewed(
                    readerName,
                    bookTitle,
                    typeLabel,
                    notification.Approved,
                    notification.RejectReason,
                    notification.CompensationAmount,
                    appUrl);
                var toEmail = reader.Email;

                _ = Task.Run(async () =>
                {
                    try
                    {
                        using var scope = _scopeFactory.CreateScope();
                        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                        await emailService.SendEmailAsync(toEmail, subject, html, CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Background: Lỗi gửi email kết quả duyệt báo cáo tới {Email}", toEmail);
                    }
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xử lý IncidentReportReviewedHandler (ReportId: {ReportId})", notification.ReportId);
        }
    }
}

