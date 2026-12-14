using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Shared.Events;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Policy.Services;

public static class PolicyScheduleValidator
{
    public static async Task<(bool Ok, string? Error, IReadOnlyList<PolicyChange> Changes)> ValidateForScheduleAsync(
        PolicyDbContext db,
        int targetVersionId,
        DateOnly newEffectiveFrom,
        string reason,
        PolicyParameterValues values,
        LibraryPolicyDto candidateDto,
        DateOnly today,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
        {
            return (false, "Lý do thay đổi là bắt buộc và không vượt quá 500 ký tự.", []);
        }

        var paramErrors = PolicyParameterCatalog.Validate(values);
        if (paramErrors.Count > 0)
        {
            return (false, string.Join(" ", paramErrors), []);
        }

        var minEffectiveDate = today.AddDays(PolicyParameterCatalog.MinNoticeDays);
        if (newEffectiveFrom < minEffectiveDate)
        {
            return (false,
                $"Ngày hiệu lực phải từ {minEffectiveDate:dd/MM/yyyy} trở đi (báo trước tối thiểu {PolicyParameterCatalog.MinNoticeDays} ngày).",
                []);
        }

        var otherScheduled = await db.PolicyVersions
            .AsNoTracking()
            .Where(v => v.Status == PolicyVersionStatus.Scheduled && v.Id != targetVersionId)
            .OrderBy(v => v.EffectiveFrom)
            .ToListAsync(ct);

        if (otherScheduled.Any(v => v.EffectiveFrom > today))
        {
            return (false,
                "Hiện đã có một phiên bản khác đang chờ áp dụng. Vui lòng chỉnh sửa hoặc hủy phiên bản đang chờ trước.",
                []);
        }

        if (otherScheduled.Any(v => v.EffectiveFrom >= newEffectiveFrom))
        {
            return (false,
                "Ngày hiệu lực phải lớn hơn ngày hiệu lực của mọi phiên bản đã lên lịch trước đó.",
                []);
        }

        var baseline = otherScheduled
            .Where(v => v.EffectiveFrom <= newEffectiveFrom)
            .OrderByDescending(v => v.EffectiveFrom)
            .ThenByDescending(v => v.VersionNumber)
            .Select(v => v.ToDto())
            .FirstOrDefault() ?? PolicyParameterCatalog.DefaultPolicy;

        var changes = PolicyParameterCatalog.ComputeChanges(baseline, candidateDto);
        if (changes.Count == 0)
        {
            return (false, "Không có thay đổi nào so với quy định hiện hành.", []);
        }

        return (true, null, changes);
    }
}

