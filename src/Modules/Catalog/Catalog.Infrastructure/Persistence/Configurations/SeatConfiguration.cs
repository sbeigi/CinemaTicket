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
        builder.ToTable("seats", CatalogDbContext.Schema);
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
