using Booking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Booking.Infrastructure.Persistence.Configurations;

internal sealed class ScreeningInventoryConfiguration : IEntityTypeConfiguration<ScreeningInventory>
{
    public void Configure(EntityTypeBuilder<ScreeningInventory> builder)
    {
        builder.ToTable("screening_inventories", table => table.HasCheckConstraint("ck_screening_inventories_layout_version", "layout_version >= 0"));
        builder.HasKey(x => x.ScreeningId);
        builder.Property(x => x.ScreeningId).HasColumnName("screening_id").ValueGeneratedNever();
        builder.Property(x => x.LayoutVersion).HasColumnName("layout_version");
        builder.Property(x => x.SnapshotHash).HasColumnName("snapshot_hash").HasColumnType("bytea").IsRequired();
        builder.Property(x => x.InitializedAtUtc).HasColumnName("initialized_at_utc").HasColumnType("timestamp with time zone");
    }
}

internal sealed class InventorySeatConfiguration : IEntityTypeConfiguration<InventorySeat>
{
    public void Configure(EntityTypeBuilder<InventorySeat> builder)
    {
        builder.ToTable("inventory_seats", table =>
        {
            table.HasCheckConstraint("ck_inventory_seats_availability", "availability IN (0, 1, 2)");
            table.HasCheckConstraint("ck_inventory_seats_owner_state", "(availability = 0 AND current_reservation_id IS NULL) OR (availability IN (1, 2) AND current_reservation_id IS NOT NULL)");
            table.HasCheckConstraint("ck_inventory_seats_position", "row_number > 0 AND position > 0");
        });
        builder.HasKey(x => new { x.ScreeningId, x.SeatId });
        builder.HasOne<ScreeningInventory>().WithMany().HasForeignKey(x => x.ScreeningId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReservationSeat>().WithMany()
            .HasForeignKey(x => new { x.ScreeningId, x.CurrentReservationId, x.SeatId })
            .HasPrincipalKey(x => new { x.ScreeningId, x.ReservationId, x.SeatId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.ScreeningId).HasColumnName("screening_id");
        builder.Property(x => x.SeatId).HasColumnName("seat_id");
        builder.Property(x => x.Number).HasColumnName("number").HasMaxLength(8).IsRequired();
        builder.Property(x => x.Row).HasColumnName("row_number");
        builder.Property(x => x.Position).HasColumnName("position");
        builder.Property(x => x.Category).HasColumnName("category").HasMaxLength(32).IsRequired();
        builder.Property(x => x.Availability).HasColumnName("availability");
        builder.Property(x => x.CurrentReservationId).HasColumnName("current_reservation_id");
    }
}

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("reservations", table =>
        {
            table.HasCheckConstraint("ck_reservations_status", "status IN (0, 1, 2)");
            table.HasCheckConstraint("ck_reservations_expiry", "expires_at_utc > created_at_utc");
            table.HasCheckConstraint("ck_reservations_confirming_payment", "confirming_payment_id IS NULL OR status = 1");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.ScreeningId, x.Id }).HasName("ak_reservations_screening_id");
        builder.HasOne<ScreeningInventory>().WithMany().HasForeignKey(x => x.ScreeningId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ExpiresAtUtc, x.Id }).HasDatabaseName("ix_reservations_expiration_held")
            .HasFilter("status = 0");
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.ScreeningId).HasColumnName("screening_id");
        builder.Property(x => x.ActorId).HasColumnName("actor_id").HasMaxLength(128).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("timestamp with time zone");
        builder.Property(x => x.ExpiresAtUtc).HasColumnName("expires_at_utc").HasColumnType("timestamp with time zone");
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.ConfirmingPaymentId).HasColumnName("confirming_payment_id");
        builder.HasIndex(x => x.ConfirmingPaymentId).IsUnique().HasDatabaseName("ux_reservations_confirming_payment")
            .HasFilter("confirming_payment_id IS NOT NULL");
    }
}

internal sealed class ReservationSeatConfiguration : IEntityTypeConfiguration<ReservationSeat>
{
    public void Configure(EntityTypeBuilder<ReservationSeat> builder)
    {
        builder.ToTable("reservation_seats");
        builder.HasKey(x => new { x.ScreeningId, x.ReservationId, x.SeatId });
        builder.HasOne<Reservation>().WithMany().HasForeignKey(x => new { x.ScreeningId, x.ReservationId }).HasPrincipalKey(x => new { x.ScreeningId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventorySeat>().WithMany().HasForeignKey(x => new { x.ScreeningId, x.SeatId }).HasPrincipalKey(x => new { x.ScreeningId, x.SeatId }).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.ScreeningId).HasColumnName("screening_id");
        builder.Property(x => x.ReservationId).HasColumnName("reservation_id");
        builder.Property(x => x.SeatId).HasColumnName("seat_id");
    }
}

internal sealed class ReservationIdempotencyConfiguration : IEntityTypeConfiguration<ReservationIdempotency>
{
    public void Configure(EntityTypeBuilder<ReservationIdempotency> builder)
    {
        builder.ToTable("reservation_idempotency", table =>
        {
            table.HasCheckConstraint("ck_reservation_idempotency_fingerprint", "fingerprint_version > 0 AND octet_length(request_fingerprint) = 32");
            table.HasCheckConstraint("ck_reservation_idempotency_key", "idempotency_key ~ '^[A-Za-z0-9._~-]{1,64}$'");
            table.HasCheckConstraint("ck_reservation_idempotency_completion", "(completed_at_utc IS NULL AND reservation_id IS NULL AND screening_id IS NULL AND seat_ids IS NULL AND original_created_at_utc IS NULL AND original_expires_at_utc IS NULL) OR (completed_at_utc IS NOT NULL AND reservation_id IS NOT NULL AND screening_id IS NOT NULL AND seat_ids IS NOT NULL AND cardinality(seat_ids) BETWEEN 1 AND 20 AND original_created_at_utc IS NOT NULL AND original_expires_at_utc IS NOT NULL AND original_expires_at_utc > original_created_at_utc)");
        });
        builder.HasKey(x => new { x.ActorId, x.Operation, x.IdempotencyKey });
        builder.HasIndex(x => x.CompletedAtUtc).HasDatabaseName("ix_reservation_idempotency_retention")
            .HasFilter("completed_at_utc IS NOT NULL");
        builder.HasOne<Reservation>().WithMany()
            .HasForeignKey(x => new { x.ScreeningId, x.ReservationId })
            .HasPrincipalKey(x => new { x.ScreeningId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.ScreeningId).HasColumnName("screening_id");
        builder.Property(x => x.ReservationId).HasColumnName("reservation_id");
        builder.Property(x => x.ActorId).HasColumnName("actor_id").HasMaxLength(128).UseCollation("C");
        builder.Property(x => x.Operation).HasColumnName("operation").HasMaxLength(128).UseCollation("C");
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(64).UseCollation("C");
        builder.Property(x => x.FingerprintVersion).HasColumnName("fingerprint_version");
        builder.Property(x => x.RequestFingerprint).HasColumnName("request_fingerprint").HasColumnType("bytea");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CompletedAtUtc).HasColumnName("completed_at_utc").HasColumnType("timestamp with time zone");
        builder.Property(x => x.ReservationId).HasColumnName("reservation_id");
        builder.Property(x => x.ScreeningId).HasColumnName("screening_id");
        builder.Property(x => x.SeatIds).HasColumnName("seat_ids").HasColumnType("uuid[]");
        builder.Property(x => x.OriginalCreatedAtUtc).HasColumnName("original_created_at_utc").HasColumnType("timestamp with time zone");
        builder.Property(x => x.OriginalExpiresAtUtc).HasColumnName("original_expires_at_utc").HasColumnType("timestamp with time zone");
    }
}

internal sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("inbox_messages", table =>
        {
            table.HasCheckConstraint("ck_inbox_messages_contract_version", "contract_version > 0");
            table.HasCheckConstraint("ck_inbox_messages_fingerprint", "octet_length(payload_fingerprint) = 32");
        });
        builder.HasKey(x => new { x.Consumer, x.MessageId });
        builder.Property(x => x.Consumer).HasColumnName("consumer").HasMaxLength(128).UseCollation("C");
        builder.Property(x => x.MessageId).HasColumnName("message_id").ValueGeneratedNever();
        builder.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(256).IsRequired();
        builder.Property(x => x.ContractVersion).HasColumnName("contract_version");
        builder.Property(x => x.PayloadFingerprint).HasColumnName("payload_fingerprint").HasColumnType("bytea").IsRequired();
        builder.Property(x => x.ReceivedAtUtc).HasColumnName("received_at_utc").HasColumnType("timestamp with time zone");
        builder.Property(x => x.ProcessedAtUtc).HasColumnName("processed_at_utc").HasColumnType("timestamp with time zone");
    }
}
