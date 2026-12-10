using System.Reflection;
using Catalog.Domain.Auditoriums;
using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using Xunit;

namespace CinemaTicket.UnitTests.Catalog;

public sealed class AuditoriumRevisionTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void Revision_starts_at_zero_and_each_meaningful_mutation_advances_it_once()
    {
        var auditorium = Create();
        Assert.Equal(0, auditorium.Revision);
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout([Seat()], Now));
        Assert.Equal((1, 1L), (auditorium.LayoutVersion, auditorium.Revision));

        auditorium.Rename(AuditoriumName.Create("Renamed"));
        Assert.Equal((1, 2L), (auditorium.LayoutVersion, auditorium.Revision));
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.Activate());
        Assert.Equal((1, 3L), (auditorium.LayoutVersion, auditorium.Revision));
        auditorium.Deactivate(Now);
        Assert.Equal((1, 4L), (auditorium.LayoutVersion, auditorium.Revision));
    }

    [Fact]
    public void No_ops_and_rejected_or_invalid_operations_preserve_versions_state_and_events()
    {
        var auditorium = Create();
        var seat = Seat();
        auditorium.ConfigureLayout([seat], Now);
        var events = auditorium.PendingEvents.ToArray();
        var reference = Assert.Single(auditorium.Seats);

        auditorium.Rename(AuditoriumName.Create("Hall"));
        Assert.Equal(AuditoriumOutcome.Unchanged, auditorium.ConfigureLayout([seat], Now));
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.Activate());
        Assert.Equal(AuditoriumOutcome.Unchanged, auditorium.Activate());
        auditorium.Deactivate(Now);
        var revision = auditorium.Revision;
        var layoutVersion = auditorium.LayoutVersion;
        events = auditorium.PendingEvents.ToArray();
        auditorium.Deactivate(Now);
        Assert.Equal(AuditoriumOutcome.NoEnabledSeats, Create().Activate());

        Assert.Equal(AuditoriumOutcome.SeatIdentityReplacement,
            auditorium.ConfigureLayout([seat with { Id = SeatId.New() }], Now));
        Assert.Throws<ArgumentException>(() => auditorium.ConfigureLayout([seat with { Position = 0 }], Now));
        Assert.Equal(revision, auditorium.Revision);
        Assert.Equal(layoutVersion, auditorium.LayoutVersion);
        Assert.Equal(AuditoriumStatus.Inactive, auditorium.Status);
        Assert.Same(reference, Assert.Single(auditorium.Seats));
        Assert.Equal(events, auditorium.PendingEvents);
    }

    [Theory]
    [InlineData("rename")]
    [InlineData("layout")]
    [InlineData("activate")]
    [InlineData("deactivate")]
    public void Revision_overflow_is_detected_before_aggregate_mutation(string mutation)
    {
        var auditorium = Create();
        auditorium.ConfigureLayout([Seat()], Now);
        if (mutation == "deactivate") auditorium.Activate();
        SetRevision(auditorium, long.MaxValue);
        var name = auditorium.Name;
        var status = auditorium.Status;
        var seats = auditorium.Seats.ToArray();
        var events = auditorium.PendingEvents.ToArray();
        var layoutVersion = auditorium.LayoutVersion;

        Action applyMutation = mutation switch
        {
            "rename" => () => auditorium.Rename(AuditoriumName.Create("Changed")),
            "layout" => () => auditorium.ConfigureLayout([Seat() with { Number = SeatNumber.Create("B1") }], Now),
            "activate" => () => auditorium.Activate(),
            _ => () => auditorium.Deactivate(Now)
        };
        Assert.Throws<OverflowException>(applyMutation);

        Assert.Equal(name, auditorium.Name);
        Assert.Equal(status, auditorium.Status);
        Assert.Equal(layoutVersion, auditorium.LayoutVersion);
        Assert.Equal(long.MaxValue, auditorium.Revision);
        Assert.Equal(events, auditorium.PendingEvents);
        Assert.Equal(seats.Length, auditorium.Seats.Count);
        Assert.All(seats, original => Assert.Same(original, Assert.Single(auditorium.Seats, item => item.Id == original.Id)));
    }

    private static Auditorium Create() => Auditorium.Create(
        AuditoriumId.New(), CinemaId.New(), AuditoriumName.Create("Hall"), Now);

    private static SeatSpecification Seat() =>
        new(SeatId.New(), SeatNumber.Create("A1"), 1, 1, SeatType.Standard);

    private static void SetRevision(Auditorium auditorium, long revision) =>
        typeof(Auditorium).GetProperty(nameof(Auditorium.Revision), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(auditorium, revision);
}
