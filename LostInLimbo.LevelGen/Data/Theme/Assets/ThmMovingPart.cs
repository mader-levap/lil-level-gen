using System.Numerics;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// A part of an entity that the game may move: the sliding door of a shower, a drawer, the door of a cabinet, a lid. It isn't a part of the
/// entity's own model. Whoever draws the entity draws it too; it is no piece of the map, and generation never reads it.
/// </summary>
/// <remarks>
/// It slides, turns, or does both at once. All numbers are in the frame of the entity, meters, and for the closed part; its own axes are those of
/// the entity then. What stands in the way of an open one in a level is up to the game.
/// </remarks>
public sealed record ThmMovingPart
{
  /// <summary>Key of an <see cref="EnThmAssetKind.EntityPart"/> asset; non-empty. Several entities may share one. It takes the look drawn for its entity.</summary>
  public string Asset { get; init; } = "";

  /// <summary>Where its pivot is while it is closed. A part that turns has it on the axis.</summary>
  public Vector3 Position { get; init; }

  /// <summary>How far it slides from closed to fully open, and to where; 0 for one that only turns.</summary>
  public Vector3 Slide { get; init; }

  /// <summary>The axis through its pivot that it turns about.</summary>
  public EnDimension Axis { get; init; } = EnDimension.Z;

  /// <summary>
  /// Angle from closed to fully open, degrees, right-handed about the axis: the sign says which way it opens. At most 180 either way; 0 for one
  /// that only slides.
  /// </summary>
  public float OpenAngle { get; init; }
}
