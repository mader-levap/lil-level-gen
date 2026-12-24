using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>A variety of a theme, e.g. a mansion or a block of flats.</summary>
public sealed record ThmSubtheme
{
  /// <summary>Name for people.</summary>
  public string Name { get; init; } = "";

  /// <summary>How closed its spaces are; null takes the theme's.</summary>
  public EnEnclosure? Enclosure { get; init; }

  /// <summary>Which subtheme decides at a border within the theme: the higher one.</summary>
  public int Rank { get; init; }

  /// <summary>Chance to be picked when the configuration leaves it open, greater than 0.</summary>
  public float Weight { get; init; } = 1f;

  /// <summary>Preferences; null for none. They replace the theme's for the tags they name.</summary>
  public ThmContext? Context { get; init; }

  /// <summary>Default look, only what differs from the theme's; null for nothing.</summary>
  public ThmDefaults? Defaults { get; init; }

  /// <summary>Keys of the zones it may contain; empty for all, not null.</summary>
  public IReadOnlyList<string> Zones { get; init; } = [];

  /// <summary>Which parts of a level graph it suits; null for any.</summary>
  public ThmSubthemeGraph? Graph { get; init; }

  /// <summary>Name of the map builder for its style groups; null takes the theme's.</summary>
  public string? Builder { get; init; }
}
