using Catalog.Domain.Identifiers;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Catalog.Infrastructure.Persistence.Converters;

public sealed class CinemaIdConverter : ValueConverter<CinemaId, Guid>
{
    public CinemaIdConverter() : base(id => id.Value, value => CinemaId.From(value)) { }
}
