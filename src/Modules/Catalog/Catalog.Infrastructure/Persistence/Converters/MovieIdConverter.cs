using Catalog.Domain.Identifiers;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Catalog.Infrastructure.Persistence.Converters;

public sealed class MovieIdConverter : ValueConverter<MovieId, Guid>
{
    public MovieIdConverter() : base(id => id.Value, value => MovieId.From(value)) { }
}
