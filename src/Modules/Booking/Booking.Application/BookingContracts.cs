using Booking.Contracts;
using Booking.Domain;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Application.Results;
using FluentValidation;
using Scheduling.Contracts;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Booking.Application;

public sealed record InventorySeatDto(Guid SeatId, string Number, int Row, int Position, string Category, SeatAvailability Availability);
public sealed record InventoryDto(Guid ScreeningId, int LayoutVersion, IReadOnlyList<InventorySeatDto> Seats);
public sealed record ReservationDto(Guid Id, Guid ScreeningId, IReadOnlyList<Guid> SeatIds,
    DateTimeOffset CreatedAtUtc, DateTimeOffset ExpiresAtUtc, ReservationStatus Status);

/// <summary>Stable operation identity and canonical request fingerprint format for reservation creation.</summary>
public static class ReservationIdempotency
{
    public const string Operation = "Booking.Reservations.Create";
    public const short FingerprintVersion = 1;
    public const int MaximumKeyLength = 64;

    private static readonly byte[] DomainSeparator = Encoding.ASCII.GetBytes("CinemaTicket.Booking.Reservations.Create\0");

    public static bool IsValidKey(string? key)
    {
        if (key is null || key.Length is < 1 or > MaximumKeyLength) return false;
        foreach (var character in key)
        {
            if (!(character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '~' or '-'))
                return false;
        }
        return true;
    }

    /// <summary>
    /// SHA-256 over ASCII domain separator (including NUL), short version in big-endian,
    /// screening Guid in lowercase N format (32 ASCII hex bytes), seat count as a 4-byte
    /// big-endian integer, then each seat Guid in lowercase N format (32 ASCII hex bytes),
    /// sorted ordinally. This makes Guid encoding explicit and seat order irrelevant.
    /// </summary>
    public static byte[] ComputeFingerprint(Guid screeningId, IReadOnlyList<Guid> seatIds)
    {
        ArgumentNullException.ThrowIfNull(seatIds);
        var orderedSeats = seatIds.Select(id => id.ToString("N")).Order(StringComparer.Ordinal).ToArray();
        var input = new byte[DomainSeparator.Length + sizeof(short) + 32 + sizeof(int) + orderedSeats.Length * 32];
        var offset = 0;
        DomainSeparator.CopyTo(input, offset);
        offset += DomainSeparator.Length;
        BinaryPrimitives.WriteInt16BigEndian(input.AsSpan(offset, sizeof(short)), FingerprintVersion);
        offset += sizeof(short);
        Encoding.ASCII.GetBytes(screeningId.ToString("N"), input.AsSpan(offset, 32));
        offset += 32;
        BinaryPrimitives.WriteInt32BigEndian(input.AsSpan(offset, sizeof(int)), orderedSeats.Length);
        offset += sizeof(int);
        foreach (var seat in orderedSeats)
        {
            Encoding.ASCII.GetBytes(seat, input.AsSpan(offset, 32));
            offset += 32;
        }
        return SHA256.HashData(input);
    }
}

public interface IBookingStore
{
    Task<Result> InitializeAsync(ScreeningSnapshot snapshot, CancellationToken token);
    Task<InventoryDto?> GetInventoryAsync(Guid screeningId, CancellationToken token);
    Task<Result<ReservationDto>> ReserveAsync(Guid screeningId, string actorId, string idempotencyKey, IReadOnlyList<Guid> seatIds, CancellationToken token);
    Task<ReservationDto?> GetReservationAsync(ReservationId id, string actorId, CancellationToken token);
    Task<Result<ReservationDto>> ConfirmAsync(ReservationId id, Guid? paymentId, CancellationToken token);
}

public interface IReservationExpiration
{
    Task<bool> ExpireNextAsync(CancellationToken token);
}

public sealed record InitializeInventoryCommand(Guid ScreeningId) : ICommand<InventoryDto>;
public sealed record GetInventoryQuery(Guid ScreeningId) : IQuery<InventoryDto>;
public sealed record CreateReservationCommand(Guid ScreeningId, string ActorId, string? IdempotencyKey, IReadOnlyList<Guid>? SeatIds) : ICommand<ReservationDto>;
public sealed record GetReservationQuery(Guid ReservationId, string ActorId) : IQuery<ReservationDto>;

public sealed class CreateReservationValidator : AbstractValidator<CreateReservationCommand>
{
    public CreateReservationValidator()
    {
        RuleFor(x => x.ScreeningId).NotEmpty().WithErrorCode("Booking.ScreeningId.Required");
        RuleFor(x => x.ActorId).Must(Reservation.IsValidActorId)
            .WithMessage("A valid actor id is required.").WithErrorCode("Booking.ActorId.Invalid");
        RuleFor(x => x.IdempotencyKey).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("An idempotency key is required.").WithErrorCode("Booking.IdempotencyKey.Required")
            .Must(ReservationIdempotency.IsValidKey).WithMessage("The idempotency key format is invalid.").WithErrorCode("Booking.IdempotencyKey.Invalid");
        RuleFor(x => x.SeatIds).Cascade(CascadeMode.Stop)
            .NotNull().WithErrorCode("Booking.Seats.Required")
            .Must(ids => ids is { Count: >= 1 and <= Reservation.MaximumSeatCount })
                .WithMessage($"Select between 1 and {Reservation.MaximumSeatCount} seats.").WithErrorCode("Booking.Seats.CountInvalid")
            .Must(ids => ids!.All(id => id != Guid.Empty)).WithMessage("Seat ids must not be empty.").WithErrorCode("Booking.Seats.Invalid")
            .Must(ids => ids!.Distinct().Count() == ids!.Count).WithMessage("Seat ids must be unique.").WithErrorCode("Booking.Seats.Duplicate");
    }
}

public sealed class InitializeInventoryHandler(IBookingStore store, IScreeningSnapshotReader screeningReader)
    : ICommandHandler<InitializeInventoryCommand, InventoryDto>
{
    public async Task<Result<InventoryDto>> HandleAsync(InitializeInventoryCommand command, CancellationToken cancellationToken)
    {
        if (command.ScreeningId == Guid.Empty) return Result<InventoryDto>.Failure(new Error("Booking.ScreeningId.Required", "A screening id is required.", ErrorType.Validation));
        var snapshot = await screeningReader.FindAsync(command.ScreeningId, cancellationToken);
        if (snapshot is null) return Result<InventoryDto>.Failure(new Error("Booking.Screening.NotFound", "Screening was not found.", ErrorType.NotFound));
        var initialized = await store.InitializeAsync(snapshot, cancellationToken);
        if (initialized.IsFailure) return Result<InventoryDto>.Failure(initialized.Error!);
        var inventory = await store.GetInventoryAsync(command.ScreeningId, cancellationToken);
        return inventory is null
            ? Result<InventoryDto>.Failure(new Error("Booking.Inventory.Unavailable", "Screening inventory could not be loaded.", ErrorType.Unavailable))
            : Result<InventoryDto>.Success(inventory);
    }
}

public sealed class GetInventoryHandler(IBookingStore store) : IQueryHandler<GetInventoryQuery, InventoryDto>
{
    public async Task<Result<InventoryDto>> HandleAsync(GetInventoryQuery query, CancellationToken cancellationToken)
    {
        if (query.ScreeningId == Guid.Empty) return Result<InventoryDto>.Failure(new Error("Booking.ScreeningId.Required", "A screening id is required.", ErrorType.Validation));
        var inventory = await store.GetInventoryAsync(query.ScreeningId, cancellationToken);
        return inventory is null ? Result<InventoryDto>.Failure(new Error("Booking.Inventory.NotInitialized", "Screening inventory was not found.", ErrorType.NotFound)) : Result<InventoryDto>.Success(inventory);
    }
}

public sealed class CreateReservationHandler(IBookingStore store) : ICommandHandler<CreateReservationCommand, ReservationDto>
{
    public Task<Result<ReservationDto>> HandleAsync(CreateReservationCommand command, CancellationToken cancellationToken) =>
        store.ReserveAsync(command.ScreeningId, command.ActorId, command.IdempotencyKey!, command.SeatIds ?? [], cancellationToken);
}

public sealed class GetReservationHandler(IBookingStore store) : IQueryHandler<GetReservationQuery, ReservationDto>
{
    public async Task<Result<ReservationDto>> HandleAsync(GetReservationQuery query, CancellationToken cancellationToken)
    {
        if (query.ReservationId == Guid.Empty) return Result<ReservationDto>.Failure(new Error("Booking.ReservationId.Required", "A reservation id is required.", ErrorType.Validation));
        if (!Reservation.IsValidActorId(query.ActorId)) return Result<ReservationDto>.Failure(new Error("Booking.ActorId.Invalid", "A valid actor id is required.", ErrorType.Validation));
        var reservation = await store.GetReservationAsync(ReservationId.From(query.ReservationId), query.ActorId, cancellationToken);
        return reservation is null ? Result<ReservationDto>.Failure(new Error("Booking.Reservation.NotFound", "Reservation was not found.", ErrorType.NotFound)) : Result<ReservationDto>.Success(reservation);
    }
}

public sealed class ConfirmReservationHandler(IBookingStore store) : IReservationConfirmation
{
    public Task<ReservationConfirmationResult> ConfirmAsync(Guid reservationId, CancellationToken cancellationToken) =>
        ConfirmCoreAsync(reservationId, null, cancellationToken);

    public Task<ReservationConfirmationResult> ConfirmAsync(Guid reservationId, Guid paymentId, CancellationToken cancellationToken) =>
        paymentId == Guid.Empty
            ? Task.FromResult(new ReservationConfirmationResult(reservationId, ReservationConfirmationOutcome.Rejected))
            : ConfirmCoreAsync(reservationId, paymentId, cancellationToken);

    private async Task<ReservationConfirmationResult> ConfirmCoreAsync(Guid reservationId, Guid? paymentId, CancellationToken cancellationToken)
    {
        if (reservationId == Guid.Empty) return new(reservationId, ReservationConfirmationOutcome.NotFound);
        var result = await store.ConfirmAsync(ReservationId.From(reservationId), paymentId, cancellationToken);
        if (result.IsSuccess) return new(reservationId, ReservationConfirmationOutcome.Confirmed);
        var outcome = result.Error!.Code switch
        {
            "Booking.Reservation.NotFound" => ReservationConfirmationOutcome.NotFound,
            "Booking.Reservation.Expired" => ReservationConfirmationOutcome.Expired,
            "Booking.Reservation.ConflictingPayment" => ReservationConfirmationOutcome.ConflictingPayment,
            _ => ReservationConfirmationOutcome.Rejected
        };
        return new(reservationId, outcome);
    }
}
