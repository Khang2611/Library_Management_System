using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Notifications.Services;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using Library.Modules.Core.Shared.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Notifications.Features.EmailHandlers;

/// <summary>
/// Xử lý gửi email cảnh báo khi sách mượn đã chính thức quá hạn.
/// Có cơ chế chống spam (không gửi dồn dập nhiều email trong 24 giờ).
/// Gửi email nền qua IServiceScopeFactory (non-blocking).
/// </summary>
public class LoanOverdueEmailHandler : INotificationHandler<LoanOverdueEvent>
{
    private readonly ISender _sender;
    private readonly NotificationsDbContext _db;
    private readonly IConfiguration _config;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LoanOverdueEmailHandler> _logger;

    public LoanOverdueEmailHandler(
        ISender sender,
        NotificationsDbContext db,
        IConfiguration config,
        IServiceScopeFactory scopeFactory,
        ILogger<LoanOverdueEmailHandler> logger)
    {
        _sender = sender;
        _db = db;
        _config = config;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task Handle(LoanOverdueEvent notification, CancellationToken ct)
    {
        try
        {
            // 1. Cơ chế chống spam: Kiểm tra xem đã gửi email quá hạn cho độc giả này trong 24 giờ qua chưa.
            // (Trừ khoảng đệm 2 phút gần nhất để tránh nhầm với chính đợt quét hiện tại do LoanOverdueNotifHandler vừa tạo)
            var cutoff = DateTime.UtcNow.AddHours(-24);
            var recentThreshold = DateTime.UtcNow.AddMinutes(-2);
            var alreadySentPreviously = await _db.Notifications.AnyAsync(n =>
                n.AccountId == notification.AccountId &&
                n.NotificationType == NotificationType.Borrow &&
                n.Title == "Sách quá hạn trả" &&
                n.CreatedAt >= cutoff &&
                n.CreatedAt < recentThreshold, ct);

            if (alreadySentPreviously)
            {
                _logger.LogInformation("Bỏ qua gửi email nhắc quá hạn cho AccountId {AccountId} (đã gửi thông báo trong 24 giờ qua)", notification.AccountId);
                return;
            }

            // 2. Lấy thông tin tài khoản độc giả qua Identity Contract
            var account = await _sender.Send(new GetAccountContactQuery(notification.AccountId), ct);
            if (account == null || string.IsNullOrWhiteSpace(account.Email))
            {
                _logger.LogWarning("Không tìm thấy thông tin tài khoản hoặc email cho AccountId {AccountId}", notification.AccountId);
                return;
            }

            // 3. Lấy thông tin bản sao và tác phẩm qua Catalog Contract
            var copies = await _sender.Send(new GetCopyInfosQuery(new[] { notification.BookCopyId }), ct);
            var bookTitle = copies.TryGetValue(notification.BookCopyId, out var copy) ? copy.BookTitle : "Sách mượn";

            // 4. Tính toán số ngày quá hạn và tiền phạt theo từng đoạn quy định hiệu lực (kèm trần phạt nếu có BookValue)
            var today = VietnamTime.Today();
            var startDate = notification.DueDate.AddDays(1);
            var timeline = startDate <= today
                ? await _sender.Send(new GetPolicyTimelineQuery(startDate, today), ct)
                : await _sender.Send(new GetPolicyTimelineQuery(today, today), ct);
            var calc = OverdueFineCalculator.Calculate(notification.DueDate, today, copy?.BookValue, timeline);
            var daysOverdue = Math.Max(1, calc.OverdueDays);
            var fineAmount = calc.FinalAmount;

            // 5. Soạn thảo email
            var appUrl = _config["FrontendUrl"] ?? _config["FRONTEND_URL"] ?? Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://libri.id.vn";
            var subject = $"[Libri] Cảnh báo: Sách '{bookTitle}' đã quá hạn trả {daysOverdue} ngày";
            var html = EmailTemplates.LoanOverdue(
                readerName: account.FullName,
                bookTitle: bookTitle,
                dueDate: notification.DueDate,
                daysOverdue: daysOverdue,
                fineAmount: fineAmount,
                appUrl: appUrl);

            // 6. Gửi email bất đồng bộ nền (Non-blocking)
            var toEmail = account.Email;
            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                    await emailService.SendEmailAsync(toEmail, subject, html, CancellationToken.None);
                    _logger.LogInformation("Background: Đã gửi email cảnh báo quá hạn tới {Email} (Sách: {Title}, Quá hạn: {Days} ngày, Phạt: {Fine:N0}đ)", 
                        toEmail, bookTitle, daysOverdue, fineAmount);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Background: Lỗi khi gửi email cảnh báo quá hạn tới {Email}", toEmail);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xảy ra trong LoanOverdueEmailHandler cho AccountId {AccountId}, CopyId {CopyId}", 
                notification.AccountId, notification.BookCopyId);
        }
    }
}
