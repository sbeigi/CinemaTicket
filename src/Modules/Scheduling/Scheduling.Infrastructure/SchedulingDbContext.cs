using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CinemaTicket.Infrastructure.Messaging;
using Scheduling.Domain;

namespace Scheduling.Infrastructure;
public sealed class SchedulingDbContext(DbContextOptions<SchedulingDbContext> options) : DbContext(options)
{
    public const string Schema = "scheduling";
    public DbSet<Screening> Screenings => Set<Screening>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfiguration(new ScreeningConfiguration());
        OutboxMessage.Configure(modelBuilder, Schema);
    }
}
internal sealed class ScreeningConfiguration : IEntityTypeConfiguration<Screening>
{
    public void Configure(EntityTypeBuilder<Screening> builder)
    {
        builder.ToTable("screenings");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.PendingEvents);
        builder.Property(x => x.Id).HasConversion(x => x.Value, x => ScreeningId.From(x)).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.CinemaId).HasColumnName("cinema_id");
        builder.Property(x => x.AuditoriumId).HasColumnName("auditorium_id");
        builder.Property(x => x.MovieId).HasColumnName("movie_id");
        builder.Property(x => x.StartsAtUtc).HasColumnName("starts_at_utc");
        builder.Property(x => x.LayoutVersion).HasColumnName("layout_version");
        builder.OwnsMany(x => x.Seats, seat => {
            seat.ToTable("screening_seats");
            seat.WithOwner().HasForeignKey("screening_id");
            seat.Property(x => x.SeatId).HasColumnName("seat_id");
            seat.HasKey("screening_id", nameof(ScreeningSeat.SeatId));
            seat.Property(x => x.Number).HasColumnName("number").HasMaxLength(8).IsRequired();
            seat.Property(x => x.Row).HasColumnName("row_number");
            seat.Property(x => x.Position).HasColumnName("position");
            seat.Property(x => x.Category).HasColumnName("category").HasMaxLength(32).IsRequired();
        });
        builder.Navigation(x => x.Seats).HasField("_seats").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
