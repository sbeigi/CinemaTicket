using Catalog.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Catalog.Infrastructure.Persistence.Converters;

public sealed class AuditoriumNameConverter : ValueConverter<AuditoriumName, string>
{
    public AuditoriumNameConverter() : base(name => name.Value, value => AuditoriumName.Create(value)) { }
}
