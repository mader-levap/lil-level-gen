namespace LostInLimbo.LevelGen.Internal.Utils;

/// <summary>Checks of text values. Pure.</summary>
internal static class TextChecks
{
  /// <summary>Byte order mark with its bytes swapped; never valid in text.</summary>
  private const char SwappedByteOrderMark = '\uFFFE';

  /// <summary>
  /// Whether <see cref="string.Normalize()"/> accepts the text: every surrogate is part of a pair
  /// (high, then low) and there is no U+FFFE. Checked here instead of catching its exception, so
  /// the answer doesn't depend on the runtime.
  /// </summary>
  /// <param name="text">The text.</param>
  /// <returns><see langword="true"/> when the text can be normalized; also for empty text.</returns>
  public static bool CanNormalize(string text)
  {
    for (var i = 0; i < text.Length; i++)
    {
      var character = text[i];
      if (character == SwappedByteOrderMark) return false;
      if (!char.IsSurrogate(character)) continue;

      // A surrogate must start a pair here; the loop then skips its second half.
      if (i + 1 >= text.Length || !char.IsSurrogatePair(character, text[i + 1])) return false;
      i++;
    }
    return true;
  }
}
