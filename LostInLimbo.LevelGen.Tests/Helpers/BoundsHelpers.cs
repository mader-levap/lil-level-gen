using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Bounds assertions for tests of <see cref="LostInLimbo.LevelGen.Api.Editor.LevelMapEditor"/> writes.</summary>
internal static class BoundsHelpers
{
  /// <summary>
  /// Asserts that every stored bounds equals the tight box computed from scratch from the grids: spaces over
  /// their cells in use, areas over the cells owned by them and their same-space live descendants.
  /// </summary>
  public static void AssertBoundsTight(LilMap map)
  {
    var spaceBoxes = new Dictionary<int, (LilPoint Min, LilPoint Max)>();
    var areaBoxes = new Dictionary<int, (LilPoint Min, LilPoint Max)>();
    foreach (var space in map.Spaces.Live())
    {
      foreach (var key in space.Geometry.SortedKeys)
      {
        space.Geometry.TryGet(key, out var chunk);
        for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        {
          if (chunk!.Cells[index].Fill != EnCellFill.Empty) Grow(spaceBoxes, space.Id, ChunkAddressing.CellAt(chunk.Origin, index));
        }
      }

      foreach (var key in space.Owners.SortedKeys)
      {
        space.Owners.TryGet(key, out var chunk);
        for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        {
          var owner = chunk!.Owner[index];
          if (owner == 0) continue;
          var cell = ChunkAddressing.CellAt(chunk.Origin, index);
          Grow(spaceBoxes, space.Id, cell);
          for (var areaId = owner; areaId != 0; areaId = map.Areas[areaId - 1].ParentId)
          {
            if (map.Areas[areaId - 1].SpaceId == space.Id) Grow(areaBoxes, areaId, cell);
          }
        }
      }
    }

    foreach (var space in map.Spaces)
      Assert.True(ToBox(spaceBoxes, space.Id) == space.Bounds, $"Space {space.Id}: stored {space.Bounds}, expected {ToBox(spaceBoxes, space.Id)}.");
    foreach (var area in map.Areas)
      Assert.True(ToBox(areaBoxes, area.Id) == area.Bounds, $"Area {area.Id}: stored {area.Bounds}, expected {ToBox(areaBoxes, area.Id)}.");

    static void Grow(Dictionary<int, (LilPoint Min, LilPoint Max)> boxes, int id, LilPoint cell)
    {
      boxes[id] = boxes.TryGetValue(id, out var box)
        ? (new LilPoint(Math.Min(box.Min.X, cell.X), Math.Min(box.Min.Y, cell.Y), Math.Min(box.Min.Z, cell.Z)),
           new LilPoint(Math.Max(box.Max.X, cell.X), Math.Max(box.Max.Y, cell.Y), Math.Max(box.Max.Z, cell.Z)))
        : (cell, cell);
    }

    static LilBox? ToBox(Dictionary<int, (LilPoint Min, LilPoint Max)> boxes, int id) =>
      boxes.TryGetValue(id, out var box) ? Box(box.Min.X, box.Min.Y, box.Min.Z, box.Max.X, box.Max.Y, box.Max.Z) : null;
  }
}
