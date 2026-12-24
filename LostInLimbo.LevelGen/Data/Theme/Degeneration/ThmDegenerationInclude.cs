using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Degeneration;

/// <summary>Assets or materials that intrude into themes from some degeneration on, named by key or by tags.</summary>
public sealed record ThmDegenerationInclude
{
  /// <summary>Keys to include; not null.</summary>
  public IReadOnlyList<string> Keys { get; init; } = [];

  /// <summary>Includes everything that has all of these tags; not null, empty for none.</summary>
  public IReadOnlyList<string> Tags { get; init; } = [];

  /// <summary>With <see cref="Tags"/>: leaves out everything that has any of these tags; not null.</summary>
  public IReadOnlyList<string> Exclude { get; init; } = [];

  /// <summary>Base weight, greater than 0.</summary>
  public float Weight { get; init; } = 1f;

  /// <summary>Keys of the themes it applies to; empty for all, not null.</summary>
  public IReadOnlyList<string> Themes { get; init; } = [];

  /// <summary>Lowest degeneration it applies at; must be set above 0, since normal content belongs in the themes.</summary>
  public float MinDegeneration { get; init; }

  /// <summary>Highest degeneration it applies at; null for no limit.</summary>
  public float? MaxDegeneration { get; init; }
}
