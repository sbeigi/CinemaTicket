using Catalog.Contracts;
using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.Movies;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Infrastructure;

internal sealed class SchedulingCatalog(CatalogDbContext db) : ISchedulingCatalog
{
    public async Task<SchedulingCatalogResult> GetLayoutAsync(Guid cinemaId, Guid auditoriumId, Guid movieId, CancellationToken cancellationToken)
    {
        var cinema = await db.Cinemas.AsNoTracking().SingleOrDefaultAsync(x => x.Id == CinemaId.From(cinemaId), cancellationToken);
        if (cinema is null) return new(SchedulingCatalogStatus.CinemaMissing);
        if (cinema.Status != CinemaStatus.Active) return new(SchedulingCatalogStatus.CinemaInactive);
        var auditorium = await db.Auditoriums.AsNoTracking().Include(x => x.Seats).SingleOrDefaultAsync(x => x.Id == AuditoriumId.From(auditoriumId), cancellationToken);
        if (auditorium is null) return new(SchedulingCatalogStatus.AuditoriumMissing);
        if (auditorium.CinemaId != cinema.Id) return new(SchedulingCatalogStatus.OwnershipMismatch);
        if (auditorium.Status != AuditoriumStatus.Active) return new(SchedulingCatalogStatus.AuditoriumInactive);
        var movie = await db.Movies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == MovieId.From(movieId), cancellationToken);
        if (movie is null) return new(SchedulingCatalogStatus.MovieMissing);
        if (movie.Status != MovieStatus.Active) return new(SchedulingCatalogStatus.MovieInactive);
        return new(SchedulingCatalogStatus.Eligible, new SchedulingLayout(auditorium.LayoutVersion,
            auditorium.Seats.Where(x => x.Enabled).OrderBy(x => x.Row).ThenBy(x => x.Position)
                .Select(x => new PhysicalSeat(x.Id.Value, x.Number.Value, x.Row, x.Position, x.Type.ToString()))));
    }
}
