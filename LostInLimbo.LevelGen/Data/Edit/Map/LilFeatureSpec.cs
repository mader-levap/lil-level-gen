using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddFeature"/>: the caller-set fields of a new
/// <see cref="LilFeature"/>. The editor sets the id, writes the feature cells and clears the faces inside the box.
/// </summary>
public sealed record LilFeatureSpec
{
  /// <summary>Id of the live space the feature lies in.</summary>
  public int SpaceId { get; init; }

  /// <summary>Kind of feature.</summary>
  public EnFeatureKind Kind { get; init; }

  /// <summary>Cells the feature occupies; all <see cref="EnCellFill.Empty"/> before.</summary>
  public LilBox Box { get; init; }

  /// <summary>Stairs and ramps: cardinal direction of ascent (required); <see langword="null"/> for other kinds.</summary>
  public EnDir? Direction { get; init; }

  /// <summary>Ladders: a wall face or <see cref="EnMount.None"/>; ropes: <see cref="EnMount.Ceiling"/> or <see cref="EnMount.None"/>; otherwise <see cref="EnMount.None"/>.</summary>
  public EnMount Mount { get; init; }

  /// <summary>
  /// Stairs: how the flights lie in the box (not <see cref="EnFeatureShape.None"/>); <see cref="EnFeatureShape.None"/>
  /// for other kinds. Must suit the box (see <see cref="Api.Editor.LevelMapEditor.AddFeature"/>).
  /// </summary>
  public EnFeatureShape Shape { get; init; }

  /// <summary>
  /// Minimum corner of the inner box (how far the drawn piece may clip into walls), metres, relative to the box's
  /// minimum corner in world axes; finite, within <c>[0, box size]</c> and at most <see cref="InnerMax"/>. Null means
  /// zero: the feature doesn't clip. Set it per <see cref="Direction"/>: across a flight heading N is along X.
  /// </summary>
  public Vector3? InnerMin { get; init; }

  /// <summary>Maximum corner of the inner box (see <see cref="InnerMin"/>); null means the box's size.</summary>
  public Vector3? InnerMax { get; init; }

  /// <summary>Id of a live passage the feature realizes; 0 = none.</summary>
  public int PassageId { get; init; }
}
