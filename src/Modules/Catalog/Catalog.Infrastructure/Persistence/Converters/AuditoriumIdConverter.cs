using Catalog.Domain.Identifiers;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Catalog.Infrastructure.Persistence.Converters;

public sealed class AuditoriumIdConverter : ValueConverter<AuditoriumId, Guid>
{
    public AuditoriumIdConverter() : base(id => id.Value, value => AuditoriumId.From(value)) { }
}
