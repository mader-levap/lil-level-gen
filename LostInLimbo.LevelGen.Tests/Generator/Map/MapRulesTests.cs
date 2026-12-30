using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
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

  /// <summary>Outer walls of an area.</summary>
  public sealed class FacadeTests
  {
    /// <summary>A wall on plane Y = 0 from x = 1, with bays or without.</summary>
    private static LilFacade Wall(int length, params int[] bays) => new() { Rect = new LilFaceRect(EnDimension.Y, 0, 1, 0, length, 3), Bays = [.. bays] };

    /// <summary>Facades of one area, by name, and what the problem says (null = none).</summary>
    private static readonly Dictionary<string, (LilFacade[] Facades, string? Problem)> Cases = new()
    {
      ["none"] = ([], null),
      ["without bays"] = ([Wall(1)], null),
      ["bays of 2 and 3"] = ([Wall(8, 3, 2, 3)], null),
      ["facing the other way"] = ([Wall(4, 2, 2) with { Front = EnFaceSide.B }], null),
      ["side by side and above"] = ([Wall(4, 2, 2), Wall(4) with { Rect = new LilFaceRect(EnDimension.Y, 0, 5, 0, 4, 3) },
        Wall(4) with { Rect = new LilFaceRect(EnDimension.Y, 0, 1, 3, 4, 3) }, Wall(4) with { Rect = new LilFaceRect(EnDimension.Y, 6, 1, 0, 4, 3) },
        Wall(4) with { Rect = new LilFaceRect(EnDimension.X, 0, 1, 0, 4, 3) }], null),
      ["a floor"] = ([Wall(4) with { Rect = new LilFaceRect(EnDimension.Z, 0, 1, 0, 4, 3) }], "Facade 0 lies on Z faces"),
      ["nothing"] = ([Wall(4), new LilFacade()], "Facade 1 has rect"),
      ["beyond the limits"] = ([Wall(4) with { Rect = new LilFaceRect(EnDimension.Y, 0, CoordinateLimits.MaxCell, 0, 4, 3) }], "outside the coordinate limits"),
      ["undefined front"] = ([Wall(4) with { Front = (EnFaceSide)2 }], "undefined front 2"),
      ["bay of 1"] = ([Wall(4, 3, 1)], "a bay is 1 cells wide"),
      ["bay of 4"] = ([Wall(4, 4)], "a bay is 4 cells wide"),
      ["bays too long"] = ([Wall(4, 2, 3)], "its bays add up to 5 cells, but it is 4 long"),
      ["bays too short"] = ([Wall(4, 3)], "its bays add up to 3 cells, but it is 4 long"),
      ["overlap in one corner"] = ([Wall(4), Wall(1) with { Rect = new LilFaceRect(EnDimension.Y, 0, 4, 2, 4, 3) }], "Facades 0 and 1 overlap"),
    };

    /// <summary>Names of <see cref="Cases"/>.</summary>
    public static TheoryData<string> Names => new(Cases.Keys);

    [Theory]
    [MemberData(nameof(Names))]
    public void FindFacadeProblem_NamesTheFirstProblem(string name)
    {
      // Act: Check them.
      var (facades, expected) = Cases[name];
      var problem = MapRules.FindFacadeProblem(facades);

      // Assert: None, or one that says what is wrong.
      if (expected is null) Assert.True(problem is null, problem);
      else Assert.Contains(expected, problem);
    }
  }

  /// <summary>Sizes of the two ends of a portal.</summary>
  public sealed class PortalSizeTests
  {
    [Theory]
    [InlineData(1, 2, EnQuarterTurn.R0, true)]
    [InlineData(1, 2, EnQuarterTurn.R180, true)]
    [InlineData(1, 2, EnQuarterTurn.R90, false)]
    [InlineData(2, 1, EnQuarterTurn.R90, true)]
    [InlineData(2, 1, EnQuarterTurn.R270, true)]
    [InlineData(2, 1, EnQuarterTurn.R0, false)]
    [InlineData(1, 1, EnQuarterTurn.R0, false)] // one side alike
    [InlineData(2, 2, EnQuarterTurn.R0, false)]
    [InlineData(1, 1, EnQuarterTurn.R90, false)]
    [InlineData(2, 2, EnQuarterTurn.R90, false)]
    public void PortalSizesMatch_AgainstA1By2End_NeedsBothSidesAlikeUnderTheTurn(int toU, int toV, EnQuarterTurn turn, bool expected)
    {
      // Arrange: A 1 × 2 end and one of the given size.
      var from = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2);
      var to = new LilFaceRect(EnDimension.Y, 5, 3, 0, toU, toV);

      // Act: Compare them.
      var matches = MapRules.PortalSizesMatch(from, to, turn);

      // Assert: As expected.
      Assert.True(matches == expected, $"1 × 2 against {toU} × {toV} under {turn}: {matches}.");
    }
  }

  /// <summary>The order locks are kept in.</summary>
  public sealed class LockOrderTests
  {
    [Theory]
    [InlineData(0, 1, 0, 1, 0)]
    [InlineData(0, 1, 0, 2, -1)]
    [InlineData(0, 2, 0, 1, 1)]
    [InlineData(0, 2, 1, 1, -1)] // the type counts before the POI
    [InlineData(1, 1, 0, 2, 1)]
    public void CompareLocks_OrdersByTypeThenPoi(byte leftType, int leftPoi, byte rightType, int rightPoi, int expected)
    {
      // Arrange: Two locks.
      var left = new LilCondition { Type = (EnConditionType)leftType, RequiresPoi = new Guid(leftPoi, 0, 0, new byte[8]) };
      var right = new LilCondition { Type = (EnConditionType)rightType, RequiresPoi = new Guid(rightPoi, 0, 0, new byte[8]) };

      // Act: Compare them.
      var order = Math.Sign(MapRules.CompareLocks(left, right));

      // Assert: As expected.
      Assert.True(order == expected, $"Type {leftType}, POI {leftPoi} against type {rightType}, POI {rightPoi}: {order}.");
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

  /// <summary>Where an entity's position may lie.</summary>
  public sealed class PositionTests
  {
    /// <summary>Cells x 1..2, y 3..3, z 5..7.</summary>
    private static readonly LilBox Cells = new(new LilPoint(1, 3, 5), new LilPoint(2, 1, 3));

    [Theory]
    [InlineData(1f, 3f, 5f, true)]
    [InlineData(3f, 4f, 8f, true)]
    [InlineData(0.99f, 3.5f, 6f, false)]
    [InlineData(3.01f, 3.5f, 6f, false)]
    [InlineData(2f, 2.99f, 6f, false)]
    [InlineData(2f, 4.01f, 6f, false)]
    [InlineData(2f, 3.5f, 4.99f, false)]
    [InlineData(2f, 3.5f, 8.01f, false)]
    public void IsInCellsBox_IsTheClosedBox_OnEveryAxis(float x, float y, float z, bool expected)
    {
      // Act/Assert: Both corners belong to the box; a centimeter past any side doesn't.
      Assert.True(expected == MapRules.IsInCellsBox(new Vector3(x, y, z), Cells), $"({x}, {y}, {z}) in {Cells} should be {expected}.");
    }

    [Theory]
    [InlineData((ushort)0)]
    [InlineData((ushort)2)]
    public void IsPositionPlaced_CarriedWithoutAUsableType_IsUnknown_OnTheGridItNeedsNoType(ushort type)
    {
      // Arrange: A map with one usable type (index 1), and an entity of the "none" type or one past the table, inside its anchor cell.
      var map = new LilMap();
      map.EntityTypes.Add(new LilEntityType { Id = 1, Key = 1, Box = new(Vector3.Zero, Vector3.One), Occupancy = EnOccupancy.Body });
      var entity = new LilEntity { Id = 2, Type = type, SpaceId = 1, Position = new Vector3(0.5f), Rotation = Quaternion.Identity };

      // Act: Placed on the grid, and carried by entity 1.
      var onGrid = MapRules.IsPositionPlaced(map, entity);
      entity.Support = 1;
      var carried = MapRules.IsPositionPlaced(map, entity);

      // Assert: The anchor cell is known; a carried entity's own footprint is not.
      Assert.True(onGrid == true, $"On the grid: {onGrid}.");
      Assert.True(carried is null, $"Carried: {carried}.");
    }
  }

  /// <summary>Entity type boxes.</summary>
  public sealed class EntityTypeBoxTests
  {
    [Theory]
    [InlineData(1f, 1f, 1f, true, true)]
    [InlineData(0f, 1f, 1f, false, true)]
    [InlineData(1f, 0f, 1f, false, true)]
    [InlineData(1f, 1f, 0f, false, true)]
    [InlineData(0f, 0f, 0f, false, true)]
    [InlineData(-1f, 1f, 1f, false, false)]
    [InlineData(1f, -1f, 1f, false, false)]
    [InlineData(1f, 1f, -1f, false, false)]
    public void IsValidEntityTypeBox_BodyNeedsVolume_OthersMayBeFlat(float x, float y, float z, bool asBody, bool asSurface)
    {
      // Arrange: A box from the pivot to (x, y, z).
      var max = new Vector3(x, y, z);

      // Act/Assert: No axis of a body may be flat; no axis of anything may be turned around.
      Assert.True(asBody == MapRules.IsValidEntityTypeBox(Vector3.Zero, max, EnOccupancy.Body, false), $"Body to {max} should be {asBody}.");
      Assert.True(asSurface == MapRules.IsValidEntityTypeBox(Vector3.Zero, max, EnOccupancy.Surface, false), $"Surface item to {max} should be {asSurface}.");
    }

    [Theory]
    [InlineData(64f, 64f, 64f, true)]
    [InlineData(64f, 64f, 64.1f, false)]
    [InlineData(64.1f, 64f, 64f, false)]
    [InlineData(0.7f, 200f, 1.7f, true)] // a path along a very long room
    [InlineData(5000f, 0.1f, 52f, true)] // thinner than a cell: counts as one
    [InlineData(0.1f, 5000f, 53f, false)]
    public void IsValidEntityTypeBox_FitsIntoTheMostCells(float x, float y, float z, bool isValid)
    {
      // Arrange: A box of that size around the pivot.
      var max = new Vector3(x, y, z) / 2;

      // Act/Assert: Whether it has a body or not.
      foreach (var occupancy in new[] { EnOccupancy.Body, EnOccupancy.Surface, EnOccupancy.None })
        Assert.True(isValid == MapRules.IsValidEntityTypeBox(-max, max, occupancy, false), $"{occupancy} of {x} × {y} × {z} m should be {isValid}.");
    }
  }

  /// <summary>The turn that makes something face a direction.</summary>
  public sealed class YawTests
  {
    [Theory]
    [InlineData(EnDir.N, 0f, 1f)]
    [InlineData(EnDir.E, 1f, 0f)]
    [InlineData(EnDir.S, 0f, -1f)]
    [InlineData(EnDir.W, -1f, 0f)]
    public void YawToward_PointsForwardInTheDirection_AndKeepsUp(EnDir direction, float x, float y)
    {
      // Act: Forward (+Y) and up, turned.
      var yaw = MapRules.YawToward(direction);
      var (forward, up) = (Vector3.Transform(Vector3.UnitY, yaw), Vector3.Transform(Vector3.UnitZ, yaw));

      // Assert: Forward points in the direction, up stays.
      Assert.True(Vector3.Distance(forward, new Vector3(x, y, 0f)) < 1e-5f, $"{direction}: forward {forward}.");
      Assert.True(Vector3.Distance(up, Vector3.UnitZ) < 1e-5f, $"{direction}: up {up}.");
    }

    [Theory]
    [InlineData(EnDir.NE)]
    [InlineData(EnDir.SW)]
    public void YawToward_Diagonal_Throws(EnDir direction)
    {
      // Act/Assert: Only the four cardinal directions are allowed.
      Assert.Throws<ArgumentOutOfRangeException>(() => MapRules.YawToward(direction));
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
