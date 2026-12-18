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

public sealed class IncidentReportSubmittedHandler : INotificationHandler<IncidentReportSubmittedEvent>
{
    private readonly ISender _sender;
    private readonly NotificationsDbContext _db;
    private readonly IConfiguration _config;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<IncidentReportSubmittedHandler> _logger;

    public IncidentReportSubmittedHandler(
        ISender sender,
        NotificationsDbContext db,
        IConfiguration config,
        IServiceScopeFactory scopeFactory,
        ILogger<IncidentReportSubmittedHandler> logger)
    {
        _sender = sender;
        _db = db;
        _config = config;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task Handle(IncidentReportSubmittedEvent notification, CancellationToken ct)
    {
        try
        {
            var staffContacts = await _sender.Send(new GetStaffContactsQuery(), ct);
            if (staffContacts.Count == 0) return;

            var reader = await _sender.Send(new GetAccountContactQuery(notification.ReporterAccountId), ct);
            var copyMap = await _sender.Send(new GetCopyInfosQuery([notification.BookCopyId]), ct);
            copyMap.TryGetValue(notification.BookCopyId, out var copyInfo);

            var readerName = reader?.FullName ?? $"Độc giả #{notification.ReporterAccountId}";
            var bookTitle = copyInfo?.BookTitle ?? $"Bản sao #{notification.BookCopyId}";
            var barcode = copyInfo?.Barcode ?? $"#{notification.BookCopyId}";
            var typeLabel = notification.IncidentType == "Lost" ? "Mất sách" : "Hỏng sách";
            var now = DateTime.UtcNow;

            foreach (var staff in staffContacts)
            {
                _db.Notifications.Add(new Notification
                {
                    AccountId = staff.AccountId,
                    Title = "Báo cáo sự cố mới chờ duyệt",
                    Content = $"{readerName} vừa báo {typeLabel.ToLowerInvariant()} cuốn \"{bookTitle}\" ({barcode}). Vui lòng kiểm tra và xác nhận.",
                    NotificationType = NotificationType.System,
                    CreatedAt = now,
                    IsRead = false
                });
            }

            await _db.SaveChangesAsync(ct);

            var appUrl = _config["FrontendUrl"] ?? _config["FRONTEND_URL"] ?? Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://libri.id.vn";
            var subject = $"[Libri] Báo cáo sự cố sách mới từ {readerName}";
            var emails = staffContacts
                .Where(s => !string.IsNullOrWhiteSpace(s.Email))
                .Select(s => (s.Email, Html: EmailTemplates.IncidentReportSubmitted(
                    s.FullName, readerName, bookTitle, barcode, typeLabel, notification.OccurredOn, appUrl)))
                .ToList();

            if (emails.Count > 0)
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        using var scope = _scopeFactory.CreateScope();
                        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                        foreach (var (email, html) in emails)
                        {
                            await emailService.SendEmailAsync(email, subject, html, CancellationToken.None);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Background: Lỗi gửi email báo cáo sự cố mới (ReportId: {ReportId})", notification.ReportId);
                    }
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xử lý IncidentReportSubmittedHandler (ReportId: {ReportId})", notification.ReportId);
        }
    }
}

