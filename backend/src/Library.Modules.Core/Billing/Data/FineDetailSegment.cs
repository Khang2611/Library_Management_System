namespace Library.Modules.Core.Billing.Data;

public class FineDetailSegment
{
    public long Id { get; set; }
    public long FineDetailId { get; set; }
    public FineDetail FineDetail { get; set; } = default!;

    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public int Days { get; set; }
    public decimal DailyRate { get; set; }
    public int PolicyVersionNumber { get; set; }
    public decimal Amount { get; set; }
}

