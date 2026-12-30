namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Tests <see cref="SweepSeeds"/>.</summary>
public sealed class SweepSeedsTests
{
  [Theory]
  [InlineData(0, 3)] // met at once: only those always tried
  [InlineData(3, 3)]
  [InlineData(5, 5)] // met by the fifth
  [InlineData(100, 8)] // never met
  public void Until_StopsWhenAllIsMet_ButNotBeforeTheLeast_NorAfterTheMost(int needed, int expected)
  {
    // Act: Sweep until enough seeds were seen.
    var seen = new List<int>();
    foreach (var seed in SweepSeeds.Until(3, 8, () => seen.Count >= needed)) seen.Add(seed);

    // Assert: The seeds from 0 on, as many as expected.
    Assert.Equal(Enumerable.Range(0, expected), seen);
  }

  [Fact]
  public void Until_InvalidInput_Throws()
  {
    // Act/Assert: Refused at once, not when the first seed is asked for.
    Assert.Throws<ArgumentOutOfRangeException>("least", () => SweepSeeds.Until(-1, 8, () => true));
    Assert.Throws<ArgumentOutOfRangeException>("least", () => SweepSeeds.Until(9, 8, () => true));
    Assert.Throws<ArgumentNullException>("isDone", () => SweepSeeds.Until(3, 8, null!));
  }
}
