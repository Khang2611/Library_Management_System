namespace Library.Modules.Core.Circulation.Data;

/// <summary>
/// Đăng ký đặt trước sách mới của độc giả theo sự kiện (FIFO theo CreatedAt).
/// Khi sách về kho, bản ghi Waiting được chuyển đổi sang Reservation (Ready) và giữ chỗ 48h.
/// </summary>
public class PreOrder
{
    public long Id { get; set; }
    public long EventBookId { get; set; }
    public long EventId { get; set; }

    // Cross-context FK → Catalog.Book
    public int BookId { get; set; }

    // Cross-context FK → Identity.Account
    public int AccountId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ConvertedAt { get; set; }
    public long? ReservationId { get; set; }
    public DateTime? CancelledAt { get; set; }

    public PreOrderStatus Status { get; set; } = PreOrderStatus.Waiting;
    public uint RowVersion { get; set; }

    public BookLaunchEventBook EventBook { get; set; } = default!;
}

public enum PreOrderStatus
{
    Waiting,
    Converted,
    Cancelled,
    Expired
}

