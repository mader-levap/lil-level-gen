using System;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Where an entity is drawn: its logical position moved off the boundaries it rests on, since logical positions lie on
/// the grid planes while boundaries are centred on them. Shared by realization and the boundary-volume placement rule,
/// so what is checked is exactly what is drawn. Deterministic.
/// </summary>
internal static class EntityDrawOffset
{
  /// <summary>The six cell faces, in <see cref="EnMount"/> order.</summary>
  private static readonly EnMount[] Directions =
    [EnMount.Floor, EnMount.Ceiling, EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus];

  /// <summary>
  /// Offset of an entity's piece from its logical position: away from the mounted boundary and, for a body, from
  /// every boundary its box touches (within <see cref="MapTolerances.PositionEpsilon"/>), by half the thickest
  /// boundary on that side of its footprint. A carried entity is drawn with its root's offset (pass the root).
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="entity">An entity on the grid with a sound footprint, in a live space; need not be in the map yet.</param>
  /// <returns>The offset, metres.</returns>
  public static Vector3 Of(LilMap map, LilEntity entity) =>
    Of(map, entity, EntityFootprint.WorldBoxAndCells(entity, map.EntityTypes[entity.Type]));

  /// <summary>
  /// The world box an entity is drawn with: its logical world box (<see cref="EntityFootprint.WorldBox"/>) moved by its
  /// root's offset (<see cref="Of(LilMap, LilEntity)"/>).
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="entity">The entity.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="root">The entity on the grid at the bottom of its chain: itself when it isn't carried.</param>
  /// <returns>Minimum and maximum corner, metres.</returns>
  public static (Vector3 Min, Vector3 Max) DrawnBox(LilMap map, LilEntity entity, LilEntityType type, LilEntity root)
  {
    var offset = ReferenceEquals(root, entity) ? Of(map, entity, EntityFootprint.WorldBoxAndCells(entity, type)) : Of(map, root);
    var (min, max) = EntityFootprint.WorldBox(entity, type);
    return (min + offset, max + offset);
  }

  /// <summary>As <see cref="Of(LilMap, LilEntity)"/>, with the entity's world box and footprint computed.</summary>
  private static Vector3 Of(LilMap map, LilEntity entity, ((Vector3 Min, Vector3 Max) World, LilBox Cells) footprint)
  {
    var type = map.EntityTypes[entity.Type];
    var faces = map.Spaces[entity.SpaceId - 1].CreateAccessor();
    var (world, cells) = footprint;
    var body = (type.Occupancy & EnOccupancy.Body) != 0;
    var offset = Vector3.Zero;
    foreach (var direction in Directions)
    {
      if (direction != entity.Mount && !(body && Gap(direction, world, cells) <= MapTolerances.PositionEpsilon)) continue;
      var thickest = 0f;
      var layer = MapRules.MountedLayer(cells, direction);
      var (min, max) = (layer.Min, layer.Max);
      for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
      for (var x = min.X; x < max.X; x++)
      {
        var (face, _) = FaceAddressing.FaceOf(new LilPoint(x, y, z), direction);
        thickest = MathF.Max(thickest, map.BoundaryTypes[faces.GetFace(face).BoundaryType].Thickness);
      }
      offset -= Outward(direction) * (thickest / 2);
    }
    return offset;
  }

  /// <summary>Distance from a world box to the footprint's outer plane in a direction; ≤ 0 when touching.</summary>
  private static float Gap(EnMount direction, (Vector3 Min, Vector3 Max) world, LilBox cells)
  {
    var normal = Outward(direction);
    var positive = normal.X + normal.Y + normal.Z > 0;
    var max = new Vector3(cells.Max.X, cells.Max.Y, cells.Max.Z);
    var min = new Vector3(cells.Min.X, cells.Min.Y, cells.Min.Z);
    return positive ? Vector3.Dot(max - world.Max, normal) : Vector3.Dot(min - world.Min, normal);
  }

  /// <summary>Unit outward normal of a cell face.</summary>
  /// <param name="direction">A cell face (not <see cref="EnMount.None"/>).</param>
  /// <returns>The normal.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> names no face.</exception>
  public static Vector3 Outward(EnMount direction) => direction switch
  {
    EnMount.Floor => -Vector3.UnitZ,
    EnMount.Ceiling => Vector3.UnitZ,
    EnMount.XMinus => -Vector3.UnitX,
    EnMount.XPlus => Vector3.UnitX,
    EnMount.YMinus => -Vector3.UnitY,
    EnMount.YPlus => Vector3.UnitY,
    _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Not a cell face."),
  };
}
