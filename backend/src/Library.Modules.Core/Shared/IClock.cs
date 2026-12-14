namespace Library.Modules.Core.Shared;

/// <summary>
/// Trừu tượng hóa đồng hồ hệ thống theo ngày lịch Việt Nam (UTC+7) để phục vụ kiểm thử.
/// </summary>
public interface IClock
{
    DateOnly Today();
}

public sealed class VietnamTimeClock : IClock
{
    public DateOnly Today() => VietnamTime.Today();
}

