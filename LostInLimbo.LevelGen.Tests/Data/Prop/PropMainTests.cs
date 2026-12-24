using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Data.Prop;

/// <summary>
/// Tests <see cref="PropMain"/> invariants: defaults pass validation, and out-of-range
/// values and a text seed with a broken Unicode character throw with the correct parameter names.
/// </summary>
public sealed class PropMainTests
{
  [Fact]
  public void Validate_WithDefaultInstance_DoesNotThrow()
  {
    // Arrange: Default instance carries a valid config version and zero difficulty.
    var propMain = PropMain.Default;

    // Act/Assert: Validation passes without throwing.
    propMain.Validate();
  }

  [Fact]
  public void Validate_WithZeroConfigVersion_ThrowsArgumentOutOfRangeExceptionNamingConfigVersion()
  {
    // Arrange: Config version below the minimum of 1.
    var propMain = PropMain.Default with { ConfigVersion = 0 };

    // Act/Assert: Validation rejects the version and names the offending parameter.
    Assert.Throws<ArgumentOutOfRangeException>(nameof(PropMain.ConfigVersion), () => propMain.Validate());
  }

  [Fact]
  public void Validate_WithZeroDifficulty_DoesNotThrow()
  {
    // Arrange: Difficulty exactly at the allowed minimum.
    var propMain = PropMain.Default with { Difficulty = 0 };

    // Act/Assert: Validation passes at the lower boundary.
    propMain.Validate();
  }

  [Fact]
  public void Validate_WithNegativeDifficulty_ThrowsArgumentOutOfRangeExceptionNamingDifficulty()
  {
    // Arrange: Negative difficulty is below the allowed minimum of 0.
    var propMain = PropMain.Default with { Difficulty = -1 };

    // Act/Assert: Validation rejects the difficulty and names the offending parameter.
    Assert.Throws<ArgumentOutOfRangeException>(nameof(PropMain.Difficulty), () => propMain.Validate());
  }

  [Fact]
  public void Validate_WithMaxDifficulty_DoesNotThrow()
  {
    // Arrange: Difficulty exactly at the allowed maximum.
    var propMain = PropMain.Default with { Difficulty = PropMain.MaxDifficulty };

    // Act/Assert: Validation passes at the upper boundary.
    propMain.Validate();
  }

  [Fact]
  public void Validate_WithDifficultyAboveMax_ThrowsArgumentOutOfRangeExceptionNamingDifficulty()
  {
    // Arrange: Difficulty above the allowed maximum.
    var propMain = PropMain.Default with { Difficulty = PropMain.MaxDifficulty + 1 };

    // Act/Assert: Validation rejects the difficulty and names the offending parameter.
    Assert.Throws<ArgumentOutOfRangeException>(nameof(PropMain.Difficulty), () => propMain.Validate());
  }

  [Theory]
  [MemberData(nameof(BrokenTexts.Names), MemberType = typeof(BrokenTexts))]
  public void Validate_WithBrokenTextSeed_ThrowsArgumentExceptionNamingTextSeed(string name)
  {
    // Arrange: A text seed that can't be normalized, and so can't be hashed.
    var propMain = PropMain.Default with { TextSeed = BrokenTexts.Get(name) };

    // Act/Assert: Validation rejects the seed and names the offending parameter.
    Assert.Throws<ArgumentException>(nameof(PropMain.TextSeed), () => propMain.Validate());
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData(" \t")]
  [InlineData("Poznań 日本語")]
  [InlineData("\U0001F600 and \U0001F600")]
  [InlineData("a\uFFFFb")]
  public void Validate_WithUsableTextSeed_DoesNotThrow(string? textSeed)
  {
    // Arrange: No seed, a blank one (the clock is used), or valid text including a surrogate pair.
    var propMain = PropMain.Default with { TextSeed = textSeed };

    // Act/Assert: Validation passes without throwing.
    propMain.Validate();
  }
}
