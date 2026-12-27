using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;

/// <summary>A door to be cut (<see cref="OpeningCutter.CutDoor"/>).</summary>
internal sealed record DoorRequest
{
  /// <summary>Space of the walls.</summary>
  public int SpaceId { get; init; }

  /// <summary>
  /// Straight stretches of wall it may stand in, each from corner to corner with its lowest row on the floor. Faces that can't take a
  /// door, such as those with an opening, are skipped.
  /// </summary>
  public IReadOnlyList<LilFaceRect> Walls { get; init; } = [];

  /// <summary>
  /// Role of the walls; null for the one that follows from both sides. An inner wall of a room started alone has nothing behind it, so
  /// it has to be named.
  /// </summary>
  public EnBoundaryRole? Role { get; init; }

  /// <summary>Tags the door's asset must have; empty for an ordinary door.</summary>
  public IReadOnlyList<string> Require { get; init; } = [];

  /// <summary>
  /// Passage it realizes: planned or realized, of the kind <see cref="Data.Result.Map.En.EnPassageKind.Door"/>. 0 = none, for a door
  /// nobody can pass.
  /// </summary>
  public int PassageId { get; init; }
}
