using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ticketing.Infrastructure;

internal sealed class TicketIssuanceConfiguration : IEntityTypeConfiguration<TicketIssuanceRow>
{
    public void Configure(EntityTypeBuilder<TicketIssuanceRow> builder)
    {
        builder.ToTable("ticket_issuances", table =>
        {
            table.HasCheckConstraint("ck_ticket_issuances_nonempty_ids", "operation_id <> '00000000-0000-0000-0000-000000000000'::uuid AND reservation_id <> '00000000-0000-0000-0000-000000000000'::uuid AND payment_id <> '00000000-0000-0000-0000-000000000000'::uuid");
        });
        builder.HasKey(x => x.OperationId).HasName("pk_ticket_issuances");
        builder.HasIndex(x => x.ReservationId).IsUnique().HasDatabaseName("ux_ticket_issuances_reservation");
        builder.HasIndex(x => x.PaymentId).IsUnique().HasDatabaseName("ux_ticket_issuances_payment");
        builder.Property(x => x.OperationId).HasColumnName("operation_id").ValueGeneratedNever();
        builder.Property(x => x.ReservationId).HasColumnName("reservation_id").IsRequired();
        builder.Property(x => x.PaymentId).HasColumnName("payment_id").IsRequired();
        builder.Property(x => x.IssuedAtUtc).HasColumnName("issued_at_utc").HasColumnType("timestamp with time zone").IsRequired();
    }
}

internal sealed class TicketConfiguration : IEntityTypeConfiguration<TicketRow>
{
    public void Configure(EntityTypeBuilder<TicketRow> builder)
    {
        builder.ToTable("tickets", table =>
        {
            table.HasCheckConstraint("ck_tickets_nonempty_ids", "ticket_id <> '00000000-0000-0000-0000-000000000000'::uuid AND seat_id <> '00000000-0000-0000-0000-000000000000'::uuid");
        });
        builder.HasKey(x => x.TicketId).HasName("pk_tickets");
        builder.HasIndex(x => new { x.OperationId, x.SeatId }).IsUnique().HasDatabaseName("ux_tickets_operation_seat");
        builder.HasOne<TicketIssuanceRow>().WithMany().HasForeignKey(x => x.OperationId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_tickets_ticket_issuances_operation_id");
        builder.Property(x => x.TicketId).HasColumnName("ticket_id").ValueGeneratedNever();
        builder.Property(x => x.OperationId).HasColumnName("operation_id").IsRequired();
        builder.Property(x => x.SeatId).HasColumnName("seat_id").IsRequired();
    }
}
