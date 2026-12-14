using System.Globalization;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared.Events;

namespace Library.Modules.Core.Policy.Services;

public sealed record PolicyParameterDefinition(
    string Key,
    string DisplayName,
    string Unit,
    decimal DefaultValue,
    decimal MinValue,
    decimal MaxValue,
    bool MinExclusive = false
);

public sealed record PolicyParameterValues(
    int MaxActiveLoans,
    int MaxRenewals,
    int RenewalExtensionDays,
    int StandardLoanDays,
    int MaxActiveReservations,
    int ReservationHoldHours,
    int ReservationHandoverHoldHours,
    decimal FineDailyRate,
    decimal FineCapMultiplier,
    int FinePaymentDueDays,
    int FineGraceDays,
    int DueSoonRemindDays
);

public static class PolicyParameterCatalog
{
    public const int MinNoticeDays = 3;
    public const int ReservationExpiryWorkerIntervalMinutes = 15;
    public const int MaxRenewalTotalDays = 180;
    public static readonly DateOnly DefaultEffectiveFrom = new(2026, 11, 11);
    public const string DefaultReason = "Giá trị mặc định ban đầu";

    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    public static readonly IReadOnlyList<PolicyParameterDefinition> Definitions =
    [
        new("MaxActiveLoans", "Số sách mượn tối đa", "cuốn", 5, 1, 20),
        new("MaxRenewals", "Số lần gia hạn tối đa", "lần", 3, 0, 10),
        new("RenewalExtensionDays", "Số ngày mỗi lần gia hạn", "ngày", 7, 1, 60),
        new("StandardLoanDays", "Thời hạn mượn chuẩn (ngày)", "ngày", 14, 1, 90),
        new("MaxActiveReservations", "Số đặt mượn đang hoạt động tối đa", "yêu cầu", 3, 1, 20),
        new("ReservationHoldHours", "Giữ sách khi đặt mượn có sẵn (giờ)", "giờ", 48, 1, 168),
        new("ReservationHandoverHoldHours", "Giữ sách khi chuyển cho người chờ kế tiếp (giờ)", "giờ", 72, 1, 336),
        new("FineDailyRate", "Đơn giá phạt mỗi ngày (đồng)", "đ", 5000m, 0m, 1000000m, MinExclusive: true),
        new("FineCapMultiplier", "Hệ số trần phạt (lần giá trị sách)", "lần", 1.5m, 1.0m, 5.0m),
        new("FinePaymentDueDays", "Hạn thanh toán phiếu phạt (ngày)", "ngày", 7, 1, 60),
        new("FineGraceDays", "Ân hạn trước khi khóa mượn (ngày)", "ngày", 2, 0, 30),
        new("DueSoonRemindDays", "Nhắc trước hạn trả tối đa (ngày)", "ngày", 5, 1, 14)
    ];

    public static LibraryPolicyDto DefaultPolicy { get; } = new(
        VersionId: 0,
        VersionNumber: 1,
        EffectiveFrom: DefaultEffectiveFrom,
        MaxActiveLoans: 5,
        MaxRenewals: 3,
        RenewalExtensionDays: 7,
        StandardLoanDays: 14,
        MaxActiveReservations: 3,
        ReservationHoldHours: 48,
        ReservationHandoverHoldHours: 72,
        FineDailyRate: 5000m,
        FineCapMultiplier: 1.5m,
        FinePaymentDueDays: 7,
        FineGraceDays: 2,
        DueSoonRemindDays: 5
    );

    public static List<string> Validate(PolicyParameterValues v)
    {
        var errors = new List<string>();

        CheckInt("MaxActiveLoans", v.MaxActiveLoans, 1, 20, errors);
        CheckInt("MaxRenewals", v.MaxRenewals, 0, 10, errors);
        CheckInt("RenewalExtensionDays", v.RenewalExtensionDays, 1, 60, errors);
        CheckInt("StandardLoanDays", v.StandardLoanDays, 1, 90, errors);
        CheckInt("MaxActiveReservations", v.MaxActiveReservations, 1, 20, errors);
        CheckInt("ReservationHoldHours", v.ReservationHoldHours, 1, 168, errors);
        CheckInt("ReservationHandoverHoldHours", v.ReservationHandoverHoldHours, 1, 336, errors);

        if (v.FineDailyRate <= 0m || v.FineDailyRate > 1_000_000m)
        {
            errors.Add("Đơn giá phạt mỗi ngày (đồng) phải lớn hơn 0 và không vượt quá 1.000.000đ.");
        }

        if (v.FineCapMultiplier < 1.0m || v.FineCapMultiplier > 5.0m)
        {
            errors.Add("Hệ số trần phạt (lần giá trị sách) phải nằm trong khoảng 1,0 đến 5,0.");
        }

        CheckInt("FinePaymentDueDays", v.FinePaymentDueDays, 1, 60, errors);
        CheckInt("FineGraceDays", v.FineGraceDays, 0, 30, errors);
        CheckInt("DueSoonRemindDays", v.DueSoonRemindDays, 1, 14, errors);

        // Cross-parameter checks
        if (v.ReservationHandoverHoldHours < v.ReservationHoldHours)
        {
            errors.Add(
                "Giữ sách khi chuyển cho người chờ kế tiếp (ReservationHandoverHoldHours) phải lớn hơn hoặc bằng Giữ sách khi đặt mượn có sẵn (ReservationHoldHours).");
        }

        if (v.ReservationHoldHours * 60 <= ReservationExpiryWorkerIntervalMinutes)
        {
            errors.Add(
                $"Giữ sách khi đặt mượn có sẵn (ReservationHoldHours) phải lớn hơn chu kỳ {ReservationExpiryWorkerIntervalMinutes} phút của tiến trình kiểm tra hết hạn đặt mượn (ReservationExpiryWorker).");
        }

        if (v.MaxRenewals * v.RenewalExtensionDays > MaxRenewalTotalDays)
        {
            errors.Add(
                $"Tổng thời gian gia hạn tối đa (MaxRenewals * RenewalExtensionDays) không được vượt quá {MaxRenewalTotalDays} ngày.");
        }

        if (v.DueSoonRemindDays >= v.StandardLoanDays)
        {
            errors.Add(
                "Nhắc trước hạn trả tối đa (DueSoonRemindDays) phải nhỏ hơn Thời hạn mượn chuẩn (StandardLoanDays).");
        }

        return errors;
    }

    private static void CheckInt(string key, int value, int min, int max, List<string> errors)
    {
        if (value < min || value > max)
        {
            var def = Definitions.First(d => d.Key == key);
            errors.Add($"{def.DisplayName} ({key}) phải nằm trong khoảng {min} đến {max}.");
        }
    }

    public static IReadOnlyList<PolicyChange> ComputeChanges(LibraryPolicyDto oldPolicy, LibraryPolicyDto newPolicy)
    {
        var changes = new List<PolicyChange>();

        AddIfChanged("MaxActiveLoans", oldPolicy.MaxActiveLoans.ToString(ViCulture), newPolicy.MaxActiveLoans.ToString(ViCulture), oldPolicy.MaxActiveLoans != newPolicy.MaxActiveLoans, changes);
        AddIfChanged("MaxRenewals", oldPolicy.MaxRenewals.ToString(ViCulture), newPolicy.MaxRenewals.ToString(ViCulture), oldPolicy.MaxRenewals != newPolicy.MaxRenewals, changes);
        AddIfChanged("RenewalExtensionDays", oldPolicy.RenewalExtensionDays.ToString(ViCulture), newPolicy.RenewalExtensionDays.ToString(ViCulture), oldPolicy.RenewalExtensionDays != newPolicy.RenewalExtensionDays, changes);
        AddIfChanged("StandardLoanDays", oldPolicy.StandardLoanDays.ToString(ViCulture), newPolicy.StandardLoanDays.ToString(ViCulture), oldPolicy.StandardLoanDays != newPolicy.StandardLoanDays, changes);
        AddIfChanged("MaxActiveReservations", oldPolicy.MaxActiveReservations.ToString(ViCulture), newPolicy.MaxActiveReservations.ToString(ViCulture), oldPolicy.MaxActiveReservations != newPolicy.MaxActiveReservations, changes);
        AddIfChanged("ReservationHoldHours", oldPolicy.ReservationHoldHours.ToString(ViCulture), newPolicy.ReservationHoldHours.ToString(ViCulture), oldPolicy.ReservationHoldHours != newPolicy.ReservationHoldHours, changes);
        AddIfChanged("ReservationHandoverHoldHours", oldPolicy.ReservationHandoverHoldHours.ToString(ViCulture), newPolicy.ReservationHandoverHoldHours.ToString(ViCulture), oldPolicy.ReservationHandoverHoldHours != newPolicy.ReservationHandoverHoldHours, changes);
        AddIfChanged("FineDailyRate", FormatMoney(oldPolicy.FineDailyRate), FormatMoney(newPolicy.FineDailyRate), oldPolicy.FineDailyRate != newPolicy.FineDailyRate, changes);
        AddIfChanged("FineCapMultiplier", FormatMultiplier(oldPolicy.FineCapMultiplier), FormatMultiplier(newPolicy.FineCapMultiplier), oldPolicy.FineCapMultiplier != newPolicy.FineCapMultiplier, changes);
        AddIfChanged("FinePaymentDueDays", oldPolicy.FinePaymentDueDays.ToString(ViCulture), newPolicy.FinePaymentDueDays.ToString(ViCulture), oldPolicy.FinePaymentDueDays != newPolicy.FinePaymentDueDays, changes);
        AddIfChanged("FineGraceDays", oldPolicy.FineGraceDays.ToString(ViCulture), newPolicy.FineGraceDays.ToString(ViCulture), oldPolicy.FineGraceDays != newPolicy.FineGraceDays, changes);
        AddIfChanged("DueSoonRemindDays", oldPolicy.DueSoonRemindDays.ToString(ViCulture), newPolicy.DueSoonRemindDays.ToString(ViCulture), oldPolicy.DueSoonRemindDays != newPolicy.DueSoonRemindDays, changes);

        return changes;
    }

    private static void AddIfChanged(string key, string oldVal, string newVal, bool changed, List<PolicyChange> changes)
    {
        if (!changed) return;
        var def = Definitions.First(d => d.Key == key);
        changes.Add(new PolicyChange(def.Key, def.DisplayName, oldVal, newVal, def.Unit));
    }

    public static string FormatMoney(decimal amount) =>
        string.Format(ViCulture, "{0:N0}đ", amount);

    public static string FormatMultiplier(decimal multiplier) =>
        $"{multiplier.ToString("0.##", ViCulture)} lần";

    public static string FormatChangeLine(PolicyChange c)
    {
        if (c.Key is "FineDailyRate" or "FineCapMultiplier" || string.IsNullOrWhiteSpace(c.Unit))
        {
            return $"- {c.DisplayName}: {c.OldValue} -> {c.NewValue}";
        }

        return $"- {c.DisplayName}: {c.OldValue} -> {c.NewValue} {c.Unit}";
    }
}

