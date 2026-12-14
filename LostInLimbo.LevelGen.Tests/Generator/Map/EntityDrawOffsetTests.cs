using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Thickness;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>
/// Tests of <see cref="EntityDrawOffset"/> on <see cref="Helpers.TestMaps.Thickness"/> (0.25 m slabs, 0.15 m walls). The
/// realizer's own cases stay in <c>MapRealizerPlaceholderTests.EntityOffsetTests</c>.
/// </summary>
public sealed class EntityDrawOffsetTests
{
  /// <summary>Tolerance of vector comparisons, metres.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Whether two vectors are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= Tolerance;

  [Fact]
  public void Of_BodyInTheCorridor_OffsetsCancelAlongX()
  {
    // Arrange: A 1 m crate filling the corridor between the walls on planes X = 3 and X = 4.
    var editor = CreateEditor(3);
    var crate = editor.Map.Entities.Count + 1;
    editor.Map.Entities.Add(new()
    {
      Id = crate, Kind = EnEntityKind.Prop, Type = Crate, SpaceId = Space, Position = new Vector3(3.5f, 1.5f, 0f), Anchor = new LilPoint(3, 1, 0),
    });

    // Act
    var offset = EntityDrawOffset.Of(editor.Map, editor.Map.Entities[crate - 1]);

    // Assert: Only up off the floor; the two walls push it back and forth by the same amount.
    Assert.True(Near(offset, new Vector3(0f, 0f, SlabThickness / 2)), $"Offset {offset}.");
  }

  [Fact]
  public void DrawnBox_GridEntity_IsItsBoxPlusItsOffset()
  {
    // Arrange: The 3 m storey's table, 0.4 m from walls, standing on the floor.
    var map = Create();
    var table = map.Entities[0];

    // Act
    var (min, max) = EntityDrawOffset.DrawnBox(map, table, map.EntityTypes[table.Type], table);

    // Assert: Lifted by half the slab.
    Assert.True(Near(min, new Vector3(0.6f, 1.2f, SlabThickness / 2)), $"Min {min}.");
    Assert.True(Near(max, new Vector3(1.4f, 1.8f, TableTop + SlabThickness / 2)), $"Max {max}.");
  }

  [Fact]
  public void DrawnBox_CarriedEntity_TakesItsRootsOffset()
  {
    // Arrange: Keys on the table flush with the south wall; the keys touch no boundary themselves.
    var editor = CreateEditor(3);
    var table = editor.AddEntity(Grid(Table, new Vector3(1.5f, 0.3f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));
    var keys = editor.AddEntity(On(table, Keys, new Vector3(1.5f, 0.3f, TableTop), new LilPoint(1, 0, 0)));
    var map = editor.Map;

    // Act
    var (min, max) = EntityDrawOffset.DrawnBox(map, map.Entities[keys - 1], map.EntityTypes[Keys], map.Entities[table - 1]);

    // Assert: The keys' box moved off the wall and the floor as the table is.
    var offset = new Vector3(0f, WallThickness / 2, SlabThickness / 2);
    Assert.True(Near(min, new Vector3(1.45f, 0.27f, TableTop) + offset), $"Min {min}.");
    Assert.True(Near(max, new Vector3(1.55f, 0.33f, TableTop + 0.02f) + offset), $"Max {max}.");
  }
}
