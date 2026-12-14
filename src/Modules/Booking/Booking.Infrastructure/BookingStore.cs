using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Booking.Application;
using Booking.Contracts;
using Booking.Domain;
using Booking.Infrastructure.Persistence;
using CinemaTicket.Infrastructure.Messaging;
using CinemaTicket.Application.Results;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Scheduling.Contracts;
using Reservation = Booking.Domain.Reservation;
using ReservationEntity = Booking.Infrastructure.Persistence.Reservation;
using ReservationIdempotencyEntity = Booking.Infrastructure.Persistence.ReservationIdempotency;
using BookingIdempotency = Booking.Application.ReservationIdempotency;

namespace Booking.Infrastructure;

internal sealed class BookingStore(BookingDbContext db, BookingPersistenceOptions options) : IBookingStore, IReservationExpiration, IReservationIdempotencyCleanup, IBookingScreeningEventStore
{
    private const string ScreeningCreatedConsumer = "Booking.InitializeScreeningInventory";
    private const short Available = (short)SeatAvailability.Available;
    private const short SeatHeld = (short)SeatAvailability.Held;
    private const short Booked = (short)SeatAvailability.Booked;
    private const short ReservationHeld = (short)ReservationStatus.Held;
    private const short Confirmed = (short)ReservationStatus.Confirmed;
    private const short Expired = (short)ReservationStatus.Expired;

    public async Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync(ScreeningCreatedV1 message, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.MessageId == Guid.Empty || message.OccurredAtUtc == default || message.OccurredAtUtc.Offset != TimeSpan.Zero ||
            message.CorrelationId == Guid.Empty || message.CausationId == Guid.Empty)
            return Result<ScreeningEventProcessingOutcome>.Failure(new Error("Booking.ScreeningEvent.Invalid", "The screening event metadata is invalid.", ErrorType.Validation));
        var snapshot = new ScreeningSnapshot(message.ScreeningId, message.LayoutVersion, message.Seats);
        var validation = ValidateSnapshot(snapshot);
        if (validation is not null) return Result<ScreeningEventProcessingOutcome>.Failure(validation);

        // Keep the V1 projection stable when adding fields to the wire contract.
        var fingerprint = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            message.MessageId,
            message.OccurredAtUtc,
            message.CorrelationId,
            message.CausationId,
            message.ScreeningId,
            message.LayoutVersion,
            Seats = message.Seats.Select(seat => new { seat.SeatId, seat.Number, seat.Row, seat.Position, seat.Category })
        }));
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO booking.inbox_messages
                (consumer, message_id, event_type, contract_version, payload_fingerprint, received_at_utc, processed_at_utc)
            VALUES ({ScreeningCreatedConsumer}, {message.MessageId}, {ScreeningCreatedV1.LogicalEventType}, {ScreeningCreatedV1.Version}, {fingerprint}, clock_timestamp(), NULL)
            ON CONFLICT (consumer, message_id) DO NOTHING
            """, token);
        if (inserted == 0)
        {
            var existing = await db.InboxMessages.AsNoTracking().SingleAsync(x => x.Consumer == ScreeningCreatedConsumer && x.MessageId == message.MessageId, token);
            if (existing.EventType != ScreeningCreatedV1.LogicalEventType || existing.ContractVersion != ScreeningCreatedV1.Version ||
                !CryptographicOperations.FixedTimeEquals(existing.PayloadFingerprint, fingerprint))
                return Result<ScreeningEventProcessingOutcome>.Failure(new Error("Booking.Inbox.IdentityConflict", "The message identity was previously used for different content.", ErrorType.Conflict));
            if (existing.ProcessedAtUtc is null)
                throw new InvalidOperationException("A committed Inbox claim is missing its completion time.");
            await transaction.CommitAsync(token);
            return Result<ScreeningEventProcessingOutcome>.Success(ScreeningEventProcessingOutcome.Duplicate);
        }

        var applied = await InitializeInventoryInTransactionAsync(snapshot, token);
        if (applied.IsFailure) return Result<ScreeningEventProcessingOutcome>.Failure(applied.Error!);
        var processed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE booking.inbox_messages SET processed_at_utc = clock_timestamp()
            WHERE consumer = {ScreeningCreatedConsumer} AND message_id = {message.MessageId} AND processed_at_utc IS NULL
            """, token);
        if (processed != 1) throw new InvalidOperationException("Inbox processing claim was not completed.");

        await transaction.CommitAsync(token);
        return Result<ScreeningEventProcessingOutcome>.Success(ScreeningEventProcessingOutcome.Applied);
    }

    private async Task<Result> InitializeInventoryInTransactionAsync(ScreeningSnapshot snapshot, CancellationToken token)
    {
        var hash = ComputeSnapshotHash(snapshot);
        var markerInserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO booking.screening_inventories (screening_id, layout_version, snapshot_hash, initialized_at_utc)
            VALUES ({snapshot.ScreeningId}, {snapshot.LayoutVersion}, {hash}, clock_timestamp())
            ON CONFLICT (screening_id) DO NOTHING
            """, token);
        if (markerInserted == 1)
        {
            db.InventorySeats.AddRange(snapshot.Seats.Select(seat => new InventorySeat
            {
                ScreeningId = snapshot.ScreeningId, SeatId = seat.SeatId, Number = seat.Number,
                Row = seat.Row, Position = seat.Position, Category = seat.Category, Availability = Available
            }));
            await SaveInsertsAsync(token);
        }
        else
        {
            var marker = await db.ScreeningInventories.AsNoTracking().SingleAsync(x => x.ScreeningId == snapshot.ScreeningId, token);
            if (marker.LayoutVersion != snapshot.LayoutVersion || !CryptographicOperations.FixedTimeEquals(marker.SnapshotHash, hash))
                return Result.Failure(new Error("Booking.Snapshot.Conflict", "The screening inventory was initialized from a different immutable snapshot.", ErrorType.Conflict));
            var count = await db.InventorySeats.CountAsync(x => x.ScreeningId == snapshot.ScreeningId, token);
            if (count != snapshot.Seats.Count) throw new InvalidOperationException("Booking inventory marker and seat rows are inconsistent.");
        }

        return Result.Success();
    }

    public async Task<Result> InitializeAsync(ScreeningSnapshot snapshot, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var validation = ValidateSnapshot(snapshot);
        if (validation is not null) return Result.Failure(validation);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        var initialized = await InitializeInventoryInTransactionAsync(snapshot, token);
        if (initialized.IsFailure) return initialized;

        await transaction.CommitAsync(token);
        return Result.Success();
    }

    public async Task<InventoryDto?> GetInventoryAsync(Guid screeningId, CancellationToken token)
    {
        var marker = await db.ScreeningInventories.AsNoTracking().SingleOrDefaultAsync(x => x.ScreeningId == screeningId, token);
        if (marker is null) return null;
        var seats = await db.InventorySeats.AsNoTracking().Where(x => x.ScreeningId == screeningId)
            .OrderBy(x => x.Row).ThenBy(x => x.Position)
            .Select(x => new InventorySeatDto(x.SeatId, x.Number, x.Row, x.Position, x.Category, (SeatAvailability)x.Availability))
            .ToArrayAsync(token);
        return new InventoryDto(screeningId, marker.LayoutVersion, seats);
    }

    public async Task<Result<ReservationDto>> ReserveAsync(Guid screeningId, string actorId, string idempotencyKey, IReadOnlyList<Guid> seatIds, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(seatIds);
        if (!BookingIdempotency.IsValidKey(idempotencyKey))
            return Result<ReservationDto>.Failure(new Error("Booking.IdempotencyKey.Invalid", "The idempotency key format is invalid.", ErrorType.Validation));
        if (screeningId == Guid.Empty || !Reservation.IsValidActorId(actorId) ||
            seatIds.Count is < 1 or > Reservation.MaximumSeatCount || seatIds.Any(x => x == Guid.Empty) || seatIds.Distinct().Count() != seatIds.Count)
            return Result<ReservationDto>.Failure(new Error("Booking.Reservation.Invalid", "Reservation details are invalid.", ErrorType.Validation));

        var orderedSeatIds = seatIds.Order().ToArray();
        var fingerprint = BookingIdempotency.ComputeFingerprint(screeningId, orderedSeatIds);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        var originalLockTimeout = await db.Database
            .SqlQueryRaw<string>("SELECT current_setting('lock_timeout') AS \"Value\"").SingleAsync(token);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", token);

        ReservationIdempotencyEntity claim;
        try
        {
            claim = await AcquireIdempotencyClaimAsync(actorId, idempotencyKey, fingerprint, token);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.LockNotAvailable)
        {
            token.ThrowIfCancellationRequested();
            return Result<ReservationDto>.Failure(new Error("Booking.Idempotency.Busy", "The idempotency request is currently busy. Retry shortly.", ErrorType.Unavailable));
        }
        if (claim.FingerprintVersion != BookingIdempotency.FingerprintVersion || !CryptographicOperations.FixedTimeEquals(claim.RequestFingerprint, fingerprint))
            return Result<ReservationDto>.Failure(new Error("Booking.Idempotency.FingerprintMismatch", "The idempotency key was already used for a different request.", ErrorType.Conflict));
        if (claim.CompletedAtUtc is not null)
            return Result<ReservationDto>.Success(new ReservationDto(claim.ReservationId!.Value, claim.ScreeningId!.Value, claim.SeatIds!, claim.OriginalCreatedAtUtc!.Value, claim.OriginalExpiresAtUtc!.Value, ReservationStatus.Held));

        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('lock_timeout', {originalLockTimeout}, true)", token);
        var lockedSeats = await db.InventorySeats.FromSqlInterpolated($"""
            SELECT screening_id, seat_id, number, row_number, position, category, availability, current_reservation_id
            FROM booking.inventory_seats
            WHERE screening_id = {screeningId} AND seat_id = ANY ({orderedSeatIds})
            ORDER BY seat_id
            FOR NO KEY UPDATE
            """).AsNoTracking().ToListAsync(token);

        if (lockedSeats.Count != orderedSeatIds.Length || lockedSeats.Any(x => x.Availability != Available))
            return Result<ReservationDto>.Failure(new Error("Booking.Seats.Unavailable", "One or more requested seats are unavailable.", ErrorType.Conflict));

        var now = ToPostgresPrecision(await ReadDatabaseClockAsync(token));
        var expiresAt = ToPostgresPrecision(now.Add(options.ReservationDuration));
        var hold = Reservation.Hold(ReservationId.New(), screeningId, actorId, orderedSeatIds, now, expiresAt);
        var reservationId = hold.Id.Value;
        db.Reservations.Add(new ReservationEntity
        {
            Id = reservationId,
            ScreeningId = hold.ScreeningId,
            ActorId = hold.ActorId,
            CreatedAtUtc = hold.CreatedAtUtc,
            ExpiresAtUtc = hold.ExpiresAtUtc,
            Status = (short)hold.Status
        });
        db.ReservationSeats.AddRange(orderedSeatIds.Select(seatId => new ReservationSeat { ScreeningId = screeningId, ReservationId = reservationId, SeatId = seatId }));
        await SaveInsertsAsync(token);

        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE booking.inventory_seats
            SET availability = {SeatHeld}, current_reservation_id = {reservationId}
            WHERE screening_id = {screeningId} AND seat_id = ANY ({orderedSeatIds})
              AND availability = {Available} AND current_reservation_id IS NULL
            """, token);
        if (changed != orderedSeatIds.Length)
            return Result<ReservationDto>.Failure(new Error("Booking.Seats.Unavailable", "One or more requested seats are unavailable.", ErrorType.Conflict));

        var completed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE booking.reservation_idempotency
            SET completed_at_utc = clock_timestamp(), reservation_id = {reservationId}, screening_id = {screeningId},
                seat_ids = {orderedSeatIds}, original_created_at_utc = {hold.CreatedAtUtc}, original_expires_at_utc = {hold.ExpiresAtUtc}
            WHERE actor_id = {actorId} AND operation = {BookingIdempotency.Operation} AND idempotency_key = {idempotencyKey}
              AND completed_at_utc IS NULL
            """, token);
        if (completed != 1) throw new InvalidOperationException("Idempotency completion lost its transactional claim.");

        var createdEvent = new ReservationCreatedV1(Guid.CreateVersion7(), hold.CreatedAtUtc, reservationId, null,
            reservationId, screeningId, orderedSeatIds, hold.ExpiresAtUtc);
        db.Set<OutboxMessage>().Add(OutboxMessage.Create(createdEvent.MessageId, ReservationCreatedV1.LogicalEventType,
            ReservationCreatedV1.Version, createdEvent.OccurredAtUtc, createdEvent.CorrelationId!.Value, null, createdEvent));
        await SaveInsertsAsync(token);

        await transaction.CommitAsync(token);
        return Result<ReservationDto>.Success(ToDto(hold));
    }

    public async Task<ReservationDto?> GetReservationAsync(ReservationId id, string actorId, CancellationToken token)
    {
        var reservation = await db.Reservations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id.Value && x.ActorId == actorId, token);
        if (reservation is null) return null;
        var seatIds = await db.ReservationSeats.AsNoTracking().Where(x => x.ReservationId == id.Value && x.ScreeningId == reservation.ScreeningId)
            .OrderBy(x => x.SeatId).Select(x => x.SeatId).ToArrayAsync(token);
        return ToDto(Rehydrate(reservation, seatIds));
    }

    public async Task<Result<ReservationDto>> ConfirmAsync(ReservationId id, Guid? paymentId, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        var reservation = await db.Reservations.FromSqlInterpolated($"""
            SELECT id, screening_id, actor_id, created_at_utc, expires_at_utc, status, confirming_payment_id
            FROM booking.reservations WHERE id = {id.Value}
            FOR UPDATE
            """).AsNoTracking().SingleOrDefaultAsync(token);
        if (reservation is null) return Result<ReservationDto>.Failure(ReservationNotFound());

        if (reservation.Status == Expired)
            return Result<ReservationDto>.Failure(new Error("Booking.Reservation.Expired", "The reservation has expired.", ErrorType.Conflict));
        if (reservation.Status == Confirmed && paymentId.HasValue)
        {
            if (reservation.ConfirmingPaymentId != paymentId)
                return PaymentConflict();

            var confirmedSeats = await db.ReservationSeats.AsNoTracking().Where(x => x.ReservationId == id.Value)
                .OrderBy(x => x.SeatId).Select(x => x.SeatId).ToArrayAsync(token);
            return Result<ReservationDto>.Success(ToDto(Rehydrate(reservation, confirmedSeats)));
        }
        if (reservation.Status != ReservationHeld)
            return Result<ReservationDto>.Failure(new Error("Booking.Reservation.NotConfirmable", "The reservation is no longer eligible for confirmation.", ErrorType.Conflict));

        var lockedSeats = await LockReservationSeatsAsync(reservation, token);
        var seatIds = lockedSeats.Select(x => x.SeatId).ToArray();
        var hold = Rehydrate(reservation, seatIds);
        var now = await ReadDatabaseClockAsync(token);
        if (!hold.TryConfirm(now))
            return Result<ReservationDto>.Failure(new Error("Booking.Reservation.Expired", "The reservation has expired.", ErrorType.Conflict));
        if (lockedSeats.Any(x => x.Availability != SeatHeld || x.CurrentReservationId != reservation.Id))
            throw new InvalidOperationException("Reservation seat ownership is inconsistent during confirmation.");

        int reservationChanged;
        try
        {
            reservationChanged = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE booking.reservations SET status = {Confirmed}, confirming_payment_id = {paymentId}
                WHERE id = {reservation.Id} AND status = {ReservationHeld} AND expires_at_utc > {now}
                """, token);
        }
        catch (Npgsql.PostgresException exception) when (exception.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation &&
            exception.ConstraintName == "ux_reservations_confirming_payment")
        {
            return PaymentConflict();
        }
        var seatsChanged = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE booking.inventory_seats SET availability = {Booked}
            WHERE screening_id = {reservation.ScreeningId} AND seat_id = ANY ({seatIds})
              AND current_reservation_id = {reservation.Id} AND availability = {SeatHeld}
            """, token);
        if (reservationChanged != 1 || seatsChanged != lockedSeats.Count)
            throw new InvalidOperationException("Reservation confirmation lost its locked state transition.");

        await transaction.CommitAsync(token);
        return Result<ReservationDto>.Success(ToDto(hold));
    }

    private static Result<ReservationDto> PaymentConflict() => Result<ReservationDto>.Failure(
        new Error("Booking.Reservation.ConflictingPayment", "This payment cannot confirm the reservation.", ErrorType.Conflict));

    public async Task<bool> ExpireNextAsync(CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        var candidates = await db.Reservations.FromSqlRaw("""
            SELECT id, screening_id, actor_id, created_at_utc, expires_at_utc, status, confirming_payment_id
            FROM booking.reservations
            WHERE status = 0 AND expires_at_utc <= statement_timestamp()
            ORDER BY expires_at_utc, id
            LIMIT 1
            FOR UPDATE SKIP LOCKED
            """).AsNoTracking().ToListAsync(token);
        if (candidates.Count == 0)
        {
            await transaction.CommitAsync(token);
            return false;
        }

        var reservation = candidates[0];
        var lockedSeats = await LockReservationSeatsAsync(reservation, token);
        var seatIds = lockedSeats.Select(x => x.SeatId).ToArray();
        var hold = Rehydrate(reservation, seatIds);
        var now = await ReadDatabaseClockAsync(token);
        if (!hold.TryExpire(now))
        {
            await transaction.CommitAsync(token);
            return false;
        }
        if (lockedSeats.Any(x => x.Availability != SeatHeld || x.CurrentReservationId != reservation.Id))
            throw new InvalidOperationException("Reservation seat ownership is inconsistent during expiration.");

        var reservationChanged = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE booking.reservations SET status = {Expired}
            WHERE id = {reservation.Id} AND status = {ReservationHeld} AND expires_at_utc <= {now}
            """, token);
        var seatsChanged = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE booking.inventory_seats SET availability = {Available}, current_reservation_id = NULL
            WHERE screening_id = {reservation.ScreeningId} AND seat_id = ANY ({seatIds})
              AND current_reservation_id = {reservation.Id} AND availability = {SeatHeld}
            """, token);
        if (reservationChanged != 1 || seatsChanged != lockedSeats.Count)
            throw new InvalidOperationException("Reservation expiration lost its locked state transition.");

        var expiredEvent = new ReservationExpiredV1(Guid.CreateVersion7(), now, reservation.Id, null,
            reservation.Id, reservation.ScreeningId, seatIds);
        db.Set<OutboxMessage>().Add(OutboxMessage.Create(expiredEvent.MessageId, ReservationExpiredV1.LogicalEventType,
            ReservationExpiredV1.Version, now, expiredEvent.CorrelationId!.Value, null, expiredEvent));
        await SaveInsertsAsync(token);

        await transaction.CommitAsync(token);
        return true;
    }

    public Task<int> DeleteExpiredAsync(int batchSize, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, BookingExpirationSettings.MaximumBatchSize);
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            WITH victims AS (
                SELECT actor_id, operation, idempotency_key
                FROM booking.reservation_idempotency
                WHERE completed_at_utc < statement_timestamp() - interval '24 hours'
                ORDER BY completed_at_utc, actor_id, operation, idempotency_key
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
            )
            DELETE FROM booking.reservation_idempotency AS target
            USING victims
            WHERE target.actor_id = victims.actor_id AND target.operation = victims.operation
              AND target.idempotency_key = victims.idempotency_key
            """, token);
    }

    private Task<List<InventorySeat>> LockReservationSeatsAsync(ReservationEntity reservation, CancellationToken token) =>
        db.InventorySeats.FromSqlInterpolated($"""
            SELECT seat.screening_id, seat.seat_id, seat.number, seat.row_number, seat.position, seat.category,
                   seat.availability, seat.current_reservation_id
            FROM booking.inventory_seats AS seat
            INNER JOIN booking.reservation_seats AS link
              ON link.screening_id = seat.screening_id AND link.seat_id = seat.seat_id
            WHERE link.screening_id = {reservation.ScreeningId} AND link.reservation_id = {reservation.Id}
            ORDER BY seat.seat_id
            FOR NO KEY UPDATE OF seat
            """).AsNoTracking().ToListAsync(token);

    private Task<DateTimeOffset> ReadDatabaseClockAsync(CancellationToken token) =>
        db.Database.SqlQuery<DateTimeOffset>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);

    private async Task<ReservationIdempotencyEntity> AcquireIdempotencyClaimAsync(string actorId, string key, byte[] fingerprint, CancellationToken token)
    {
        var existing = await FindIdempotencyClaimAsync(actorId, key, token);
        if (existing is not null) return existing;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO booking.reservation_idempotency
                    (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc)
                VALUES ({actorId}, {BookingIdempotency.Operation}, {key}, {BookingIdempotency.FingerprintVersion}, {fingerprint}, clock_timestamp())
                ON CONFLICT (actor_id, operation, idempotency_key) DO NOTHING
                """, token);
            var claim = await FindIdempotencyClaimAsync(actorId, key, token);
            if (claim is not null) return claim;
        }
        throw new InvalidOperationException("Idempotency claim was repeatedly removed while being acquired.");
    }

    private Task<ReservationIdempotencyEntity?> FindIdempotencyClaimAsync(string actorId, string key, CancellationToken token) =>
        db.ReservationIdempotency.AsNoTracking().SingleOrDefaultAsync(x =>
            x.ActorId == actorId && x.Operation == BookingIdempotency.Operation && x.IdempotencyKey == key, token);

    private static DateTimeOffset ToPostgresPrecision(DateTimeOffset value) =>
        new(value.UtcTicks - value.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);

    private async Task SaveInsertsAsync(CancellationToken token)
    {
        try
        {
            await db.SaveChangesAsync(token);
        }
        finally
        {
            // A rollback or failed save must not leave entities queued for the next operation in this scope.
            db.ChangeTracker.Clear();
        }
    }

    private static Reservation Rehydrate(ReservationEntity entity, IReadOnlyList<Guid> seatIds) =>
        Reservation.Rehydrate(ReservationId.From(entity.Id), entity.ScreeningId, entity.ActorId, seatIds,
            entity.CreatedAtUtc, entity.ExpiresAtUtc, (ReservationStatus)entity.Status);

    private static ReservationDto ToDto(Reservation reservation) => new(
        reservation.Id.Value, reservation.ScreeningId, reservation.SeatIds, reservation.CreatedAtUtc, reservation.ExpiresAtUtc, reservation.Status);

    private static Error ReservationNotFound() => new("Booking.Reservation.NotFound", "Reservation was not found.", ErrorType.NotFound);

    private static Error? ValidateSnapshot(ScreeningSnapshot snapshot)
    {
        if (snapshot.ScreeningId == Guid.Empty || snapshot.LayoutVersion < 0 ||
            snapshot.Seats.Any(x => x is null || x.SeatId == Guid.Empty || string.IsNullOrWhiteSpace(x.Number) || x.Number.Length > 8 ||
                                    x.Row < 1 || x.Position < 1 || string.IsNullOrWhiteSpace(x.Category) || x.Category.Length > 32) ||
            snapshot.Seats.Select(x => x.SeatId).Distinct().Count() != snapshot.Seats.Count)
            return new Error("Booking.Snapshot.Invalid", "The screening snapshot is invalid.", ErrorType.Validation);
        return null;
    }

    private static byte[] ComputeSnapshotHash(ScreeningSnapshot snapshot)
    {
        var canonical = snapshot.Seats.OrderBy(x => x.SeatId).Select(x => new
        {
            x.SeatId,
            x.Number,
            x.Row,
            x.Position,
            x.Category
        }).ToArray();
        return SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { snapshot.ScreeningId, snapshot.LayoutVersion, Seats = canonical }));
    }
}
