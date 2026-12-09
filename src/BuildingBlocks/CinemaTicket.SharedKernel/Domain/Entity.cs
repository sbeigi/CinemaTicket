using System.Runtime.CompilerServices;

namespace CinemaTicket.SharedKernel.Domain;

public abstract class Entity<TId> : IEquatable<Entity<TId>> where TId : notnull
{
    private TId _id = default!;

    protected Entity() { }
    protected Entity(TId id) => Id = id;

    public TId Id
    {
        get => _id;
        protected set
        {
            if (!IsInitialized(value)) throw new ArgumentException("Entity identity must be initialized.", nameof(value));
            if (IsInitialized(_id) && !EqualityComparer<TId>.Default.Equals(_id, value))
                throw new InvalidOperationException("Entity identity cannot be changed after initialization.");
            _id = value;
        }
    }

    public bool Equals(Entity<TId>? other) => other is not null &&
        (ReferenceEquals(this, other) || (GetType() == other.GetType() && IsInitialized(Id) && EqualityComparer<TId>.Default.Equals(Id, other.Id)));

    public override bool Equals(object? obj) => obj is Entity<TId> other && Equals(other);
    public override int GetHashCode() => IsInitialized(Id) ? HashCode.Combine(GetType(), Id) : RuntimeHelpers.GetHashCode(this);
    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) => ReferenceEquals(left, right) || (left is not null && left.Equals(right));
    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !(left == right);

    private static bool IsInitialized(TId id) => !EqualityComparer<TId>.Default.Equals(id, default!);
}
