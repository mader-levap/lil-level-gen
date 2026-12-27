using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Pictures.Scenes;
using LostInLimbo.LevelGen.Support.Catalogs;

namespace LostInLimbo.LevelGen.Pictures.TopDown;

/// <summary>
/// A room of home, generated alone by its builder, as boxes to be seen from above: floor, walls, door, windows, and everything in it where
/// the library draws it. No ceiling and no lamps under it. Deterministic.
/// </summary>
internal static class FurnishedRoom
{
  /// <summary>Id of the map's only space.</summary>
  private const int SpaceId = 1;

  /// <summary>Color of walls that don't reach the ceiling.</summary>
  public const string LowWallColor = "#e88fa8";

  /// <summary>Thickness of the drawn floor, meters.</summary>
  private const float FloorThickness = 0.1f;

  /// <summary>Generate a room and collect its boxes.</summary>
  /// <param name="builder">Its builder, perhaps with tuning of its own.</param>
  /// <param name="size">Its size in cells.</param>
  /// <param name="seed">Seed of the world.</param>
  /// <param name="colorOf">Color <c>#rrggbb</c> of a thing by the tags of its asset; null leaves it out.</param>
  /// <returns>The boxes; they may overlap. Walls inside the room that don't reach its ceiling have a color of their own.</returns>
  /// <exception cref="InvalidOperationException">The room can't be built.</exception>
  public static IReadOnlyList<SceneBox> Boxes(AMapBuilder builder, LilPoint size, long seed, Func<IReadOnlyList<string>, string?> colorOf) =>
    Boxes(Generate(builder, size, seed), size, colorOf);

  /// <summary>Collect the boxes of a room on a map.</summary>
  /// <param name="map">The map; the room is in its only space, from the origin on.</param>
  /// <param name="size">Size of the room in cells.</param>
  /// <param name="colorOf">Color <c>#rrggbb</c> of a thing by the tags of its asset; null leaves it out.</param>
  /// <returns>The boxes; they may overlap. Walls inside the room that don't reach its ceiling have a color of their own.</returns>
  public static IReadOnlyList<SceneBox> Boxes(LilMap map, LilPoint size, Func<IReadOnlyList<string>, string?> colorOf)
  {
    var boxes = new List<SceneBox> { Box(new Vector3(0, 0, -FloorThickness), new Vector3(size.X, size.Y, 0), SceneFinish.Floor) };
    AddWalls(map, size, boxes);
    AddOpenings(map, size, boxes);
    foreach (var entity in map.Entities.Where(entity => !entity.Removed && entity.Kind == EnEntityKind.Prop))
    {
      var type = map.EntityTypes[entity.Type];
      if (colorOf(HomeCatalog.Shared.Assets.Assets[map.Strings[type.Key]].Tags) is not { } color) continue;
      var shift = entity.Support == 0 ? DrawnFit.Of(map, entity).Shift : DrawnFit.Of(map, map.Entities[entity.Support - 1]).Shift;
      var (min, max) = EntityFootprint.WorldBox(entity, type);
      boxes.Add(Box(min + shift, max + shift, SceneFinish.Custom(color)));
    }
    return boxes;
  }

  /// <summary>Run the map generator with one room as its root.</summary>
  private static LilMap Generate(AMapBuilder builder, LilPoint size, long seed)
  {
    var defaults = CnfLevelGeneration.Default;
    var config = defaults with
    {
      General = defaults.General with { Seed = seed }, Map = defaults.Map with { Start = new CnfMapStart { Builder = builder.Name, Size = size } },
    };
    var world = new LilWorld { Meta = new LilWorldMeta { Catalog = HomeCatalog.Shared }, Graph = new LilGraph() };
    var generator = new MapGenerator(config, world, builder, name => name == builder.Name ? builder : null);
    while (!generator.IsComplete())
    {
      var step = generator.ExecuteStep();
      if (step.Outcome != EnGenerationOutcome.Success)
        throw new InvalidOperationException($"The room {builder.Name} {size}, seed {seed}, failed: {step.Result.Summary()}");
    }
    return world.Map;
  }

  /// <summary>Add the walls, thickness and all, as if they had no doors and windows.</summary>
  private static void AddWalls(LilMap map, LilPoint size, List<SceneBox> boxes)
  {
    var space = map.Spaces[SpaceId - 1];
    foreach (var cell in new LilBox(default, size).Cells())
      foreach (var side in new[] { EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus })
      {
        var place = FaceAddressing.FaceOf(cell, side).Face;
        var face = space.GetFace(place);
        if (face.BoundaryType == 0) continue;
        var isX = place.Axis == EnDimension.X;
        var half = map.BoundaryTypes[face.BoundaryType].Thickness / 2;
        var min = new Vector3(place.Cell.X, place.Cell.Y, place.Cell.Z);
        var max = min + new Vector3(isX ? 0 : 1, isX ? 1 : 0, 1);
        var across = isX ? new Vector3(half, 0, 0) : new Vector3(0, half, 0);
        var isLow = cell.Z + 1 < size.Z && space.GetFace(FaceAddressing.FaceOf(cell with { Z = size.Z - 1 }, side).Face).BoundaryType == 0;
        boxes.Add(Box(min - across, max + across, isLow ? SceneFinish.Custom(LowWallColor) : SceneFinish.Wall));
      }
  }

  /// <summary>
  /// Add the doors and windows in walls, as wide as their holes. A hole is often narrower than the cells it is cut in; the rest is wall.
  /// </summary>
  private static void AddOpenings(LilMap map, LilPoint size, List<SceneBox> boxes)
  {
    foreach (var opening in map.Openings.Where(opening => !opening.Removed && opening.Rect.Axis != EnDimension.Z))
    {
      var (rect, inset) = (opening.Rect, opening.Inset);
      var half = map.BoundaryTypes[map.Spaces[SpaceId - 1].GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType].Thickness / 2;
      var (minU, maxU) = (rect.MinU + inset.MinU, rect.MaxU - inset.MaxU);
      // Above all walls: seen from above, an opening shows through the wall over it.
      var (minZ, maxZ) = (size.Z, size.Z + rect.MaxV);
      var (min, max) = rect.Axis == EnDimension.X
        ? (new Vector3(rect.Plane - half, minU, minZ), new Vector3(rect.Plane + half, maxU, maxZ))
        : (new Vector3(minU, rect.Plane - half, minZ), new Vector3(maxU, rect.Plane + half, maxZ));
      boxes.Add(Box(min, max, opening.Kind == EnOpeningKind.Window ? "window" : "door"));
    }
  }

  /// <summary>A box of one finish.</summary>
  private static SceneBox Box(Vector3 min, Vector3 max, string finish) => new(EnBoxKind.Panel, min, max, finish, finish, finish);
}
