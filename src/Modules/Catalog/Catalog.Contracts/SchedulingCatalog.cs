namespace Catalog.Contracts;

public sealed record PhysicalSeat(Guid SeatId, string Number, int Row, int Position, string Category);
public sealed class SchedulingLayout
{
    public int LayoutVersion { get; }
    public IReadOnlyList<PhysicalSeat> Seats { get; }
    public SchedulingLayout(int layoutVersion, IEnumerable<PhysicalSeat> seats) =>
        (LayoutVersion, Seats) = (layoutVersion, Array.AsReadOnly(seats.ToArray()));
}
public enum SchedulingCatalogStatus { Eligible, CinemaMissing, CinemaInactive, AuditoriumMissing, AuditoriumInactive, OwnershipMismatch, MovieMissing, MovieInactive }
public sealed record SchedulingCatalogResult(SchedulingCatalogStatus Status, SchedulingLayout? Layout = null);
public interface ISchedulingCatalog
{
    Task<SchedulingCatalogResult> GetLayoutAsync(Guid cinemaId, Guid auditoriumId, Guid movieId, CancellationToken cancellationToken);
}
