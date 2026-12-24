namespace LostInLimbo.LevelGen.Pictures.Scenes;

/// <summary>
/// Finishes of scenes: custom finish keys that carry their color, <c>debug.fin.custom.#rrggbb</c>. The editor app's
/// placeholder realizer draws such a finish in its color, so a scene's map looks like its picture. A slab's top is a
/// floor with inside above it, else a roof; its bottom a ceiling with inside below it, else the fundament. Walls have one
/// finish on both sides.
/// </summary>
internal static class SceneFinish
{
  /// <summary>Start of a custom finish key. The editor app has a constant of its own with the same value; change both.</summary>
  public const string CustomPrefix = "debug.fin.custom.";

  /// <summary>Color of walls (the top shade in pictures).</summary>
  public const string WallColor = "#c3cad3";

  /// <summary>Color of floors (the top shade in pictures).</summary>
  public const string FloorColor = "#f0cf8e";

  /// <summary>Color of ceilings (the top shade in pictures).</summary>
  public const string CeilingColor = "#f3eee2";

  /// <summary>Color of roofs, like tiles (the top shade in pictures).</summary>
  public const string RoofColor = "#a33b2b";

  /// <summary>Color of the fundament: a slab's bottom with outside below (the top shade in pictures).</summary>
  public const string FundamentColor = "#3f8f7f";

  /// <summary>Length of a color, <c>#rrggbb</c>.</summary>
  private const int ColorLength = 7;

  /// <summary>Finish of walls, both sides.</summary>
  public static readonly string Wall = Custom(WallColor);

  /// <summary>Finish of a slab's top with inside above it.</summary>
  public static readonly string Floor = Custom(FloorColor);

  /// <summary>Finish of a slab's bottom with inside below it.</summary>
  public static readonly string Ceiling = Custom(CeilingColor);

  /// <summary>Finish of a slab's top with outside above it.</summary>
  public static readonly string Roof = Custom(RoofColor);

  /// <summary>Finish of a slab's bottom with outside below it, as under a ground floor or a canopy.</summary>
  public static readonly string Fundament = Custom(FundamentColor);

  /// <summary>Every finish a scene gives faces.</summary>
  public static readonly IReadOnlyList<string> All = [Wall, Floor, Ceiling, Roof, Fundament];

  /// <summary>The custom finish key of a color.</summary>
  /// <param name="color">Exactly <c>#rrggbb</c>, hex digits in either case.</param>
  /// <returns>The key.</returns>
  /// <exception cref="ArgumentException">The color isn't <c>#rrggbb</c>.</exception>
  public static string Custom(string color) =>
    IsColor(color) ? CustomPrefix + color : throw new ArgumentException($"'{color}' isn't a color #rrggbb.", nameof(color));

  /// <summary>The color of a custom finish key.</summary>
  /// <param name="finish">A finish key.</param>
  /// <param name="color">Its color <c>#rrggbb</c>; empty when it isn't a valid custom key.</param>
  /// <returns>Whether it is a valid custom key.</returns>
  public static bool TryParse(string finish, out string color)
  {
    color = finish.StartsWith(CustomPrefix, StringComparison.Ordinal) && IsColor(finish[CustomPrefix.Length..]) ? finish[CustomPrefix.Length..] : "";
    return color.Length > 0;
  }

  /// <summary>Whether text is exactly <c>#rrggbb</c>.</summary>
  private static bool IsColor(string text) => text.Length == ColorLength && text[0] == '#' && text.Skip(1).All(char.IsAsciiHexDigit);
}
