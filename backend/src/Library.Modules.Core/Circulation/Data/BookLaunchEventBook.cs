namespace Library.Modules.Core.Circulation.Data;

/// <summary>
/// Đầu sách nằm trong một sự kiện đặt trước sách mới, kèm hạn mức số lượng đặt trước do Thủ thư/Admin thiết lập.
/// </summary>
public class BookLaunchEventBook
{
    public long Id { get; set; }
    public long EventId { get; set; }

    // Cross-context FK → Catalog.Book
    public int BookId { get; set; }

    public int MaxPreOrders { get; set; }
    public int CurrentPreOrders { get; set; }

    public BookLaunchEvent Event { get; set; } = default!;
    public ICollection<PreOrder> PreOrders { get; set; } = [];
}

