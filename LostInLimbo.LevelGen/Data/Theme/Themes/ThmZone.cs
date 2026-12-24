using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>A kind of room or place within a theme, e.g. a bathroom or a balcony.</summary>
public sealed record ThmZone
{
  /// <summary>Name for people.</summary>
  public string Name { get; init; } = "";

  /// <summary>How closed it is; null takes the subtheme's or theme's.</summary>
  public EnEnclosure? Enclosure { get; init; }

  /// <summary>Which zone decides at a border within a subtheme: the higher one.</summary>
  public int Rank { get; init; }

  /// <summary>Preferences; null for none. They replace the subtheme's and theme's for the tags they name.</summary>
  public ThmContext? Context { get; init; }

  /// <summary>Default look, only what differs from the subtheme's and theme's; null for nothing.</summary>
  public ThmDefaults? Defaults { get; init; }

  /// <summary>Which nodes of a level graph it suits; null for any.</summary>
  public ThmZoneGraph? Graph { get; init; }
}
