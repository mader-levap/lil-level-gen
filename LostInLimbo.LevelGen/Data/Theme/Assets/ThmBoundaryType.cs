using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>A kind of wall, slab or railing: structure only, no look.</summary>
public sealed record ThmBoundaryType
{
  /// <summary>Family: what it is; never <see cref="EnBoundaryKind.None"/>.</summary>
  public EnBoundaryKind Kind { get; init; }

  /// <summary>What it blocks and whether things can hang on it.</summary>
  public EnBoundaryFlags Flags { get; init; }

  /// <summary>Thickness in meters, centered on the grid plane; greater than 0 and less than 1.</summary>
  public float Thickness { get; init; }
}
