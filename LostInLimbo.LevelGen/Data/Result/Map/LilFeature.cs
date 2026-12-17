using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Geometry spanning a box of cells that plain cells can't express: stairs or ramps, or climbing aids
/// such as ladders and ropes (D2). Every cell of <see cref="Box"/> is a feature cell with this id; faces
/// inside the box are empty.
/// </summary>
public sealed record LilFeature : IMapObject
{
  /// <inheritdoc/>
  public int Id { get; set; }

  /// <inheritdoc/>
  public bool Removed { get; set; }

  /// <summary>Id of the space the feature lies in.</summary>
  public int SpaceId { get; set; }

  /// <summary>Kind of feature.</summary>
  public EnFeatureKind Kind { get; set; }

  /// <summary>Cells the feature occupies.</summary>
  public LilBox Box { get; set; }

  /// <summary>Stairs and ramps: cardinal direction of ascent (required); <see langword="null"/> for other kinds.</summary>
  public EnDir? Direction { get; set; }

  /// <summary>Ladders and ropes: what it hangs on; <see cref="EnMount.None"/> for other kinds or free-standing.</summary>
  public EnMount Mount { get; set; }

  /// <summary>Stairs: how the flights lie in the box (not <see cref="EnFeatureShape.None"/>); <see cref="EnFeatureShape.None"/> for other kinds.</summary>
  public EnFeatureShape Shape { get; set; }

  /// <summary>
  /// Minimum corner of the outer box, metres, relative to <see cref="Box"/>'s minimum corner in world axes (a feature's
  /// box is axis-aligned and unrotated): the space its drawn piece takes before it is shifted off walls. Within
  /// <c>[0, box size]</c>; zero when the piece fills its box. Always spans the box's full height, and along
  /// <see cref="Direction"/> its full length; a <see cref="EnFeatureShape.Spiral"/> fills its box, and a wall-mounted
  /// ladder touches its mount's side.
  /// </summary>
  public Vector3 OuterMin { get; set; }

  /// <summary>Maximum corner of the outer box (see <see cref="OuterMin"/>); the box's size when the piece fills its box.</summary>
  public Vector3 OuterMax { get; set; }

  /// <summary>
  /// Minimum corner of the inner box, metres, in the frame of <see cref="OuterMin"/>: how far the drawn piece may clip
  /// into walls when shifting it off them isn't enough. Within the outer box, and equal to it when the feature may not
  /// clip. Stairs use only the axis across their direction, wall-mounted ladders the horizontal axes they are narrower
  /// than their box on; other axes and kinds ignore it.
  /// </summary>
  public Vector3 InnerMin { get; set; }

  /// <summary>Maximum corner of the inner box (see <see cref="InnerMin"/>).</summary>
  public Vector3 InnerMax { get; set; }
}
