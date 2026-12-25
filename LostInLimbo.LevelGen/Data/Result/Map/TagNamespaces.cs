using System;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// <para>
/// Tag namespaces. Every tag, on an area (<see cref="LilMapArea.Tags"/>) or in theme data, is <c>&lt;letter&gt;.&lt;name&gt;</c>:
/// one namespace letter from the closed set below, a dot, then one or more segments of lower-case ASCII letters, digits
/// and underscores, separated by single dots (<c>f.kitchen</c>, <c>s.outside.rest</c>, <c>g.poi.start</c>). Ordinal and
/// case-sensitive.
/// </para>
/// <para>
/// The namespace is obligatory, so a tag means exactly one thing: <c>t.storage</c> (a storage piece of furniture) and
/// <c>f.storage</c> (it belongs in a storage room) never match each other, since tags match by exact string. Areas carry
/// <see cref="Function"/>, <see cref="Modifier"/> and <see cref="Structural"/> tags only; assets and materials carry any
/// namespace but <see cref="Structural"/>.
/// </para>
/// </summary>
public static class TagNamespaces
{
  /// <summary>Function, where a thing belongs (<c>f.kitchen</c>): on areas and assets alike, so a room favors what belongs in it.</summary>
  public const char Function = 'f';

  /// <summary>Modifier, a variety of a room or unit (<c>m.salon</c>, <c>m.wine</c>): on areas and assets alike.</summary>
  public const char Modifier = 'm';

  /// <summary>Structural, what an area is for the builders (<c>s.storey</c>, <c>s.outside</c>): on areas only, never weighs selection.</summary>
  public const char Structural = 's';

  /// <summary>Type, what a thing is (<c>t.table</c>, <c>t.tabletop</c>): assets and materials.</summary>
  public const char Type = 't';

  /// <summary>Character, its style (<c>c.cheap</c>, <c>c.soviet</c>): assets and materials.</summary>
  public const char Character = 'c';

  /// <summary>Wear, its condition (<c>w.worn</c>, <c>w.broken</c>): assets, materials and their variants.</summary>
  public const char Wear = 'w';

  /// <summary>Game conventions, what the generator and the game read (<c>g.poi.start</c>, <c>g.marker.lock</c>, <c>g.secret</c>): assets.</summary>
  public const char Game = 'g';

  /// <summary>Origin, the theme a thing comes from (<c>o.home</c>): assets and materials, for broad includes.</summary>
  public const char Origin = 'o';

  /// <summary>Whether <paramref name="tag"/> follows the tag grammar with a known namespace.</summary>
  /// <param name="tag">The tag; null is not valid.</param>
  /// <returns><see langword="true"/> for a well-formed tag in one of the namespaces above.</returns>
  public static bool IsValid(string? tag)
  {
    return tag is not null && tag.Length >= 3 && tag[1] == '.' && IsKnown(tag[0]) && IsDottedName(tag, 2, isKey: false);
  }

  /// <summary>
  /// Whether text is a dotted name: one or more segments of lower-case ASCII letters, digits and underscores, separated by
  /// single dots. The names of tags and the keys of a catalog have this form, but keys may hold more.
  /// </summary>
  /// <param name="text">The text.</param>
  /// <param name="start">Where the name starts; it goes on to the end.</param>
  /// <param name="isKey">Whether it is a key, whose segments may also hold capitals and <c>#</c>.</param>
  /// <returns><see langword="true"/> for a dotted name.</returns>
  internal static bool IsDottedName(string text, int start, bool isKey)
  {
    var segmentStart = true;
    for (var index = start; index < text.Length; index++)
    {
      var character = text[index];
      if (character == '.')
      {
        if (segmentStart) return false;
        segmentStart = true;
      }
      else if (character is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' || (isKey && character is >= 'A' and <= 'Z' or '#'))
      {
        segmentStart = false;
      }
      else
      {
        return false;
      }
    }
    return !segmentStart;
  }

  /// <summary>The namespace letter of a valid tag.</summary>
  /// <param name="tag">The tag.</param>
  /// <returns>One of the namespace constants.</returns>
  /// <exception cref="ArgumentException"><paramref name="tag"/> is not a valid tag.</exception>
  public static char NamespaceOf(string tag)
  {
    if (!IsValid(tag))
      throw new ArgumentException($"\"{tag}\" is not a tag: expected a namespace letter, a dot and a lower-case dotted name, e.g. \"f.kitchen\".", nameof(tag));
    return tag[0];
  }

  /// <summary>
  /// Whether an area may carry <paramref name="tag"/>: a valid tag in <see cref="Function"/>, <see cref="Modifier"/> or
  /// <see cref="Structural"/>.
  /// </summary>
  /// <param name="tag">The tag; null is not valid.</param>
  /// <returns><see langword="true"/> for a valid area tag.</returns>
  public static bool IsAreaTag(string? tag) => IsValid(tag) && tag![0] is Function or Modifier or Structural;

  /// <summary>Whether <paramref name="letter"/> is one of the namespaces.</summary>
  private static bool IsKnown(char letter) =>
    letter is Function or Modifier or Structural or Type or Character or Wear or Game or Origin;
}
