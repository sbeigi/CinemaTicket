namespace Scheduling.Contracts;

public sealed record ScreeningSeatSnapshot(Guid SeatId, string Number, int Row, int Position, string Category);

public sealed class ScreeningSnapshot(Guid screeningId, int layoutVersion, IReadOnlyList<ScreeningSeatSnapshot> seats)
{
    public Guid ScreeningId { get; } = screeningId;
    public int LayoutVersion { get; } = layoutVersion;
    public IReadOnlyList<ScreeningSeatSnapshot> Seats { get; } = Array.AsReadOnly(seats.ToArray());
}

public interface IScreeningSnapshotReader
{
    Task<ScreeningSnapshot?> FindAsync(Guid screeningId, CancellationToken cancellationToken);
}
