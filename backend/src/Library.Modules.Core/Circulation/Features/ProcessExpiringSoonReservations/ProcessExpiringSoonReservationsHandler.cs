using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.ProcessExpiringSoonReservations;

/// <summary>
/// Quét các yêu cầu đặt mượn đang sẵn sàng (Ready) sắp hết hạn giữ sách và phát sự kiện ReservationExpiringSoonEvent.
/// </summary>
public sealed class ProcessExpiringSoonReservationsHandler : IRequestHandler<ProcessExpiringSoonReservationsCommand, int>
{
    private readonly CirculationDbContext _db;
    private readonly IMediator _mediator;
    private readonly ISender _sender;

    public ProcessExpiringSoonReservationsHandler(
        CirculationDbContext db,
        IMediator mediator,
        ISender sender)
    {
        _db = db;
        _mediator = mediator;
        _sender = sender;
    }

    public async Task<int> Handle(ProcessExpiringSoonReservationsCommand request, CancellationToken ct)
    {
        var policy = await _sender.Send(new GetLibraryPolicyQuery(), ct);
        var windowHours = Math.Min(12, Math.Max(1, policy.ReservationHoldHours / 2));

        var now = DateTime.UtcNow;
        var deadline = now.AddHours(windowHours);

        var expiringSoon = await _db.Reservations
            .Where(r => r.Status == ReservationStatus.Ready
                     && r.ExpiresAt != null
                     && r.ExpiresAt > now
                     && r.ExpiresAt <= deadline)
            .ToListAsync(ct);

        foreach (var res in expiringSoon)
        {
            await _mediator.Publish(new ReservationExpiringSoonEvent(
                res.Id,
                res.AccountId,
                res.BookCopyId,
                res.ExpiresAt!.Value), ct);
        }

        return expiringSoon.Count;
    }
}
