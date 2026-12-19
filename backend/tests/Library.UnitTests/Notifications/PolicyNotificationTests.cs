using FluentAssertions;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Notifications.Features.EmailHandlers;
using Library.Modules.Core.Notifications.Features.EventHandlers;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared.Events;
using Library.UnitTests.TestHelpers;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Library.UnitTests.Notifications;

public class PolicyNotificationTests
{
    [Fact]
    public async Task BroadcastAsync_Should_Send_To_Active_Readers_And_Staff_With_Policy_Type()
    {
        using var db = TestDbContextFactory.CreateNotificationsDbContext();
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<GetActiveReaderIdsQuery>(), Arg.Any<CancellationToken>())
            .Returns([10, 11]);
        sender.Send(Arg.Any<GetActiveStaffIdsQuery>(), Arg.Any<CancellationToken>())
            .Returns([1, 2, 10]); // 10 duplicated -> should deduplicate

        var services = new ServiceCollection();
        services.AddSingleton(db);
        services.AddSingleton(sender);
        var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        var changesText = PolicyNotificationDispatcher.FormatChanges([
            new PolicyChange("FineDailyRate", "Đơn giá phạt mỗi ngày (đồng)", "5.000đ", "7.000đ", "đ"),
            new PolicyChange("FineCapMultiplier", "Hệ số trần phạt (lần giá trị sách)", "1,5 lần", "2 lần", "lần")
        ]);

        await PolicyNotificationDispatcher.BroadcastAsync(
            scopeFactory,
            NullLogger.Instance,
            "Thay đổi quy định thư viện từ 20/12/2026",
            changesText,
            CancellationToken.None);

        var saved = await db.Notifications.ToListAsync();
        saved.Should().HaveCount(4); // 10, 11, 1, 2
        saved.Should().AllSatisfy(n =>
        {
            n.NotificationType.Should().Be(NotificationType.Policy);
            n.Content.Should().Contain("5.000đ -> 7.000đ");
            n.Content.Should().Contain("1,5 lần -> 2 lần");
        });
    }

    [Fact]
    public async Task Handlers_Should_Not_Throw_Even_If_ScopeFactory_Fails()
    {
        var badScopeFactory = Substitute.For<IServiceScopeFactory>();
        badScopeFactory.When(x => x.CreateScope()).Do(_ => throw new InvalidOperationException("Boom"));

        var scheduledHandler = new LibraryPolicyScheduledNotifHandler(
            badScopeFactory, NullLogger<LibraryPolicyScheduledNotifHandler>.Instance);
        var cancelledHandler = new LibraryPolicyCancelledNotifHandler(
            badScopeFactory, NullLogger<LibraryPolicyCancelledNotifHandler>.Instance);
        var appliedHandler = new LibraryPolicyAppliedNotifHandler(
            badScopeFactory, NullLogger<LibraryPolicyAppliedNotifHandler>.Instance);

        await scheduledHandler.Handle(new LibraryPolicyScheduledEvent(1, 2, new DateOnly(2026, 12, 20), [], false), CancellationToken.None);
        await cancelledHandler.Handle(new LibraryPolicyCancelledEvent(1, new DateOnly(2026, 12, 20)), CancellationToken.None);
        await appliedHandler.Handle(new LibraryPolicyAppliedEvent(1, 2, new DateOnly(2026, 12, 20), []), CancellationToken.None);
    }

    [Fact]
    public async Task D4_LoanDueSoonEmailHandler_CurrentBehavior_ReReminds_When_DueSoonRemindDays_Reduced_From_5_To_2()
    {
        // Documents current behavior: when DueSoonRemindDays drops from 5 to 2,
        // the anti-spam cutoff (UtcNow.AddDays(-2)) no longer covers a reminder sent 3 days ago,
        // so the same loan receives a second reminder when it enters the 2-day window.
        using var db = TestDbContextFactory.CreateNotificationsDbContext();
        db.Notifications.Add(new Notification
        {
            AccountId = 10,
            Title = "Sách sắp đến hạn trả: Clean Code",
            Content = "Nhắc lần 1 khi còn 5 ngày",
            NotificationType = NotificationType.Borrow,
            CreatedAt = DateTime.UtcNow.AddDays(-3)
        });
        await db.SaveChangesAsync();

        var sender = Substitute.For<ISender>();
        PolicyTestHelper.MockDefaultPolicy(sender, PolicyTestHelper.DefaultPolicy with { DueSoonRemindDays = 2 });
        sender.Send(Arg.Any<GetCopyInfosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, CopyInfo>
            {
                [100] = new CopyInfo(100, "BC-100", 1, "Clean Code", true, CopyCondition.Good, CopyStatus.Borrowed)
            });
        sender.Send(Arg.Is<GetAccountContactQuery>(q => q.AccountId == 10), Arg.Any<CancellationToken>())
            .Returns(new AccountContactDto(10, "Reader", "r@test.com", "reader", "Active", null, "Reader"));

        var config = new ConfigurationBuilder().Build();
        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        var handler = new LoanDueSoonEmailHandler(sender, db, config, scopeFactory, NullLogger<LoanDueSoonEmailHandler>.Instance);

        await handler.Handle(new LoanDueSoonEvent(1, 10, 100, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), 2), CancellationToken.None);

        var count = await db.Notifications.CountAsync(n => n.AccountId == 10);
        count.Should().Be(2);
    }
}

