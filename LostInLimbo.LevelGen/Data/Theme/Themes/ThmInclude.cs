using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>
/// Assets or materials a theme contains, named by key or by tags. Something another theme uses comes in through an entry like
/// any other.
/// </summary>
public sealed record ThmInclude
{
  /// <summary>Keys to include; not null.</summary>
  public IReadOnlyList<string> Keys { get; init; } = [];

  /// <summary>Includes everything that has all of these tags; not null, empty for none.</summary>
  public IReadOnlyList<string> Tags { get; init; } = [];

  /// <summary>With <see cref="Tags"/>: leaves out everything that has any of these tags; not null.</summary>
  public IReadOnlyList<string> Exclude { get; init; } = [];

  /// <summary>Base weight, greater than 0.</summary>
  public float Weight { get; init; } = 1f;

  /// <summary>Keys of the subthemes it applies to; empty for all, not null.</summary>
  public IReadOnlyList<string> Subthemes { get; init; } = [];

  /// <summary>Keys of the zones it applies to; empty for all, not null.</summary>
  public IReadOnlyList<string> Zones { get; init; } = [];

  /// <summary>Lowest degeneration it applies at, at least 0.</summary>
  public float MinDegeneration { get; init; }

  /// <summary>Highest degeneration it applies at; null for no limit.</summary>
  public float? MaxDegeneration { get; init; }
}
