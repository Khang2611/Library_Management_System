using Library.Modules.Core.Billing.Contracts;
using Library.Modules.Core.Billing.Features.IssueFine;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;

namespace Library.Modules.Core.Billing.Features.EventHandlers;

public class IncidentReportedEventHandler : INotificationHandler<IncidentReportedEvent>
{
    private readonly ISender _sender;
    private readonly IClock _clock;

    public IncidentReportedEventHandler(ISender sender, IClock clock)
    {
        _sender = sender;
        _clock = clock;
    }

    public async Task Handle(IncidentReportedEvent notification, CancellationToken ct)
    {
        if (notification.CompensationAmount <= 0 || notification.AccountId <= 0) return;

        var policy = await _sender.Send(new GetLibraryPolicyQuery(), ct);
        var paymentDueDate = _clock.Today().AddDays(policy.FinePaymentDueDays);

        var issueFineReq = new IssueFineRequest(
            notification.AccountId,
            notification.LoanSlipDetailId,
            notification.IncidentId,
            FineType.Compensation,
            notification.CompensationAmount,
            paymentDueDate
        );

        await _sender.Send(issueFineReq, ct);
    }
}
