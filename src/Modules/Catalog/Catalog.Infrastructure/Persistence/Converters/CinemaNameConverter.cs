using Catalog.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Catalog.Infrastructure.Persistence.Converters;

public sealed class CinemaNameConverter : ValueConverter<CinemaName, string>
{
    public CinemaNameConverter() : base(name => name.Value, value => CinemaName.Create(value)) { }
}
