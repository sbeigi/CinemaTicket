using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Catalog.Infrastructure.Persistence.Configurations;

public sealed class AuditoriumConfiguration : IEntityTypeConfiguration<Auditorium>
{
    public void Configure(EntityTypeBuilder<Auditorium> builder)
    {
        builder.ToTable("auditoriums", CatalogDbContext.Schema, table =>
        {
            table.HasCheckConstraint("ck_auditoriums_status_valid", "status IN (0, 1)");
            table.HasCheckConstraint("ck_auditoriums_layout_version_nonnegative", "layout_version >= 0");
            table.HasCheckConstraint("ck_auditoriums_revision_nonnegative", "revision >= 0");
        });
        builder.HasKey(auditorium => auditorium.Id);
        builder.Property(auditorium => auditorium.Id)
            .HasColumnName("id")
            .HasConversion(new AuditoriumIdConverter())
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();
        builder.Property(auditorium => auditorium.CinemaId)
            .HasColumnName("cinema_id")
            .HasConversion(new CinemaIdConverter())
            .HasColumnType("uuid")
            .IsRequired();
        builder.Property(auditorium => auditorium.Name)
            .HasColumnName("name")
            .HasConversion(new AuditoriumNameConverter())
            .HasMaxLength(80)
            .IsRequired();
        builder.Property(auditorium => auditorium.Status)
            .HasColumnName("status")
            .HasConversion<int>()
            .HasColumnType("integer")
            .IsRequired();
        builder.Property(auditorium => auditorium.LayoutVersion)
            .HasColumnName("layout_version")
            .HasColumnType("integer")
            .IsRequired();
        builder.Property(auditorium => auditorium.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired()
            .IsConcurrencyToken()
            .ValueGeneratedNever();

        builder.HasIndex(auditorium => new { auditorium.CinemaId, auditorium.Name })
            .IsUnique()
            .HasDatabaseName("ux_auditoriums_cinema_id_name");

        builder.HasOne<Cinema>()
            .WithMany()
            .HasForeignKey(auditorium => auditorium.CinemaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(auditorium => auditorium.Seats)
            .WithOne()
            .HasForeignKey("AuditoriumId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(auditorium => auditorium.Seats)
            .HasField("_seats")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(auditorium => auditorium.PhysicalCapacity);
        builder.Ignore(auditorium => auditorium.EnabledCapacity);
        builder.Ignore(auditorium => auditorium.PendingEvents);
    }
}
