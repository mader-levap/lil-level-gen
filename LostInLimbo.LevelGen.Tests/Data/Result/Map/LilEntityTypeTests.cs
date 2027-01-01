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
    Id = 1, Key = 2, Box = new(-Vector3.One, Vector3.One), InnerBox = new(-Vector3.One / 2, Vector3.One / 2),
    MapCollisions = [new(-Vector3.One, 1.5f * Vector3.One)],
    Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.Bottom, Surfaces = [Top(1f)], Holds = [Vector3.UnitY],
  };

  /// <summary>An open surface at a height.</summary>
  private static LilEntitySurface Top(float height) => new(new Vector3(-1f, -1f, height), new Vector3(1f, 1f, height));

  /// <summary>The crate with one field changed each time.</summary>
  private static (string Field, LilEntityType Type)[] Changed() =>
  [
    (nameof(LilEntityType.Id), Crate() with { Id = 3 }),
    (nameof(LilEntityType.Key), Crate() with { Key = 3 }),
    ("min of the box", Crate() with { Box = Crate().Box with { Min = -2 * Vector3.One } }),
    ("max of the box", Crate() with { Box = Crate().Box with { Max = 2 * Vector3.One } }),
    ("min of the inner box", Crate() with { InnerBox = Crate().InnerBox with { Min = Vector3.Zero } }),
    ("max of the inner box", Crate() with { InnerBox = Crate().InnerBox with { Max = Vector3.Zero } }),
    ("min of a map collision box", Crate() with { MapCollisions = [new(-1.5f * Vector3.One, 1.5f * Vector3.One)] }),
    ("max of a map collision box", Crate() with { MapCollisions = [new(-Vector3.One, Vector3.One)] }),
    ("clear map collision box", Crate() with { MapCollisions = [Crate().MapCollisions[0] with { Clear = true }] }),
    ("no map collision box", Crate() with { MapCollisions = [] }),
    ("one more map collision box", Crate() with { MapCollisions = [.. Crate().MapCollisions, .. Crate().MapCollisions] }),
    ("no map collision list", Crate() with { MapCollisions = null! }), // deliberately invalid input
    (nameof(LilEntityType.Occupancy), Crate() with { Occupancy = EnOccupancy.Body | EnOccupancy.Surface }),
    (nameof(LilEntityType.RestFaces), Crate() with { RestFaces = EnRestFaces.Top }),
    ("another surface", Crate() with { Surfaces = [Top(0.5f)] }),
    ("one more surface", Crate() with { Surfaces = [Top(1f), Top(0.5f)] }),
    ("no surface list", Crate() with { Surfaces = null! }), // deliberately invalid input
    ("another hold", Crate() with { Holds = [Vector3.UnitX] }),
    ("no hold", Crate() with { Holds = [] }),
    ("no hold list", Crate() with { Holds = null! }), // deliberately invalid input
  ];

  [Fact]
  public void Equals_SameValuesInOtherLists_IsTrue_WithTheSameHash()
  {
    // Act/Assert: Lists compare element by element.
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
