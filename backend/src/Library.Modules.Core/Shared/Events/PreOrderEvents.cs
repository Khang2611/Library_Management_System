using MediatR;

namespace Library.Modules.Core.Shared.Events;

/// <summary>Phát ra khi Admin/Thủ thư công bố một sự kiện đặt trước sách mới.</summary>
public record BookLaunchEventPublishedEvent(
    long EventId,
    string Title,
    string? Description,
    DateOnly? ExpectedReleaseDate,
    List<int> BookIds
) : INotification;

/// <summary>Phát ra khi độc giả đăng ký đặt trước một đầu sách trong sự kiện (FIFO).</summary>
public record PreOrderCreatedEvent(
    long PreOrderId,
    long EventId,
    int AccountId,
    int BookId,
    int QueuePosition,
    DateOnly? ExpectedReleaseDate
) : INotification;

/// <summary>Phát ra khi sách về kho và suất đặt trước FIFO được chuyển thành lượt đặt mượn Ready (giữ 48h).</summary>
public record PreOrderConvertedEvent(
    long PreOrderId,
    long ReservationId,
    int AccountId,
    int BookId,
    DateTime ExpiresAt
) : INotification;

/// <summary>Phát ra khi Thủ thư/Admin thay đổi thời gian sự kiện hoặc ngày dự kiến sách về kho.</summary>
public record BookLaunchEventScheduleUpdatedEvent(
    long EventId,
    string Title,
    DateTime? StartAt,
    DateTime? EndAt,
    DateOnly? ExpectedReleaseDate,
    string? Note
) : INotification;

