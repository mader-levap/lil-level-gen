using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests of the value equality of <see cref="LilEntityType"/>.</summary>
public sealed class LilEntityTypeTests
{
  /// <summary>A crate that carries things on its top.</summary>
  private static LilEntityType Crate() => new()
  {
    Id = 1, Key = 2, BoxMin = -Vector3.One, BoxMax = Vector3.One, InnerMin = -Vector3.One / 2, InnerMax = Vector3.One / 2,
    MapCollisionMin = -Vector3.One, MapCollisionMax = 1.5f * Vector3.One,
    Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.Bottom, Surfaces = [Top(1f)],
  };

  /// <summary>An open surface at a height.</summary>
  private static LilEntitySurface Top(float height) => new(new Vector3(-1f, -1f, height), new Vector3(1f, 1f, height));

  /// <summary>The crate with one field changed each time.</summary>
  private static (string Field, LilEntityType Type)[] Changed() =>
  [
    (nameof(LilEntityType.Id), Crate() with { Id = 3 }),
    (nameof(LilEntityType.Key), Crate() with { Key = 3 }),
    (nameof(LilEntityType.BoxMin), Crate() with { BoxMin = -2 * Vector3.One }),
    (nameof(LilEntityType.BoxMax), Crate() with { BoxMax = 2 * Vector3.One }),
    (nameof(LilEntityType.InnerMin), Crate() with { InnerMin = Vector3.Zero }),
    (nameof(LilEntityType.InnerMax), Crate() with { InnerMax = Vector3.Zero }),
    (nameof(LilEntityType.MapCollisionMin), Crate() with { MapCollisionMin = -1.5f * Vector3.One }),
    (nameof(LilEntityType.MapCollisionMax), Crate() with { MapCollisionMax = Vector3.One }),
    (nameof(LilEntityType.Occupancy), Crate() with { Occupancy = EnOccupancy.Body | EnOccupancy.Surface }),
    (nameof(LilEntityType.RestFaces), Crate() with { RestFaces = EnRestFaces.Top }),
    ("another surface", Crate() with { Surfaces = [Top(0.5f)] }),
    ("one more surface", Crate() with { Surfaces = [Top(1f), Top(0.5f)] }),
    ("no surface list", Crate() with { Surfaces = null! }), // deliberately invalid input
  ];

  [Fact]
  public void Equals_SameValuesInOtherLists_IsTrue_WithTheSameHash()
  {
    // Act/Assert: Surfaces compare element by element.
    Assert.True(Crate().Equals(Crate()), "Two crates with the same values are equal.");
    Assert.True(Crate().GetHashCode() == Crate().GetHashCode(), "Equal entries have equal hash codes.");
    Assert.False(Crate().Equals(null), "Nothing equals null.");
  }

  [Fact]
  public void Equals_AnyFieldDifferent_IsFalse_BothWays()
  {
    foreach (var (field, changed) in Changed())
    {
      // Act/Assert: Every field is part of the value.
      Assert.False(Crate().Equals(changed), $"Equal despite the difference: {field}.");
      Assert.False(changed.Equals(Crate()), $"Equal the other way despite the difference: {field}.");
    }
  }
}
