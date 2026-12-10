using Catalog.Domain.Identifiers;
using CinemaTicket.SharedKernel.Domain;

namespace Catalog.Domain.Movies;

public enum MovieStatus { Inactive = 0, Active = 1, Archived = 2 }
public enum MovieOutcome { Changed, Unchanged, Archived }
public sealed record MovieCreated(MovieId MovieId, DateTimeOffset OccurredAtUtc) : IDomainEvent;
public sealed record MovieArchived(MovieId MovieId, DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed class Movie : AggregateRoot<MovieId>
{
    public string Title { get; private set; }
    public TimeSpan Duration { get; private set; }
    public string Classification { get; private set; }
    public string? Description { get; private set; }
    public MovieStatus Status { get; private set; }

    private Movie(MovieId id, string title, TimeSpan duration, string classification, string? description) : base(id) =>
        (Title, Duration, Classification, Description) = (title, duration, classification, description);
    public static Movie Create(MovieId id, string title, TimeSpan duration, string classification, string? description, DateTimeOffset now)
    {
        if (!id.IsValid) throw new ArgumentException("Invalid movie ID.", nameof(id));
        var movie = new Movie(id, Required(title, nameof(title)), ValidDuration(duration), Required(classification, nameof(classification)), NormalizeDescription(description));
        movie.RegisterDomainEvent(new MovieCreated(id, now.ToUniversalTime()));
        return movie;
    }
    public void Rename(string title) { EnsureEditable(); Title = Required(title, nameof(title)); }
    public void UpdateDuration(TimeSpan duration) { EnsureEditable(); Duration = ValidDuration(duration); }
    public void UpdateMetadata(string classification, string? description)
    {
        EnsureEditable(); var value = Required(classification, nameof(classification)); var text = NormalizeDescription(description);
        Classification = value; Description = text;
    }
    public MovieOutcome Activate() { if (Status == MovieStatus.Archived) return MovieOutcome.Archived; if (Status == MovieStatus.Active) return MovieOutcome.Unchanged; Status = MovieStatus.Active; return MovieOutcome.Changed; }
    public MovieOutcome Archive(DateTimeOffset now)
    {
        if (Status == MovieStatus.Archived) return MovieOutcome.Unchanged;
        Status = MovieStatus.Archived; RegisterDomainEvent(new MovieArchived(Id, now.ToUniversalTime())); return MovieOutcome.Changed;
    }
    private void EnsureEditable() { if (Status == MovieStatus.Archived) throw new InvalidOperationException("Archived movies cannot be changed."); }
    private static string Required(string value, string name) { ArgumentException.ThrowIfNullOrWhiteSpace(value, name); return value.Trim(); }
    private static TimeSpan ValidDuration(TimeSpan duration) => duration > TimeSpan.Zero ? duration : throw new ArgumentOutOfRangeException(nameof(duration));
    private static string? NormalizeDescription(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
