using Catalog.Domain.Movies;
using Catalog.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Catalog.Infrastructure.Persistence.Configurations;

public sealed class MovieConfiguration : IEntityTypeConfiguration<Movie>
{
    public void Configure(EntityTypeBuilder<Movie> builder)
    {
        builder.ToTable("movies", CatalogDbContext.Schema);
        builder.HasKey(movie => movie.Id);
        builder.Property(movie => movie.Id)
            .HasColumnName("id")
            .HasConversion(new MovieIdConverter())
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(movie => movie.Title)
            .HasColumnName("title")
            .HasColumnType("text")
            .IsRequired();
        builder.Property(movie => movie.Duration)
            .HasColumnName("duration")
            .HasColumnType("interval")
            .IsRequired();
        builder.Property(movie => movie.Classification)
            .HasColumnName("classification")
            .HasColumnType("text")
            .IsRequired();
        builder.Property(movie => movie.Description)
            .HasColumnName("description")
            .HasColumnType("text")
            .IsRequired(false);
        builder.Property(movie => movie.Status)
            .HasColumnName("status")
            .HasConversion<int>()
            .HasColumnType("integer")
            .IsRequired();

        builder.Ignore(movie => movie.PendingEvents);
    }
}
