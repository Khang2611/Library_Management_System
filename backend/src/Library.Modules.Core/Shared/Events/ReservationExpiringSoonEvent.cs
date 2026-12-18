using MediatR;

namespace Library.Modules.Core.Shared.Events;

/// <summary>
/// Sự kiện phát ra khi yêu cầu đặt mượn đã sẵn sàng (Ready) sắp hết hạn giữ sách.
/// </summary>
public record ReservationExpiringSoonEvent(
    long ReservationId,
    int AccountId,
    int? BookCopyId,
    DateTime ExpiresAt
) : INotification;

