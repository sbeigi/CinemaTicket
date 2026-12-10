using Catalog.Domain.Auditoriums;
using Catalog.Domain.Identifiers;
using Catalog.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Catalog.Infrastructure.Persistence.Configurations;

public sealed class SeatConfiguration : IEntityTypeConfiguration<Seat>
{
    public void Configure(EntityTypeBuilder<Seat> builder)
    {
        builder.ToTable("seats", CatalogDbContext.Schema, table =>
        {
            table.HasCheckConstraint("ck_seats_row_positive", "row_number > 0");
            table.HasCheckConstraint("ck_seats_position_positive", "seat_position > 0");
            table.HasCheckConstraint("ck_seats_type_valid", "seat_type IN (0, 1, 2)");
        });
        builder.HasKey(seat => seat.Id);
        builder.Property(seat => seat.Id)
            .HasColumnName("id")
            .HasConversion(new SeatIdConverter())
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();
        builder.Property<AuditoriumId>("AuditoriumId")
            .HasColumnName("auditorium_id")
            .HasConversion(new AuditoriumIdConverter())
            .HasColumnType("uuid")
            .IsRequired();
        builder.Property(seat => seat.Number)
            .HasColumnName("number")
            .HasConversion(new SeatNumberConverter())
            .HasMaxLength(8)
            .IsRequired();
        builder.Property(seat => seat.Row)
            .HasColumnName("row_number")
            .HasColumnType("integer")
            .IsRequired();
        builder.Property(seat => seat.Position)
            .HasColumnName("seat_position")
            .HasColumnType("integer")
            .IsRequired();
        builder.Property(seat => seat.Type)
            .HasColumnName("seat_type")
            .HasConversion<int>()
            .HasColumnType("integer")
            .IsRequired();
        builder.Property(seat => seat.Enabled)
            .HasColumnName("enabled")
            .HasColumnType("boolean")
            .IsRequired();

    }
}
