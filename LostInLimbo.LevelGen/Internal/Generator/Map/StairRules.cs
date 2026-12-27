using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Arithmetic of staircases, shared by the editor, the validator and builders, so a box is sized exactly as it is
/// checked: risers and run from the rise, the box a shape needs, and the floors at both ends. Pure and deterministic.
/// </summary>
/// <remarks>
/// <para>
/// A staircase climbs along its <see cref="LilFeature.Direction"/>. Its near end is the end it starts from (opposite the
/// direction), its far end the other. Its length is the box's extent along the direction, its width the extent across.
/// </para>
/// <para>
/// The rise runs from the floor under the box's bottom layer at its near end to the floor of its arrival cells:
/// for <see cref="EnFeatureShape.Straight"/> the row beyond its far end, in its top layer (that layer gives headroom
/// over the top steps); for <see cref="EnFeatureShape.UTurn"/> and <see cref="EnFeatureShape.Spiral"/> the row beyond
/// its near end, in the layer above the box. A floor's top is its grid plane plus half the thickness of the
/// movement-blocking boundary on it, or the plane itself over a solid cell. Since the arrival cells follow from the box,
/// a box too low for its storey arrives where there is no floor.
/// </para>
/// </remarks>
internal static class StairRules
{
  /// <summary>Depth of one step (its tread), meters; a flight of k risers has k − 1 treads.</summary>
  public const float Tread = 0.28f;

  /// <summary>Slack for float rounding, meters, when a length is a whole number of cells.</summary>
  private const float Slack = 1e-4f;

  /// <summary>Least height of a <see cref="EnFeatureShape.Straight"/> box, in cells: a layer to climb and the arrival layer.</summary>
  public const int MinStraightHeight = 2;

  /// <summary>Footprint side of a <see cref="EnFeatureShape.Spiral"/>, in cells.</summary>
  public const int SpiralSide = 2;

  #region Arithmetic

  /// <summary>Run of a flight of a number of risers: (risers − 1) × <see cref="Tread"/>.</summary>
  /// <param name="risers">Risers in the flight, at least 1.</param>
  /// <returns>The run in meters.</returns>
  public static float Run(int risers) => (risers - 1) * Tread;

  /// <summary>
  /// The least length (cells along the direction) a shape needs for a rise: <see cref="EnFeatureShape.Straight"/> the
  /// run of all risers; <see cref="EnFeatureShape.UTurn"/> the run of half of them (rounded up) plus the half landing,
  /// as deep as a flight is wide (half the width); <see cref="EnFeatureShape.Spiral"/> <see cref="SpiralSide"/>.
  /// </summary>
  /// <param name="shape">A staircase shape (not <see cref="EnFeatureShape.None"/>).</param>
  /// <param name="rise">Rise in meters, above 0.</param>
  /// <param name="width">Width of the box in cells.</param>
  /// <returns>The length in cells.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="shape"/> is not a staircase shape.</exception>
  public static int RequiredLength(EnFeatureShape shape, float rise, int width)
  {
    var risers = MapMetrics.Risers(rise);
    return shape switch
    {
      EnFeatureShape.Straight => Cells(Run(risers)),
      EnFeatureShape.UTurn => Cells(Run((risers + 1) / 2) + width / 2f),
      EnFeatureShape.Spiral => SpiralSide,
      _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "Not a staircase shape."),
    };
  }

  /// <summary>Whole cells holding a length in meters (rounded up, an exact multiple not past it).</summary>
  private static int Cells(float meters) => Math.Max(1, (int)MathF.Ceiling(meters - Slack));

  #endregion

  #region Box

  /// <summary>Length (along the direction) and width (across it) of a box, in cells.</summary>
  /// <param name="box">The box.</param>
  /// <param name="direction">A cardinal direction.</param>
  /// <returns>Length and width.</returns>
  public static (int Length, int Width) Extents(LilBox box, EnDir direction) =>
    AlongX(direction) ? (box.Size.X, box.Size.Y) : (box.Size.Y, box.Size.X);

  /// <summary>
  /// First problem of a feature's shape against its kind and box: the shape doesn't suit the kind; for stairs, the
  /// direction is not along the long side (the length is shorter than the width), a <see cref="EnFeatureShape.UTurn"/>
  /// has an odd width (two flights side by side), a <see cref="EnFeatureShape.Spiral"/>'s footprint is not
  /// <see cref="SpiralSide"/> × <see cref="SpiralSide"/>, or a <see cref="EnFeatureShape.Straight"/> is lower than
  /// <see cref="MinStraightHeight"/>. Stairs without a cardinal direction are left to the direction rule.
  /// </summary>
  /// <param name="kind">A defined feature kind.</param>
  /// <param name="shape">A defined shape.</param>
  /// <param name="box">The feature's box.</param>
  /// <param name="direction">Its direction.</param>
  /// <returns>The problem, or null.</returns>
  public static string? ShapeProblem(EnFeatureKind kind, EnFeatureShape shape, LilBox box, EnDir? direction)
  {
    if (!kind.AllowsShape(shape))
      return kind == EnFeatureKind.Stairs ? "stairs need a shape" : $"a {kind} has no shape, but it has {shape}";
    if (kind != EnFeatureKind.Stairs || direction is not { } set || !set.IsCardinal()) return null;
    var (length, width) = Extents(box, set);
    if (length < width) return Invariant($"its direction {set} runs across the box's long side ({length} along, {width} across)");
    return shape switch
    {
      EnFeatureShape.UTurn when width % 2 != 0 => Invariant($"a UTurn's two flights need an even width, but it is {width}"),
      EnFeatureShape.Spiral when length != SpiralSide || width != SpiralSide =>
        Invariant($"a Spiral's footprint is {SpiralSide} × {SpiralSide}, but it is {length} × {width}"),
      EnFeatureShape.Straight when box.Size.Z < MinStraightHeight =>
        Invariant($"a Straight needs at least {MinStraightHeight} layers (a layer above its upper floor), but it has {box.Size.Z}"),
      _ => null,
    };
  }

  /// <summary>
  /// The cells whose floors bound the rise: the box's bottom layer at its near end, and the arrival row (see the
  /// remarks of <see cref="StairRules"/>). Each row spans the box's width.
  /// </summary>
  /// <param name="box">The box.</param>
  /// <param name="direction">A cardinal direction.</param>
  /// <param name="shape">A staircase shape.</param>
  /// <returns>The lower row and the arrival row.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="shape"/> is not a staircase shape.</exception>
  public static (LilBox Lower, LilBox Arrival) Ends(LilBox box, EnDir direction, EnFeatureShape shape)
  {
    var (dx, dy) = direction.GetOffset();
    var alongX = AlongX(direction);
    var step = alongX ? dx : dy;
    var (min, max) = alongX ? (box.Min.X, box.Max.X - 1) : (box.Min.Y, box.Max.Y - 1);
    var (near, far) = step > 0 ? (min, max) : (max, min);
    var (arrivalAlong, arrivalZ) = shape switch
    {
      EnFeatureShape.Straight => (far + step, box.Max.Z - 1),
      EnFeatureShape.UTurn or EnFeatureShape.Spiral => (near - step, box.Max.Z),
      _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "Not a staircase shape."),
    };
    return (Row(box, alongX, near, box.Min.Z), Row(box, alongX, arrivalAlong, arrivalZ));
  }

  /// <summary>
  /// The row a climber steps onto a staircase or ramp from: the cells before the near end of its box, in its bottom layer.
  /// </summary>
  /// <param name="box">The box.</param>
  /// <param name="direction">Cardinal direction of ascent.</param>
  /// <returns>The row, as wide as the box; it may lie outside the coordinate limits.</returns>
  public static LilBox Approach(LilBox box, EnDir direction)
  {
    // The near end is where stairs that turn arrive one layer above the box.
    var row = Ends(box, direction, EnFeatureShape.UTurn).Arrival;
    return row with { Min = row.Min with { Z = box.Min.Z } };
  }

  /// <summary>One row of cells across a box at a coordinate along its direction's axis, in one layer.</summary>
  private static LilBox Row(LilBox box, bool alongX, int along, int z) => alongX
    ? new LilBox(new LilPoint(along, box.Min.Y, z), new LilPoint(1, box.Size.Y, 1))
    : new LilBox(new LilPoint(box.Min.X, along, z), new LilPoint(box.Size.X, 1, 1));

  /// <summary>Whether a cardinal direction runs along X (east or west).</summary>
  private static bool AlongX(EnDir direction) => direction.GetOffset().X != 0;

  #endregion

  #region Floors

  /// <summary>
  /// Top of a cell's floor, meters: its grid plane plus half the thickness of a movement-blocking boundary on its floor
  /// face, or the plane over a solid cell below. Null without a floor, or for a cell outside the coordinate limits.
  /// </summary>
  /// <param name="map">The map, for boundary types; indices must be sound.</param>
  /// <param name="space">The space.</param>
  /// <param name="cell">The cell.</param>
  /// <returns>The floor's top, or null.</returns>
  public static float? FloorTop(LilMap map, LilSpace space, LilPoint cell)
  {
    if (!CoordinateLimits.IsCellInLimits(cell)) return null;
    var (face, _) = FaceAddressing.FaceOf(cell, EnMount.Floor);
    var boundary = map.BoundaryTypes[space.GetFace(face).BoundaryType];
    if ((boundary.Flags & EnBoundaryFlags.BlocksMovement) != 0) return cell.Z + boundary.Thickness / 2;
    var below = new LilPoint(cell.X, cell.Y, cell.Z - 1);
    return CoordinateLimits.IsCellInLimits(below) && space.GetCell(below).Fill == EnCellFill.Solid ? cell.Z : null;
  }

  /// <summary>Highest floor top over a row of cells, or null when any cell of it has no floor.</summary>
  private static float? RowFloor(LilMap map, LilSpace space, LilBox row)
  {
    float? top = null;
    foreach (var cell in row.Cells())
    {
      if (FloorTop(map, space, cell) is not { } floor) return null;
      top = top is { } best ? MathF.Max(best, floor) : floor;
    }
    return top;
  }

  /// <summary>
  /// The rise of a staircase: the arrival row's floor top minus the lower row's (see <see cref="Ends"/>), or null when
  /// a cell of either row has no floor.
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="feature">A live staircase in a live space, with a cardinal direction and a staircase shape.</param>
  /// <returns>The rise in meters, or null.</returns>
  public static float? Rise(LilMap map, LilFeature feature)
  {
    var space = map.Spaces[feature.SpaceId - 1];
    var (lower, arrival) = Ends(feature.Box, feature.Direction!.Value, feature.Shape);
    return RowFloor(map, space, lower) is { } bottom && RowFloor(map, space, arrival) is { } top ? top - bottom : null;
  }

  /// <summary>
  /// First problem of a staircase against the floors at its ends: no floor under its near end or at its arrival, a
  /// rise of 0 or less, or a length shorter than <see cref="RequiredLength"/> for the rise.
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="feature">A live staircase in a live space, box within the limits, with a cardinal direction and a
  /// shape that passes <see cref="ShapeProblem"/>.</param>
  /// <returns>The problem, or null.</returns>
  public static string? RiseProblem(LilMap map, LilFeature feature)
  {
    var space = map.Spaces[feature.SpaceId - 1];
    var direction = feature.Direction!.Value;
    var (lower, arrival) = Ends(feature.Box, direction, feature.Shape);
    if (RowFloor(map, space, lower) is not { } bottom) return $"a cell under its near end ({Describe(lower)}) has no floor";
    if (RowFloor(map, space, arrival) is not { } top) return $"a cell where it arrives ({Describe(arrival)}) has no floor";
    var rise = top - bottom;
    if (!float.IsFinite(rise)) return null; // a boundary's thickness is not finite, which is reported on its own
    if (rise <= 0) return Invariant($"its arrival floor is not above its lower floor (rise {rise:0.###} m)");
    var (length, width) = Extents(feature.Box, direction);
    var needed = RequiredLength(feature.Shape, rise, width);
    return length >= needed ? null
      : Invariant($"a {feature.Shape} rising {rise:0.###} m ({MapMetrics.Risers(rise)} risers) needs {needed} cells along its direction, but it has {length}");
  }

  /// <summary>A row of cells for a message.</summary>
  private static string Describe(LilBox row) => Invariant($"{row.Min}..{row.Max}");

  #endregion
}
