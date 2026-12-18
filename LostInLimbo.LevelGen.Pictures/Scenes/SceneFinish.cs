namespace LostInLimbo.LevelGen.Pictures.Scenes;

/// <summary>
/// Finishes of scenes: custom finish keys that carry their colour, <c>debug.fin.custom.#rrggbb</c>. The editor app's
/// placeholder realizer draws such a finish in its colour, so a scene's map looks like its picture.
/// </summary>
internal static class SceneFinish
{
  /// <summary>Start of a custom finish key; the editor app has the same constant.</summary>
  public const string CustomPrefix = "debug.fin.custom.";

  /// <summary>Colour of walls (the top shade in pictures).</summary>
  public const string WallColour = "#c3cad3";

  /// <summary>Colour of floors and roofs (the top shade in pictures).</summary>
  public const string SlabColour = "#f0cf8e";

  /// <summary>Length of a colour, <c>#rrggbb</c>.</summary>
  private const int ColourLength = 7;

  /// <summary>Finish of walls, and of the underside of a floor above outside (a facade in the generator).</summary>
  public static readonly string Wall = Custom(WallColour);

  /// <summary>Finish of floors, roofs and ceilings.</summary>
  public static readonly string Slab = Custom(SlabColour);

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
