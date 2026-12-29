using System.Collections.Generic;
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

  /// <summary>
  /// Direction in the asset's frame; required for <see cref="EnThmLightKind.Spot"/> and for a light with a <see cref="Profile"/>,
  /// otherwise null.
  /// </summary>
  public Vector3? Direction { get; init; }

  /// <summary>
  /// Full angle of the cone in degrees, between 0 and 360; required for <see cref="EnThmLightKind.Spot"/>, otherwise null. Above 180
  /// it is dark only in a cone opposite to <see cref="Direction"/>, for example where the lamp's own holder is in the way.
  /// </summary>
  /// <remarks>
  /// Engines draw the shadows of a spot light with one shadow map, which sees less than 180 degrees. A wider one needs those of a point light.
  /// </remarks>
  public float? Angle { get; init; }

  /// <summary>
  /// How bright the light is at each angle from <see cref="Direction"/>, the same all the way around it: for example a lampshade that
  /// lets less light through to the sides. Empty for a light that is even, or fades at the edge of its cone as the consumer likes.
  /// Otherwise 2 to 64 numbers, at least 0 and not all 0, at equal steps of the angle: from 0 to 180 degrees for a
  /// <see cref="EnThmLightKind.Point"/>, from 0 to half of <see cref="Angle"/> for a <see cref="EnThmLightKind.Spot"/>.
  /// </summary>
  /// <remarks>
  /// Only the ratios of the numbers count: a consumer scales them so that the light gives as much light in all as without a profile.
  /// </remarks>
  public IReadOnlyList<float> Profile { get; init; } = [];
}
