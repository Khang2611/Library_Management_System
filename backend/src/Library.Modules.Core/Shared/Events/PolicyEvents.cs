using MediatR;

namespace Library.Modules.Core.Shared.Events;

public sealed record PolicyChange(
    string Key,
    string DisplayName,
    string OldValue,
    string NewValue,
    string Unit
);

public sealed record LibraryPolicyScheduledEvent(
    int VersionId,
    int VersionNumber,
    DateOnly EffectiveFrom,
    IReadOnlyList<PolicyChange> Changes,
    bool IsUpdate
) : INotification;

public sealed record LibraryPolicyCancelledEvent(
    int VersionId,
    DateOnly EffectiveFrom
) : INotification;

public sealed record LibraryPolicyAppliedEvent(
    int VersionId,
    int VersionNumber,
    DateOnly EffectiveFrom,
    IReadOnlyList<PolicyChange> Changes
) : INotification;

