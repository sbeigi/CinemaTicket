using Scheduling.Application;
using Scheduling.Contracts;
using Scheduling.Domain;

namespace Scheduling.Infrastructure;

internal sealed class ScreeningSnapshotReader(IScreeningStore store) : IScreeningSnapshotReader
{
    public async Task<ScreeningSnapshot?> FindAsync(Guid screeningId, CancellationToken cancellationToken)
    {
        if (screeningId == Guid.Empty)
            return null;

        var screening = await store.FindAsync(ScreeningId.From(screeningId), cancellationToken);
        return screening is null ? null : new ScreeningSnapshot(screeningId, screening.LayoutVersion,
            screening.Seats.OrderBy(seat => seat.Row).ThenBy(seat => seat.Position)
                .Select(seat => new ScreeningSeatSnapshot(seat.SeatId, seat.Number, seat.Row, seat.Position, seat.Category))
                .ToArray());
    }
}
