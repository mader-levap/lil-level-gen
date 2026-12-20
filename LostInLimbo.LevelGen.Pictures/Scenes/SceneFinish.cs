namespace LostInLimbo.LevelGen.Pictures.Scenes;

/// <summary>
/// Finishes of scenes: custom finish keys that carry their colour, <c>debug.fin.custom.#rrggbb</c>. The editor app's
/// placeholder realizer draws such a finish in its colour, so a scene's map looks like its picture. A slab's top is a
/// floor with inside above it, else a roof; its bottom a ceiling with inside below it, else the fundament. Walls have one
/// finish on both sides.
/// </summary>
internal static class SceneFinish
{
  /// <summary>Start of a custom finish key; the editor app has the same constant.</summary>
  public const string CustomPrefix = "debug.fin.custom.";

  /// <summary>Colour of walls (the top shade in pictures).</summary>
  public const string WallColour = "#c3cad3";

  /// <summary>Colour of floors (the top shade in pictures).</summary>
  public const string FloorColour = "#f0cf8e";

  /// <summary>Colour of ceilings (the top shade in pictures).</summary>
  public const string CeilingColour = "#f3eee2";

  /// <summary>Colour of roofs, like tiles (the top shade in pictures).</summary>
  public const string RoofColour = "#a33b2b";

  /// <summary>Colour of the fundament: a slab's bottom with outside below (the top shade in pictures).</summary>
  public const string FundamentColour = "#3f8f7f";

  /// <summary>Length of a colour, <c>#rrggbb</c>.</summary>
  private const int ColourLength = 7;

  /// <summary>Finish of walls, both sides.</summary>
  public static readonly string Wall = Custom(WallColour);

  /// <summary>Finish of a slab's top with inside above it.</summary>
  public static readonly string Floor = Custom(FloorColour);

  /// <summary>Finish of a slab's bottom with inside below it.</summary>
  public static readonly string Ceiling = Custom(CeilingColour);

  /// <summary>Finish of a slab's top with outside above it.</summary>
  public static readonly string Roof = Custom(RoofColour);

  /// <summary>Finish of a slab's bottom with outside below it, as under a ground floor or a canopy.</summary>
  public static readonly string Fundament = Custom(FundamentColour);

  /// <summary>Every finish a scene gives faces.</summary>
  public static readonly IReadOnlyList<string> All = [Wall, Floor, Ceiling, Roof, Fundament];

  /// <summary>The custom finish key of a colour.</summary>
  /// <param name="colour">Exactly <c>#rrggbb</c>, hex digits in either case.</param>
  /// <returns>The key.</returns>
  /// <exception cref="ArgumentException">The colour isn't <c>#rrggbb</c>.</exception>
  public static string Custom(string colour) =>
    IsColour(colour) ? CustomPrefix + colour : throw new ArgumentException($"'{colour}' isn't a colour #rrggbb.", nameof(colour));

  /// <summary>The colour of a custom finish key.</summary>
  /// <param name="finish">A finish key.</param>
  /// <param name="colour">Its colour <c>#rrggbb</c>; empty when it isn't a valid custom key.</param>
  /// <returns>Whether it is a valid custom key.</returns>
  public static bool TryParse(string finish, out string colour)
  {
    colour = finish.StartsWith(CustomPrefix, StringComparison.Ordinal) && IsColour(finish[CustomPrefix.Length..]) ? finish[CustomPrefix.Length..] : "";
    return colour.Length > 0;
  }

  /// <summary>Whether text is exactly <c>#rrggbb</c>.</summary>
  private static bool IsColour(string text) => text.Length == ColourLength && text[0] == '#' && text.Skip(1).All(char.IsAsciiHexDigit);
}
