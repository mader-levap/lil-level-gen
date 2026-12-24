using System.Globalization;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Tests.Utils;

/// <summary>
/// Tests <see cref="ConfigChecks"/>: bounds are inclusive, failures name the property and carry the value,
/// and float checks reject NaN and both infinities.
/// </summary>
public sealed class ConfigChecksTests
{
  /// <summary>NaN and both infinities.</summary>
  public static TheoryData<float> NonFinite => new() { float.NaN, float.PositiveInfinity, float.NegativeInfinity };

  /// <summary>Integer bounds.</summary>
  public sealed class IntegerTests
  {
    [Fact]
    public void AtLeast_AtMinimum_Passes_BelowThrows()
    {
      // Act/Assert: The minimum itself is allowed; one below is rejected with name and value.
      ConfigChecks.AtLeast(1, 1, "Value");
      var error = Assert.Throws<ArgumentOutOfRangeException>("Value", () => ConfigChecks.AtLeast(0, 1, "Value"));
      Assert.Equal(0, error.ActualValue);
      Assert.Contains("Value must be at least 1.", error.Message);
    }

    [Fact]
    public void AtMost_AtMaximum_Passes_AboveThrows()
    {
      // Act/Assert: The maximum itself is allowed; one above is rejected with name and value.
      ConfigChecks.AtMost(5, 5, "Value");
      var error = Assert.Throws<ArgumentOutOfRangeException>("Value", () => ConfigChecks.AtMost(6, 5, "Value"));
      Assert.Equal(6, error.ActualValue);
      Assert.Contains("Value must not exceed 5.", error.Message);
    }
  }

  /// <summary>Float bounds.</summary>
  public sealed class FloatTests
  {
    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [MemberData(nameof(NonFinite), MemberType = typeof(ConfigChecksTests))]
    public void FinitePositive_AboveZero_Passes_OthersThrow(float value)
    {
      // Act/Assert: The smallest positive value is allowed; the rest is rejected with name, value and place.
      ConfigChecks.FinitePositive(float.Epsilon, "Value", "It");
      var error = Assert.Throws<ArgumentOutOfRangeException>("Value", () => ConfigChecks.FinitePositive(value, "Value", "It"));
      Assert.Equal(value, error.ActualValue);
      Assert.Contains("It must be a finite value above 0.", error.Message);
    }

    [Fact]
    public void FiniteAtLeast_AtMinimum_Passes_BelowThrows()
    {
      // Act/Assert: The minimum itself is allowed; just below is rejected.
      ConfigChecks.FiniteAtLeast(0f, 0f, "Value");
      var error = Assert.Throws<ArgumentOutOfRangeException>("Value", () => ConfigChecks.FiniteAtLeast(-0.001f, 0f, "Value"));
      Assert.Contains("Value must be a finite value of at least 0.", error.Message);
    }

    [Theory]
    [MemberData(nameof(NonFinite), MemberType = typeof(ConfigChecksTests))]
    public void FiniteAtLeast_NonFinite_Throws(float value)
    {
      // Act/Assert: NaN and infinities are rejected even above the minimum.
      Assert.Throws<ArgumentOutOfRangeException>(() => ConfigChecks.FiniteAtLeast(value, 0f, "Value"));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void Chance_WithinZeroAndOne_Passes(float value)
    {
      // Act/Assert: Both ends are allowed.
      ConfigChecks.Chance(value, "Chance");
    }

    [Theory]
    [InlineData(-0.001f)]
    [InlineData(1.001f)]
    [MemberData(nameof(NonFinite), MemberType = typeof(ConfigChecksTests))]
    public void Chance_OutsideOrNonFinite_Throws(float value)
    {
      // Act/Assert: Out of range or not finite is rejected with the shared wording.
      var error = Assert.Throws<ArgumentOutOfRangeException>("Chance", () => ConfigChecks.Chance(value, "Chance"));
      Assert.Contains("Chance must be a finite value within [0, 1].", error.Message);
    }

    [Fact]
    public void FiniteWithin_FormatsBoundsInvariantly()
    {
      // Arrange: A culture with a decimal comma.
      var previousCulture = CultureInfo.CurrentCulture;
      CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
      try
      {
        // Act/Assert: Fractional bounds use a dot whatever the current culture.
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => ConfigChecks.FiniteWithin(3f, 0.5f, 2.5f, "Value"));
        Assert.Contains("[0.5, 2.5]", error.Message);
      }
      finally
      {
        CultureInfo.CurrentCulture = previousCulture;
      }
    }
  }

  /// <summary>Required sections.</summary>
  public sealed class NotNullTests
  {
    [Fact]
    public void NotNull_Present_ReturnsSameInstance()
    {
      // Act/Assert: The section is passed through.
      var section = new object();
      Assert.Same(section, ConfigChecks.NotNull(section, "Section"));
    }

    [Fact]
    public void NotNull_Missing_ThrowsArgumentExceptionNamingSection()
    {
      // Act/Assert: A missing section is an ArgumentException naming it.
      var error = Assert.Throws<ArgumentException>("Section", () => ConfigChecks.NotNull<object>(null, "Section"));
      Assert.Contains("Section config must not be null.", error.Message);
    }
  }
}
