using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Library.Modules.Core.Notifications.Features.EventHandlers;

public static class PolicyNotificationDispatcher
{
    public const int BatchSize = 500;

    public static string FormatChanges(IReadOnlyList<PolicyChange> changes)
    {
        if (changes.Count == 0)
        {
            return string.Empty;
        }

        var lines = changes.Select(c =>
        {
            if (c.Key is "FineDailyRate" or "FineCapMultiplier" || string.IsNullOrWhiteSpace(c.Unit))
            {
                return $"{c.DisplayName}: {c.OldValue} -> {c.NewValue}";
            }

            return $"{c.DisplayName}: {c.OldValue} -> {c.NewValue} {c.Unit}";
        });

        return string.Join("\n", lines);
    }

    public static void EnqueueBroadcast(
        IServiceScopeFactory scopeFactory,
        ILogger logger,
        string title,
        string content)
    {
        _ = Task.Run(async () =>
        {
            await BroadcastAsync(scopeFactory, logger, title, content, CancellationToken.None);
        });
    }

    public static async Task BroadcastAsync(
        IServiceScopeFactory scopeFactory,
        ILogger logger,
        string title,
        string content,
        CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();

            var readerIds = await sender.Send(new GetActiveReaderIdsQuery(), ct);
            var staffIds = await sender.Send(new GetActiveStaffIdsQuery(), ct);
            var recipientIds = readerIds.Concat(staffIds).Distinct().ToList();

            if (recipientIds.Count == 0)
            {
                return;
            }

            var now = DateTime.UtcNow;
            for (var i = 0; i < recipientIds.Count; i += BatchSize)
            {
                var batchIds = recipientIds.Skip(i).Take(BatchSize);
                var items = batchIds.Select(accountId => new Notification
                {
                    AccountId = accountId,
                    Title = title,
                    Content = content,
                    NotificationType = NotificationType.Policy,
                    CreatedAt = now,
                    IsRead = false
                }).ToList();

                db.Notifications.AddRange(items);
                await db.SaveChangesAsync(ct);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi gửi thông báo thay đổi quy định thư viện hàng loạt ({Title}).", title);
        }
    }
}

public sealed class LibraryPolicyScheduledNotifHandler : INotificationHandler<LibraryPolicyScheduledEvent>
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LibraryPolicyScheduledNotifHandler> _logger;

    public LibraryPolicyScheduledNotifHandler(
        IServiceScopeFactory scopeFactory,
        ILogger<LibraryPolicyScheduledNotifHandler> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public Task Handle(LibraryPolicyScheduledEvent notification, CancellationToken ct)
    {
        try
        {
            var title = notification.IsUpdate
                ? $"Điều chỉnh thay đổi quy định thư viện từ {notification.EffectiveFrom:dd/MM/yyyy}"
                : $"Thay đổi quy định thư viện từ {notification.EffectiveFrom:dd/MM/yyyy}";

            var changesText = PolicyNotificationDispatcher.FormatChanges(notification.Changes);
            var content = string.IsNullOrWhiteSpace(changesText)
                ? $"Quy định thư viện phiên bản v{notification.VersionNumber} sẽ có hiệu lực từ ngày {notification.EffectiveFrom:dd/MM/yyyy}."
                : $"Các thay đổi áp dụng từ ngày {notification.EffectiveFrom:dd/MM/yyyy}:\n{changesText}";

            PolicyNotificationDispatcher.EnqueueBroadcast(_scopeFactory, _logger, title, content);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi trong LibraryPolicyScheduledNotifHandler cho VersionId {VersionId}.", notification.VersionId);
        }

        return Task.CompletedTask;
    }
}

public sealed class LibraryPolicyCancelledNotifHandler : INotificationHandler<LibraryPolicyCancelledEvent>
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LibraryPolicyCancelledNotifHandler> _logger;

    public LibraryPolicyCancelledNotifHandler(
        IServiceScopeFactory scopeFactory,
        ILogger<LibraryPolicyCancelledNotifHandler> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public Task Handle(LibraryPolicyCancelledEvent notification, CancellationToken ct)
    {
        try
        {
            var title = $"Hủy thay đổi quy định dự kiến từ {notification.EffectiveFrom:dd/MM/yyyy}";
            var content = $"Kế hoạch thay đổi quy định thư viện dự kiến áp dụng từ ngày {notification.EffectiveFrom:dd/MM/yyyy} đã bị hủy. Quy định hiện hành vẫn tiếp tục được giữ nguyên.";

            PolicyNotificationDispatcher.EnqueueBroadcast(_scopeFactory, _logger, title, content);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi trong LibraryPolicyCancelledNotifHandler cho VersionId {VersionId}.", notification.VersionId);
        }

        return Task.CompletedTask;
    }
}

public sealed class LibraryPolicyAppliedNotifHandler : INotificationHandler<LibraryPolicyAppliedEvent>
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LibraryPolicyAppliedNotifHandler> _logger;

    public LibraryPolicyAppliedNotifHandler(
        IServiceScopeFactory scopeFactory,
        ILogger<LibraryPolicyAppliedNotifHandler> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public Task Handle(LibraryPolicyAppliedEvent notification, CancellationToken ct)
    {
        try
        {
            const string title = "Quy định mới đã được áp dụng";
            var changesText = PolicyNotificationDispatcher.FormatChanges(notification.Changes);
            var content = string.IsNullOrWhiteSpace(changesText)
                ? $"Quy định thư viện phiên bản v{notification.VersionNumber} đã chính thức có hiệu lực từ ngày {notification.EffectiveFrom:dd/MM/yyyy}."
                : $"Quy định mới (áp dụng từ {notification.EffectiveFrom:dd/MM/yyyy}) đã có hiệu lực:\n{changesText}";

            PolicyNotificationDispatcher.EnqueueBroadcast(_scopeFactory, _logger, title, content);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi trong LibraryPolicyAppliedNotifHandler cho VersionId {VersionId}.", notification.VersionId);
        }

        return Task.CompletedTask;
    }
}

