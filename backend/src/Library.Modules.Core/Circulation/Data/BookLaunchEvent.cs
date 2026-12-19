namespace Library.Modules.Core.Circulation.Data;

/// <summary>
/// Sự kiện ra mắt / đặt trước sách mới do Admin hoặc Thủ thư tạo và công bố.
/// Một sự kiện có thể chứa 1 hoặc nhiều đầu sách (BookLaunchEventBook).
/// </summary>
public class BookLaunchEvent
{
    public long Id { get; set; }
    public string Title { get; set; } = default!;
    public string? Description { get; set; }

    public DateTime? StartAt { get; set; }
    public DateTime? EndAt { get; set; }
    public DateOnly? ExpectedReleaseDate { get; set; }

    public BookLaunchEventStatus Status { get; set; } = BookLaunchEventStatus.Draft;

    // Cross-context FK → Identity.Account (Staff/Admin)
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PublishedAt { get; set; }
    public uint RowVersion { get; set; }

    public ICollection<BookLaunchEventBook> Books { get; set; } = [];
}

public enum BookLaunchEventStatus
{
    Draft,
    Published,
    Closed,
    Cancelled
}

