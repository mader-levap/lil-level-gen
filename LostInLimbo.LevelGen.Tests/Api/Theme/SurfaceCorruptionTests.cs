using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;

namespace LostInLimbo.LevelGen.Tests.Api.Theme;

/// <summary>Tests how much of what should not be there surfaces show at a degeneration.</summary>
public sealed class SurfaceCorruptionTests
{
  /// <summary>Data whose corruption has other bounds than its degeneration.</summary>
  private static readonly ThmDegeneration Data = new() { StartDegeneration = 10f, FullDegeneration = 20f, StartCorruption = 60f, FullCorruption = 200f };

  [Theory]
  [InlineData(0f, 0f)]
  [InlineData(60f, 0f)]
  [InlineData(130f, 0.5f)]
  [InlineData(200f, 1f)]
  [InlineData(1000f, 1f)]
  public void At_GrowsEvenlyBetweenItsBounds(float degeneration, float expected)
  {
    // Act/Assert: 0 up to the start, 1 from the end on; the bounds of the degeneration curve play no part.
    Assert.Equal(expected, SurfaceCorruption.At(Data, degeneration), 1e-6f);
  }

  [Fact]
  public void At_WithDefaultBounds_LeavesMildDegenerationClean()
  {
    // Act/Assert: Nothing at 60, all of it at 200.
    Assert.Equal([0f, 1f], new[] { 60f, 200f }.Select(degeneration => SurfaceCorruption.At(new ThmDegeneration(), degeneration)));
  }

  [Theory]
  [InlineData(-1f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void At_BadDegeneration_Throws(float degeneration)
  {
    // Act/Assert: Rejected, as is missing data.
    Assert.Throws<ArgumentOutOfRangeException>("degeneration", () => SurfaceCorruption.At(Data, degeneration));
    Assert.Throws<ArgumentNullException>("data", () => SurfaceCorruption.At(null!, 0f));
  }
}
