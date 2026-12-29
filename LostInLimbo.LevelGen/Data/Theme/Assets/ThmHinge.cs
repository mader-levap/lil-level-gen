using System.Numerics;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// How a part of an opening turns when the game opens it. The axis goes through the part's pivot, so the game only rotates the
/// piece about its own origin. All axes are the part's own: +X to the right in its model, +Y its front, Z up.
/// </summary>
public sealed record ThmHinge
{
  /// <summary>
  /// Where the pivot lies, seen from the component's <see cref="ThmOpeningComponent.Anchor"/> at its
  /// <see cref="ThmOpeningComponent.Place"/>, meters. It may lie outside of the clear area and in front of the wall.
  /// </summary>
  public Vector3 Offset { get; init; }

  /// <summary>The axis it turns about: Z for a leaf that swings, X for one that tilts.</summary>
  public EnDimension Axis { get; init; } = EnDimension.Z;

  /// <summary>
  /// Angle from closed to fully open, degrees, right-handed about the axis: the sign says which way it opens. Not 0, and at most
  /// 180 either way. The model's shape allows it; what stands in the way in a level is up to the game.
  /// </summary>
  public float OpenAngle { get; init; }
}
