using CinemaTicket.Application.Cqrs;
using CinemaTicket.Application.Results;
using FluentValidation;
using Scheduling.Contracts;

namespace Booking.Application;

public enum ScreeningEventProcessingOutcome
{
    Applied = 0,
    Duplicate = 1
}

/// <summary>Persistence boundary that atomically claims the Inbox message and initializes inventory.</summary>
public interface IBookingScreeningEventStore
{
    Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync(ScreeningCreatedV1 message, CancellationToken cancellationToken);
}

public sealed record ProcessScreeningCreatedCommand(ScreeningCreatedV1 Message) : ICommand<ScreeningEventProcessingOutcome>;

public sealed class ProcessScreeningCreatedValidator : AbstractValidator<ProcessScreeningCreatedCommand>
{
    public ProcessScreeningCreatedValidator()
    {
        RuleFor(x => x.Message).NotNull().WithErrorCode("Booking.ScreeningEvent.Required");
        When(x => x.Message is not null, () =>
        {
            RuleFor(x => x.Message.MessageId).NotEmpty().WithErrorCode("Booking.ScreeningEvent.MessageId.Required");
            RuleFor(x => x.Message.OccurredAtUtc).Must(x => x != default && x.Offset == TimeSpan.Zero)
                .WithMessage("A UTC occurrence time is required.").WithErrorCode("Booking.ScreeningEvent.OccurredAtUtc.Invalid");
            RuleFor(x => x.Message.CorrelationId).Must(x => x is null || x != Guid.Empty)
                .WithErrorCode("Booking.ScreeningEvent.CorrelationId.Invalid");
            RuleFor(x => x.Message.CausationId).Must(x => x is null || x != Guid.Empty)
                .WithErrorCode("Booking.ScreeningEvent.CausationId.Invalid");
            RuleFor(x => x.Message.ScreeningId).NotEmpty().WithErrorCode("Booking.ScreeningEvent.ScreeningId.Required");
            RuleFor(x => x.Message.LayoutVersion).GreaterThan(0).WithErrorCode("Booking.ScreeningEvent.LayoutVersion.Invalid");
            RuleFor(x => x.Message.Seats).Cascade(CascadeMode.Stop)
                .NotNull().WithErrorCode("Booking.ScreeningEvent.Seats.Required")
                .Must(seats => seats.Count > 0).WithErrorCode("Booking.ScreeningEvent.Seats.Empty")
                .Must(seats => seats.All(seat => seat is not null && seat.SeatId != Guid.Empty && seat.Row > 0 && seat.Position > 0 &&
                    !string.IsNullOrWhiteSpace(seat.Number) && !string.IsNullOrWhiteSpace(seat.Category)))
                .WithErrorCode("Booking.ScreeningEvent.Seats.Invalid")
                .Must(seats => seats.Select(seat => seat.SeatId).Distinct().Count() == seats.Count)
                .WithErrorCode("Booking.ScreeningEvent.Seats.Duplicate");
        });
    }
}

public sealed class ProcessScreeningCreatedHandler(IBookingScreeningEventStore store)
    : ICommandHandler<ProcessScreeningCreatedCommand, ScreeningEventProcessingOutcome>
{
    public Task<Result<ScreeningEventProcessingOutcome>> HandleAsync(
        ProcessScreeningCreatedCommand command, CancellationToken cancellationToken) =>
        store.ProcessAsync(command.Message, cancellationToken);
}
