using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Shared.Events;

namespace Library.Modules.Core.Policy.Services;

public static class PolicyDisplayHelper
{
    public const string StatusDraft = "Chưa phát hành";
    public const string StatusCancelled = "Đã hủy";
    public const string StatusScheduled = "Đã lên lịch";
    public const string StatusActive = "Đang áp dụng";
    public const string StatusSuperseded = "Đã thay thế";

    public static string ComputeDisplayStatus(
        PolicyVersion version,
        DateOnly today,
        int? currentActiveVersionId)
    {
        return version.Status switch
        {
            PolicyVersionStatus.Draft => StatusDraft,
            PolicyVersionStatus.Cancelled => StatusCancelled,
            PolicyVersionStatus.Scheduled when version.EffectiveFrom > today => StatusScheduled,
            PolicyVersionStatus.Scheduled => version.Id == currentActiveVersionId ? StatusActive : StatusSuperseded,
            _ => StatusDraft
        };
    }

    public static int? FindCurrentActiveVersionId(IEnumerable<PolicyVersion> versions, DateOnly today)
    {
        return versions
            .Where(v => v.Status == PolicyVersionStatus.Scheduled && v.EffectiveFrom <= today)
            .OrderByDescending(v => v.EffectiveFrom)
            .ThenByDescending(v => v.VersionNumber)
            .Select(v => (int?)v.Id)
            .FirstOrDefault();
    }

    public static IReadOnlyList<PolicyChange> ComputeChangesAgainstPrevious(
        PolicyVersion target,
        IEnumerable<PolicyVersion> scheduledVersions)
    {
        var previous = scheduledVersions
            .Where(v => v.Status == PolicyVersionStatus.Scheduled
                     && v.Id != target.Id
                     && v.EffectiveFrom <= target.EffectiveFrom)
            .OrderByDescending(v => v.EffectiveFrom)
            .ThenByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        if (previous is null)
        {
            return [];
        }

        return PolicyParameterCatalog.ComputeChanges(previous.ToDto(), target.ToDto());
    }
}

