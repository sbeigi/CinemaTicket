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
