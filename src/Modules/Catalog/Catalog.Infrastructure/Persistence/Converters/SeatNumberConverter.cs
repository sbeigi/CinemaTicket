using Catalog.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Catalog.Infrastructure.Persistence.Converters;

public sealed class SeatNumberConverter : ValueConverter<SeatNumber, string>
{
    public SeatNumberConverter() : base(number => number.Value, value => SeatNumber.Create(value)) { }
}
