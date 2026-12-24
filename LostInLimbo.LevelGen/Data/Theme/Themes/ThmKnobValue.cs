using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>What one value of a style knob changes.</summary>
public sealed record ThmKnobValue
{
  /// <summary>Chance to be picked for a generated configuration, greater than 0.</summary>
  public float Weight { get; init; } = 1f;

  /// <summary>Preferences; null for none. They multiply with those of theme, subtheme and zone.</summary>
  public ThmContext? Context { get; init; }

  /// <summary>Default look, only what differs from the theme's and subtheme's; null for nothing. A zone's still win.</summary>
  public ThmDefaults? Defaults { get; init; }

  /// <summary>
  /// Tags it forbids in the theme's normal content, e.g. modern things in a soviet flat; not null. Content that only appears
  /// from some degeneration on is exempt.
  /// </summary>
  public IReadOnlyList<string> Exclude { get; init; } = [];
}
