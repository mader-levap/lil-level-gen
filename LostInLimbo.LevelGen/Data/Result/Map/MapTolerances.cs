namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Named tolerances of map rules that compare floats, shared by the editor and the validator.
/// </summary>
public static class MapTolerances
{
  /// <summary>
  /// A rotation is valid when <c>| |q| − 1 | ≤ RotationEpsilon</c>; generous next to float normalization
  /// error (~1e-7).
  /// </summary>
  public const float RotationEpsilon = 1e-4f;

  /// <summary>
  /// Slack, in metres, of position rules (an entity in its anchor box, on its mounted face's plane):
  /// ~10× the float spacing at <see cref="Utils.Geometry.CoordinateLimits.MaxCoordinate"/>, far below anything visible.
  /// </summary>
  public const float PositionEpsilon = 0.01f;

  /// <summary>
  /// Contact distance, in metres, of entity collision: an entity with a body claims the surface of a face
  /// of its footprint when its world box comes this close to the face's plane (floors and ceilings included).
  /// </summary>
  public const float WallContactDistance = 0.1f;
}
