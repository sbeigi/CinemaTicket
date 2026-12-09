using CinemaTicket.SharedKernel.Domain;
using Xunit;

namespace CinemaTicket.UnitTests.SharedKernel;

public sealed class EntityTests
{
    [Fact]
    public void Equality_uses_concrete_type_and_identifier_only()
    {
        var first = new SampleEntity(1) { Name = "before" };
        var same = new SampleEntity(1) { Name = "after" };
        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        var third = new SampleEntity(1);
        Assert.True(first.Equals(same) && same.Equals(first));
        Assert.True(first.Equals(same) && same.Equals(third) && first.Equals(third));
        Assert.False(first.Equals(new SampleEntity(2)));
        Assert.False(first.Equals(new OtherEntity(1)));
        first.Name = "changed";
        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
    }

    [Fact]
    public void Null_reference_and_default_id_are_handled()
    {
        Entity<int> entity = new MaterializedEntity();
        Entity<int> sameReference = entity;
        Assert.True(entity == sameReference);
        Assert.False(entity == null);
        Assert.True(entity != null);
        Assert.Throws<ArgumentException>(() => new SampleEntity(0));
        var materialized = new MaterializedEntity();
        Assert.NotEqual(materialized, new MaterializedEntity());
        materialized.Assign(4);
        Assert.Equal(new MaterializedEntity(4), materialized);
        Assert.Throws<InvalidOperationException>(() => materialized.Assign(5));
    }

    private sealed class SampleEntity(int id) : Entity<int>(id) { public string Name { get; set; } = ""; }
    private sealed class OtherEntity(int id) : Entity<int>(id) { }
    private sealed class MaterializedEntity : Entity<int>
    {
        public MaterializedEntity() { }
        public MaterializedEntity(int id) : base(id) { }
        public void Assign(int id) => Id = id;
    }
}
