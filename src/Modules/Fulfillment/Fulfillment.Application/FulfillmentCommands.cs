using CinemaTicket.Application;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Application.Results;
using Fulfillment.Domain;
using Microsoft.Extensions.DependencyInjection;
using Payments.Contracts;
using Ticketing.Contracts;

namespace Fulfillment.Application;

public sealed record ObserveFulfillmentSignal(Guid MessageId, Guid ReservationId, Guid? PaymentId,
    FulfillmentSignalKind Kind, byte[] Fingerprint) : ICommand<bool>;

public sealed record RunNextFulfillmentEffect(Guid Owner, TimeSpan Lease) : ICommand<Guid>;

public sealed record FulfillmentClaim(Guid ReservationId, Guid PaymentId, Guid OperationId,
    FulfillmentEffect Effect, Guid Owner, long Fence);

public interface IFulfillmentStore
{
    Task<Result<bool>> ObserveAsync(ObserveFulfillmentSignal signal, CancellationToken token);
    Task<FulfillmentClaim?> ClaimAsync(Guid owner, TimeSpan lease, CancellationToken token);
    Task FinishAsync(FulfillmentClaim claim, FulfillmentWorkOutcome outcome, CancellationToken token);
}

public sealed class ObserveFulfillmentSignalHandler(IFulfillmentStore store) : ICommandHandler<ObserveFulfillmentSignal, bool>
{
    public Task<Result<bool>> HandleAsync(ObserveFulfillmentSignal command, CancellationToken cancellationToken) =>
        store.ObserveAsync(command, cancellationToken);
}

public sealed class RunNextFulfillmentEffectHandler(IFulfillmentStore store, ITicketIssuer tickets, IPaymentRefunds refunds)
    : ICommandHandler<RunNextFulfillmentEffect, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RunNextFulfillmentEffect command, CancellationToken cancellationToken)
    {
        var claim = await store.ClaimAsync(command.Owner, command.Lease, cancellationToken);
        if (claim is null)
            return Result<Guid>.Success(Guid.Empty);

        var outcome = claim.Effect switch
        {
            FulfillmentEffect.IssueTickets => await IssueAsync(claim, cancellationToken),
            FulfillmentEffect.RefundPayment => await RefundAsync(claim, cancellationToken),
            _ => throw new InvalidOperationException("The claimed fulfillment operation is unsupported.")
        };
        await store.FinishAsync(claim, outcome, cancellationToken);
        return Result<Guid>.Success(claim.OperationId);
    }

    private async Task<FulfillmentWorkOutcome> IssueAsync(FulfillmentClaim claim, CancellationToken token) =>
        (await tickets.IssueAsync(claim.OperationId, claim.ReservationId, claim.PaymentId, token)) switch
        {
            TicketIssuanceOutcome.Issued or TicketIssuanceOutcome.AlreadyIssued => FulfillmentWorkOutcome.Completed,
            TicketIssuanceOutcome.Rejected or TicketIssuanceOutcome.Conflict => FulfillmentWorkOutcome.Rejected,
            _ => throw new InvalidOperationException("Unexpected ticket issuance outcome.")
        };

    private async Task<FulfillmentWorkOutcome> RefundAsync(FulfillmentClaim claim, CancellationToken token) =>
        (await refunds.RefundAsync(claim.OperationId, claim.PaymentId, claim.ReservationId, token)) switch
        {
            PaymentRefundOutcome.Refunded => FulfillmentWorkOutcome.Completed,
            PaymentRefundOutcome.Retry => FulfillmentWorkOutcome.Retry,
            PaymentRefundOutcome.Rejected => FulfillmentWorkOutcome.Rejected,
            _ => throw new InvalidOperationException("Unexpected payment refund outcome.")
        };
}

public static class FulfillmentApplicationRegistration
{
    public static IServiceCollection AddFulfillmentApplication(this IServiceCollection services)
    {
        services.AddCommandHandler<ObserveFulfillmentSignal, bool, ObserveFulfillmentSignalHandler>();
        services.AddCommandHandler<RunNextFulfillmentEffect, Guid, RunNextFulfillmentEffectHandler>();
        return services;
    }
}
