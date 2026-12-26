using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>
/// Tests the value rules of <see cref="MapRules"/> shared by the map editor and the map validator: wall
/// contact, boundary types, rotations, feature directions, entity POI links and passage owners.
/// </summary>
public sealed class MapRulesTests
{
  /// <summary>When something counts as touching a wall or opening.</summary>
  public sealed class WallContactTests
  {
    [Theory]
    [InlineData(-0.5f, true)]
    [InlineData(0.1f, true)]
    [InlineData(0.1005f, true)]
    [InlineData(0.102f, false)]
    [InlineData(1f, false)]
    public void IsInWallContact_UpToTheContactDistance_WithRoundingSlack(float gap, bool expected)
    {
      // Act/Assert: The distance itself counts, also when rounding makes it a little more.
      Assert.Equal(expected, MapRules.IsInWallContact(gap));
    }
  }

  /// <summary>Kind, flags and thickness of boundary types; entry 0 is the reserved None entry.</summary>
  public sealed class BoundaryTypeTests
  {
    [Theory]
    [InlineData(EnBoundaryKind.None, true, true)]
    [InlineData(EnBoundaryKind.Wall, true, false)]
    [InlineData(EnBoundaryKind.None, false, false)]
    [InlineData(EnBoundaryKind.Wall, false, true)]
    [InlineData(EnBoundaryKind.Slab, false, true)]
    [InlineData(EnBoundaryKind.Railing, false, true)]
    [InlineData((EnBoundaryKind)99, false, false)]
    [InlineData((EnBoundaryKind)99, true, false)]
    public void IsValidBoundaryKind_NoneExactlyOnEntryZero(EnBoundaryKind kind, bool isEntryZero, bool expected)
    {
      // Act/Assert: None only on entry 0, and only defined kinds.
      Assert.Equal(expected, MapRules.IsValidBoundaryKind(kind, isEntryZero));
    }

    [Theory]
    [InlineData(EnBoundaryFlags.None, true, true)]
    [InlineData(EnBoundaryFlags.BlocksMovement, true, false)]
    [InlineData(EnBoundaryFlags.None, false, true)]
    [InlineData(EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, false, true)]
    [InlineData((EnBoundaryFlags)8, false, false)]
    [InlineData((EnBoundaryFlags)(1 | 128), false, false)]
    public void IsValidBoundaryFlags_DefinedBitsAndNoneOnEntryZero(EnBoundaryFlags flags, bool isEntryZero, bool expected)
    {
      // Act/Assert: Only defined bits; entry 0 has no flags.
      Assert.Equal(expected, MapRules.IsValidBoundaryFlags(flags, isEntryZero));
    }

    [Theory]
    [InlineData(0f, true, true)]
    [InlineData(0.5f, true, false)]
    [InlineData(0.5f, false, true)]
    [InlineData(0.001f, false, true)]
    [InlineData(0.999f, false, true)]
    [InlineData(0f, false, false)]
    [InlineData(1f, false, false)]
    [InlineData(-0.5f, false, false)]
    [InlineData(float.NaN, false, false)]
    [InlineData(float.PositiveInfinity, false, false)]
    [InlineData(float.NegativeInfinity, false, false)]
    public void IsValidBoundaryThickness_ZeroOnEntryZeroElseOpenUnitRange(float thickness, bool isEntryZero, bool expected)
    {
      // Act/Assert: Entry 0 has thickness 0; others are finite with 0 < thickness < 1.
      Assert.Equal(expected, MapRules.IsValidBoundaryThickness(thickness, isEntryZero));
    }
  }

  /// <summary>Unit rotations.</summary>
  public sealed class RotationTests
  {
    [Fact]
    public void IsUnitRotation_IdentityAndNormalized_AreValid()
    {
      // Arrange: Identity and a normalized arbitrary rotation.
      var turned = Quaternion.CreateFromYawPitchRoll(0.3f, 1.1f, -2f);

      // Act/Assert: Both are unit quaternions.
      Assert.True(MapRules.IsUnitRotation(Quaternion.Identity), "Identity should be a unit rotation.");
      Assert.True(MapRules.IsUnitRotation(turned), $"{turned} should be a unit rotation.");
    }

    [Fact]
    public void IsUnitRotation_LengthWithinEpsilon_IsValid()
    {
      // Arrange: Lengths just inside the tolerance on both sides.
      var epsilon = MapTolerances.RotationEpsilon;

      // Act/Assert: Within the epsilon still counts as unit.
      Assert.True(MapRules.IsUnitRotation(new Quaternion(0f, 0f, 0f, 1f + epsilon * 0.5f)), "Length just above 1 within epsilon should be accepted.");
      Assert.True(MapRules.IsUnitRotation(new Quaternion(0f, 0f, 0f, 1f - epsilon * 0.5f)), "Length just below 1 within epsilon should be accepted.");
    }

    [Fact]
    public void IsUnitRotation_LengthBeyondEpsilon_IsInvalid()
    {
      // Arrange: Lengths just outside the tolerance, a scaled quaternion and the zero quaternion.
      var epsilon = MapTolerances.RotationEpsilon;

      // Act/Assert: None is a unit quaternion.
      Assert.False(MapRules.IsUnitRotation(new Quaternion(0f, 0f, 0f, 1f + epsilon * 2f)), "Length above 1 past epsilon should be rejected.");
      Assert.False(MapRules.IsUnitRotation(new Quaternion(0f, 0f, 0f, 1f - epsilon * 2f)), "Length below 1 past epsilon should be rejected.");
      Assert.False(MapRules.IsUnitRotation(Quaternion.Identity * 2f), "Doubled identity should be rejected.");
      Assert.False(MapRules.IsUnitRotation(default), "Zero quaternion should be rejected.");
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void IsUnitRotation_NonFinite_IsInvalid(float value)
    {
      // Act/Assert: A non-finite component is never a unit rotation.
      Assert.False(MapRules.IsUnitRotation(new Quaternion(value, 0f, 0f, 1f)), $"Rotation with X = {value} should be rejected.");
    }
  }

  /// <summary>Feature directions.</summary>
  public sealed class FeatureDirectionTests
  {
    [Theory]
    [InlineData(EnFeatureKind.Stairs, EnDir.N, true)]
    [InlineData(EnFeatureKind.Ramp, EnDir.W, true)]
    [InlineData(EnFeatureKind.Stairs, null, false)]
    [InlineData(EnFeatureKind.Ramp, EnDir.NE, false)]
    [InlineData(EnFeatureKind.Ladder, null, true)]
    [InlineData(EnFeatureKind.Rope, null, true)]
    [InlineData(EnFeatureKind.Ladder, EnDir.N, false)]
    [InlineData(EnFeatureKind.Rope, EnDir.SW, false)]
    public void IsValidFeatureDirection_CardinalExactlyWhenKindNeedsOne(EnFeatureKind kind, EnDir? direction, bool expected)
    {
      // Act/Assert: Stairs and ramps need a cardinal direction; ladders and ropes take none.
      Assert.Equal(expected, MapRules.IsValidFeatureDirection(kind, direction));
    }
  }

  /// <summary>Entity POI links.</summary>
  public sealed class PoiLinkTests
  {
    [Theory]
    [InlineData(EnEntityKind.Poi, true)]
    [InlineData(EnEntityKind.Marker, false)]
    [InlineData(EnEntityKind.Prop, false)]
    [InlineData(EnEntityKind.Spawn, false)]
    public void IsValidPoiLink_WithId_ValidOnlyForPoi(EnEntityKind kind, bool expected)
    {
      // Act/Assert: A non-empty id belongs on POI entities only.
      Assert.Equal(expected, MapRules.IsValidPoiLink(kind, new Guid("0b6f2c1e-4d5a-4f7b-9c3e-2a1d8e6f5b40")));
    }

    [Theory]
    [InlineData(EnEntityKind.Poi, false)]
    [InlineData(EnEntityKind.Marker, true)]
    [InlineData(EnEntityKind.Spawn, true)]
    public void IsValidPoiLink_WithoutId_ValidOnlyForNonPoi(EnEntityKind kind, bool expected)
    {
      // Act/Assert: A POI entity needs an id; others have none.
      Assert.Equal(expected, MapRules.IsValidPoiLink(kind, null));
    }

    [Theory]
    [InlineData(EnEntityKind.Poi)]
    [InlineData(EnEntityKind.Marker)]
    public void IsValidPoiLink_EmptyId_IsInvalid(EnEntityKind kind)
    {
      // Act/Assert: Guid.Empty is never a valid link.
      Assert.False(MapRules.IsValidPoiLink(kind, Guid.Empty), $"Empty link should be invalid for {kind}.");
    }
  }

  /// <summary>Whether two cell owners lie under a passage's two areas, one each.</summary>
  public sealed class OwnersBetweenTests
  {
    /// <summary>Root 1 with children 2 and 3; 4 under 2.</summary>
    private static LilMap Sample()
    {
      var map = new LilMap();
      int[] parents = [0, 1, 1, 2];
      for (var index = 0; index < parents.Length; index++)
        map.Areas.Add(new LilMapArea { Id = index + 1, ParentId = parents[index] });
      return map;
    }

    /// <summary>A passage between areas 2 and 3.</summary>
    private static readonly LilPassage Passage = new() { Id = 1, AreaA = 2, AreaB = 3 };

    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    public void AreOwnersBetween_OnePerArea_EitherOrder_IsTrue(int first, int second)
    {
      // Act/Assert: One owner under each area, in either order, descendants included.
      Assert.True(MapRules.AreOwnersBetween(Sample(), first, second, Passage), $"Owners {first} and {second} should lie between the passage areas.");
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(3, 3)]
    public void AreOwnersBetween_BothUnderOneArea_IsFalse(int first, int second)
    {
      // Act/Assert: Both owners under the same area.
      Assert.False(MapRules.AreOwnersBetween(Sample(), first, second, Passage), $"Owners {first} and {second} are under one area.");
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(0, 3)]
    [InlineData(2, 0)]
    public void AreOwnersBetween_OwnerOutsideOrUnowned_IsFalse(int first, int second)
    {
      // Act/Assert: The root is under neither area; an unowned cell is under nothing.
      Assert.False(MapRules.AreOwnersBetween(Sample(), first, second, Passage), $"Owners {first} and {second} should not lie between the passage areas.");
    }
  }
}
