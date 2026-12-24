using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>Soft preferences: they change how likely assets, materials and looks are, never whether they are possible.</summary>
public sealed record ThmContext
{
  /// <summary>Weight factors by tag; not null. Greater than 0; above 1 prefers the tag, below 1 avoids it.</summary>
  public IReadOnlyDictionary<string, float> Prefer { get; init; } = new Dictionary<string, float>();
}
