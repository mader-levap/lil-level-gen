namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Texts that Unicode normalization refuses. Theories pass names instead of the texts, because a
/// lone surrogate does not survive in attribute data or test names.
/// </summary>
internal static class BrokenTexts
{
  /// <summary>Broken texts by name.</summary>
  private static readonly Dictionary<string, string> Texts = new()
  {
    ["lone high surrogate at the end"] = "abc\uD800",
    ["lone high surrogate in the middle"] = "a\uD83Db",
    ["lone low surrogate"] = "\uDE00abc",
    ["reversed surrogate pair"] = "a\uDE00\uD83D",
    ["two high surrogates before a low one"] = "\uD83D\uD83D\uDE00",
    ["U+FFFE"] = "a\uFFFEb",
  };

  /// <summary>Theory data: the name of every broken text.</summary>
  public static TheoryData<string> Names => new(Texts.Keys);

  /// <summary>The broken text with the given name.</summary>
  /// <param name="name">Name from <see cref="Names"/>.</param>
  /// <returns>The text.</returns>
  public static string Get(string name) => Texts[name];
}
