using MediatR;

namespace Library.Modules.Core.Shared.Events;

public record ReservationExpiredEvent(
    long ReservationId,
    int AccountId,
    int? BookId = null
) : INotification;