using System;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;

/// <summary>
/// Builder part that moves an entity off the walls its body would be drawn into, such as furniture beside a thick outer
/// wall, so it reaches into the next cell instead of being refused. Deterministic; no random draws.
/// </summary>
/// <remarks>
/// While a spec is refused only by <see cref="EnIssueCode.MapEntityHitsBoundary"/>, it is moved along the hit face's
/// axis, away from the face's plane (toward the side of the box's centre), by the overlap along that axis plus
/// <see cref="MapTolerances.PositionEpsilon"/>; once per axis, so at most three moves. After a move the anchor becomes
/// the cell holding the new position, unless the old anchor still holds it (within the epsilon). It gives up when any
/// other conflict is reported, when an axis would be moved twice, or when the spec is still refused after three moves.
/// The move is at most half a boundary's thickness plus the epsilon, under half a cell.
/// </remarks>
internal static class PlacementNudge
{
  /// <summary>The most moves: one per grid axis.</summary>
  public const int MaxMoves = 3;

  /// <summary>
  /// The spec, moved off the walls its body is drawn into (see the remarks of <see cref="PlacementNudge"/>), or
  /// unchanged when it already fits.
  /// </summary>
  /// <param name="editor">The map editor; read only.</param>
  /// <param name="spec">An entity on the grid; valid input for <see cref="LevelMapEditor.AddEntity"/>.</param>
  /// <returns>A spec <see cref="LevelMapEditor.AddEntity"/> accepts, or null when no nudge makes it fit.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="editor"/> or <paramref name="spec"/> is null.</exception>
  /// <exception cref="ArgumentException">The spec's input is invalid, as for <see cref="LevelMapEditor.AddEntity"/>.</exception>
  public static LilEntitySpec? TryNudge(LevelMapEditor editor, LilEntitySpec spec)
  {
    if (editor is null) throw new ArgumentNullException(nameof(editor));
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    var moved = new bool[3];
    for (var move = 0; ; move++)
    {
      var conflicts = editor.FindEntityConflicts(spec);
      if (conflicts.Count == 0) return spec;
      if (move == MaxMoves || conflicts.Any(issue => issue.Code != EnIssueCode.MapEntityHitsBoundary)) return null;
      if (editor.FindBoundaryHit(spec) is not { } hit) return null;
      var axis = (int)hit.Face.Axis;
      if (moved[axis]) return null;
      moved[axis] = true;
      spec = Moved(editor, spec, hit.Face, hit.AxisDepth + MapTolerances.PositionEpsilon);
    }
  }

  /// <summary>The spec moved off a face's plane by a distance, toward its box's centre, and anchored where it now lies.</summary>
  private static LilEntitySpec Moved(LevelMapEditor editor, LilEntitySpec spec, LilFaceRef face, float distance)
  {
    var type = editor.Map.EntityTypes[spec.Type];
    var (min, max) = StackingRules.TurnedBounds(type, spec.Rotation);
    var centre = spec.Position + (min + max) / 2;
    var normal = face.Axis switch { EnDimension.X => Vector3.UnitX, EnDimension.Y => Vector3.UnitY, _ => Vector3.UnitZ };
    var sign = Vector3.Dot(centre, normal) >= face.Plane ? 1f : -1f;
    var position = spec.Position + normal * (sign * distance);
    var anchor = MapRules.IsInAnchorBox(position, spec.Anchor)
      ? spec.Anchor
      : new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z));
    return spec with { Position = position, Anchor = anchor };
  }
}
