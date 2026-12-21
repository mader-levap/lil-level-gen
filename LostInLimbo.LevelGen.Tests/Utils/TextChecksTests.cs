using System.Text;
using LostInLimbo.LevelGen.Internal.Utils;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Utils;

/// <summary>Tests <see cref="TextChecks"/>: the check must agree with the normalization of .NET.</summary>
public sealed class TextChecksTests
{
  /// <summary>Whether .NET itself normalizes the text.</summary>
  private static bool Normalizes(string text)
  {
    try
    {
      text.Normalize(NormalizationForm.FormC);
      return true;
    }
    catch (ArgumentException)
    {
      return false;
    }
  }

  [Fact]
  public void CanNormalize_EveryCharacter_AgreesWithNormalize()
  {
    // Act: Check every UTF-16 code unit alone and between two letters.
    var wrong = new List<string>();
    for (var code = 0; code <= char.MaxValue; code++)
      foreach (var text in new[] { $"{(char)code}", $"a{(char)code}b" })
        if (TextChecks.CanNormalize(text) != Normalizes(text)) wrong.Add($"U+{code:X4} (length {text.Length})");

    // Assert: No disagreement.
    Assert.True(wrong.Count == 0, $"{wrong.Count} disagreements, first: {string.Join(", ", wrong.Take(5))}.");
  }

  [Theory]
  [MemberData(nameof(BrokenTexts.Names), MemberType = typeof(BrokenTexts))]
  public void CanNormalize_BrokenText_IsFalse(string name)
  {
    // Act/Assert: Refused, like .NET does.
    Assert.False(TextChecks.CanNormalize(BrokenTexts.Get(name)), $"Accepted: {name}.");
    Assert.False(Normalizes(BrokenTexts.Get(name)), $".NET accepts: {name}.");
  }

  [Theory]
  [InlineData("")]
  [InlineData("mordor")]
  [InlineData("\U0001F600")]
  [InlineData("a\U0001F600\U0001F600b")]
  public void CanNormalize_ValidText_IsTrue(string text)
  {
    // Act/Assert: Empty text, plain text and surrogate pairs pass.
    Assert.True(TextChecks.CanNormalize(text), $"Rejected: {text}.");
  }
}
