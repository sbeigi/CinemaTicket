using Catalog.Domain.Cinemas;
using Catalog.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Catalog.Infrastructure.Persistence.Configurations;

public sealed class CinemaConfiguration : IEntityTypeConfiguration<Cinema>
{
    public void Configure(EntityTypeBuilder<Cinema> builder)
    {
        builder.ToTable("cinemas", CatalogDbContext.Schema, table =>
            table.HasCheckConstraint("ck_cinemas_status_valid", "status IN (0, 1)"));
        builder.HasKey(cinema => cinema.Id);
        builder.Property(cinema => cinema.Id)
            .HasColumnName("id")
            .HasConversion(new CinemaIdConverter())
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(cinema => cinema.Name)
            .HasColumnName("name")
            .HasConversion(new CinemaNameConverter())
            .HasMaxLength(120)
            .IsRequired();

        builder.ComplexProperty(cinema => cinema.Address, address =>
        {
            address.IsRequired();
            address.Property(value => value.Country)
                .HasColumnName("address_country")
                .HasMaxLength(120)
                .IsRequired();
            address.Property(value => value.City)
                .HasColumnName("address_city")
                .HasMaxLength(120)
                .IsRequired();
            address.Property(value => value.Street)
                .HasColumnName("address_street")
                .HasMaxLength(240)
                .IsRequired();
            address.Property(value => value.PostalCode)
                .HasColumnName("address_postal_code")
                .HasColumnType("text")
                .IsRequired(false);
        });

        builder.Property(cinema => cinema.Status)
            .HasColumnName("status")
            .HasConversion<int>()
            .HasColumnType("integer")
            .IsRequired();

        builder.Property(cinema => cinema.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Ignore(cinema => cinema.PendingEvents);
    }
}
