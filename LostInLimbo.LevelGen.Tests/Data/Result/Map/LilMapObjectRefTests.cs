using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests of <see cref="LilMapObjectRef"/>: factories and ordering.</summary>
public sealed class LilMapObjectRefTests
{
  [Fact]
  public void Factories_SetKindAndId()
  {
    // Act/Assert: Each factory names its list.
    Assert.Equal(new LilMapObjectRef(EnMapObjectKind.Opening, 3), LilMapObjectRef.Opening(3));
    Assert.Equal(new LilMapObjectRef(EnMapObjectKind.Feature, 4), LilMapObjectRef.Feature(4));
    Assert.Equal(new LilMapObjectRef(EnMapObjectKind.Entity, 5), LilMapObjectRef.Entity(5));
  }

  [Fact]
  public void Sort_OrdersByKindThenId()
  {
    // Arrange: References out of order.
    LilMapObjectRef[] refs = [LilMapObjectRef.Entity(1), LilMapObjectRef.Opening(9), LilMapObjectRef.Feature(2), LilMapObjectRef.Opening(2)];

    // Act: Sort them.
    var sorted = refs.OrderBy(reference => reference).ToArray();

    // Assert: Openings, then features, then entities; ids ascending within a kind.
    Assert.Equal([LilMapObjectRef.Opening(2), LilMapObjectRef.Opening(9), LilMapObjectRef.Feature(2), LilMapObjectRef.Entity(1)], sorted);
  }
}
