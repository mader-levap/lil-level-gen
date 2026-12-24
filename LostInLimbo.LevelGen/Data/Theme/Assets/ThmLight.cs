using System.Numerics;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// Light of an asset, in units each consumer maps to its engine. Whether a lamp is on or broken belongs to the placed entity.
/// </summary>
public sealed record ThmLight
{
  /// <summary>Shape of the light.</summary>
  public EnThmLightKind Kind { get; init; }

  /// <summary>Color as <c>#RRGGBB</c>.</summary>
  public string Color { get; init; } = "#FFFFFF";

  /// <summary>Brightness relative to a household bulb (1 is about 800 lm).</summary>
  public float Intensity { get; init; } = 1f;

  /// <summary>Radius the lamp meaningfully lights, meters.</summary>
  public float Range { get; init; }

  /// <summary>Position in the asset's frame, meters, relative to the pivot.</summary>
  public Vector3 Offset { get; init; }

  /// <summary>Direction in the asset's frame; required for <see cref="EnThmLightKind.Spot"/>, otherwise null.</summary>
  public Vector3? Direction { get; init; }

  /// <summary>Full angle of the cone in degrees, between 0 and 180; required for <see cref="EnThmLightKind.Spot"/>, otherwise null.</summary>
  public float? Angle { get; init; }
}
