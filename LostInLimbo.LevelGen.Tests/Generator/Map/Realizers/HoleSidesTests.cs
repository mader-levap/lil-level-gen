using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.HousePlan;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>
/// Tests of <see cref="HoleSides"/>: which sides of a hole start at a post, on every plane. Scenes are drawn as a slab on
/// Z = 0 with a hole from (2, 2) and walls under it; a side is named like the walls that would stand on it.
/// </summary>
public sealed class HoleSidesTests
{
  /// <summary>Thicknesses, metres.</summary>
  private const float Holed = 0.4f, Crossing = 0.5f, Thin = 0.2f;

  /// <summary>A scene: size of the slab, its missing faces, the panels crossing its plane, and the sides expected to be found when short enough.</summary>
  private sealed record Case(LilFaceRef[] Slab, LilFaceRef[] Gaps, LilFaceRef[] Walls, params LilFaceRef[][] Sides);

  /// <summary>A slab of cells from (0, 0) around a hole of a size, with 3 cells beyond it.</summary>
  private static LilFaceRef[] Around(int sizeX, int sizeY) => [.. SlabOn(0, sizeX + 5, sizeY + 5)];

  /// <summary>A hole from (2, 2).</summary>
  private static LilFaceRef[] Hole(int sizeX, int sizeY) => [.. SlabOn(0, sizeX, sizeY).Select(face => Z(face.Cell.X + 2, face.Cell.Y + 2, 0))];

  /// <summary>A row of edges along Y on a plane X, from y = 2.</summary>
  private static LilFaceRef[] OnX(int x, int length) => [.. Enumerable.Range(2, length).Select(y => X(x, y, 0))];

  /// <summary>A row of edges along X on a plane Y, from x = 2.</summary>
  private static LilFaceRef[] OnY(int y, int length) => [.. Enumerable.Range(2, length).Select(x => Y(x, y, 0))];

  /// <summary>Two walls that meet at (2, 2), on a side of the slab: the one in line with the hole's side on x = 2 first.</summary>
  private static LilFaceRef[] Corner(int z = -1) => [X(2, 0, z), X(2, 1, z), Y(0, 2, z), Y(1, 2, z)];

  /// <summary>A hole of a size where two walls meet.</summary>
  private static Case AtCorner(int sizeX, int sizeY) => new(Around(sizeX, sizeY), Hole(sizeX, sizeY), Corner(), OnX(2, sizeY), OnY(2, sizeX));

  /// <summary>Cases by name.</summary>
  private static readonly Dictionary<string, Case> Cases = new()
  {
    ["1 by 1"] = AtCorner(1, 1),
    ["2 by 2"] = AtCorner(2, 2),
    ["3 by 4"] = AtCorner(3, 4),
    ["4 by 4"] = AtCorner(4, 4),
    ["2 by 5"] = AtCorner(2, 5),
    ["5 by 5"] = AtCorner(5, 5),
    ["walls on the other side of the plane"] = new(Around(2, 2), Hole(2, 2), Corner(0), OnX(2, 2), OnY(2, 2)),
    ["walls on different sides of the plane"] = new(Around(2, 2), Hole(2, 2), [.. Corner()[..2], .. Corner(0)[2..]], OnX(2, 2), OnY(2, 2)),
    ["one wall leads to the corner"] = new(Around(2, 2), Hole(2, 2), Corner()[..2]),
    ["a wall stands on the other side"] = new(Around(2, 2), Hole(2, 2), [.. Corner(), Y(2, 2, -1), Y(3, 2, -1)]),
    ["a wall stands on part of a side"] = new(Around(2, 2), Hole(2, 2), [.. Corner(), Y(3, 2, -1)], OnX(2, 2)),
    ["posts at two corners"] = new(Around(2, 2), Hole(2, 2), [.. Corner(), X(4, 0, -1), X(4, 1, -1), Y(4, 2, -1), Y(5, 2, -1)], OnX(2, 2), OnY(2, 2), OnX(4, 2)),
    ["no walls"] = new(Around(2, 2), Hole(2, 2), []),
    ["inner corner of the outline"] = new([.. SlabOn(0, 4, 4)], Hole(2, 2), Corner()),
  };

  /// <summary>Every case name.</summary>
  public static TheoryData<string> Names() => [.. Cases.Keys];

  /// <summary>Ask at a side's edge, named like the wall that would stand on it.</summary>
  private static (bool Found, float Half) Ask(TurnedMap map, LilFaceRef edge)
  {
    var faces = map.Space.CreateAccessor();
    var along = edge.Axis == EnDimension.X ? EnDimension.Y : EnDimension.X;
    var found = HoleSides.TryGetPanel(map.Map, ref faces, map.Edge(edge.Cell, along), map.Axis(along), map.Axis(EnDimension.Z), out _, out var half);
    return (found, half);
  }

  [Theory]
  [MemberData(nameof(Names))]
  public void TryGetPanel_Hole_FindsExactlyTheShortSidesAtPosts_InEveryOrientation(string name)
  {
    var scene = Cases[name];
    for (var variant = 0; variant < 2 * TurnedMap.Orientations; variant++)
    {
      // Arrange: The scene in an orientation, the hole open or cut.
      var map = new TurnedMap(variant / 2);
      map.Build(scene.Slab, scene.Gaps.ToHashSet(), variant % 2 != 0, Holed);
      map.Build(scene.Walls, new HashSet<LilFaceRef>(), false, Crossing);
      // A side up to 4 long, up to 3 where it runs up and down.
      var expected = scene.Sides.Where(side => side.Length <= (map.Axis(side[0].Axis == EnDimension.X ? EnDimension.Y : EnDimension.X) == EnDimension.Z ? 3 : 4))
        .SelectMany(side => side).ToHashSet();

      for (var y = -1; y <= 11; y++)
      for (var x = -1; x <= 11; x++)
      foreach (var edge in new[] { X(x, y, 0), Y(x, y, 0) })
      {
        // Act/Assert: At every edge of the plane.
        var answer = expected.Contains(edge) ? (true, Crossing / 2) : (false, 0f);
        Assert.True(answer == Ask(map, edge), $"{name}, variant {variant}, {edge}: {Ask(map, edge)}, expected {answer}.");
      }
    }
  }

  [Fact]
  public void TryGetPanel_WallsOfTwoThicknesses_GivesEachSideTheOneInLineWithIt_InEveryOrientation()
  {
    for (var orientation = 0; orientation < TurnedMap.Orientations; orientation++)
    {
      // Arrange: A thin wall and a thick one meet at the hole.
      var map = new TurnedMap(orientation);
      map.Build(Around(2, 2), Hole(2, 2).ToHashSet(), false, Holed);
      map.Build(Corner()[..2], new HashSet<LilFaceRef>(), false, Thin);
      map.Build(Corner()[2..], new HashSet<LilFaceRef>(), false, Crossing);

      // Act/Assert: From both edges of each side.
      foreach (var edge in OnX(2, 2)) Assert.True((true, Thin / 2) == Ask(map, edge), $"Orientation {orientation}, {edge}: {Ask(map, edge)}.");
      foreach (var edge in OnY(2, 2)) Assert.True((true, Crossing / 2) == Ask(map, edge), $"Orientation {orientation}, {edge}: {Ask(map, edge)}.");
    }
  }

  [Fact]
  public void Limits_StayWithinANeighbouringChunk()
  {
    // Assert: A realizer looks for fillers one chunk around a change; a search plus the edge's own cell must fit.
    Assert.True(HoleSides.MaxLength + 1 < Math.Min(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY), $"Length {HoleSides.MaxLength}.");
    Assert.True(HoleSides.MaxHeight + 1 <= ChunkAddressing.ChunkSizeZ, $"Height {HoleSides.MaxHeight}.");
  }
}
