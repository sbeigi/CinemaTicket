using Catalog.Domain.Identifiers;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Catalog.Infrastructure.Persistence.Converters;

public sealed class SeatIdConverter : ValueConverter<SeatId, Guid>
{
    public SeatIdConverter() : base(id => id.Value, value => SeatId.From(value)) { }
}
