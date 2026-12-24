using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>
/// Tests <see cref="LilInset.IsValidFor"/>: margins must be finite, non-negative and leave a clear area.
/// </summary>
public sealed class LilInsetTests
{
  /// <summary>A 1x2 door rect in a wall.</summary>
  private static readonly LilFaceRect DoorRect = new(EnDimension.X, 0, 0, 0, 1, 2);

  [Fact]
  public void Default_IsValid()
  {
    // Act/Assert: No inset is the whole rect.
    Assert.True(default(LilInset).IsValidFor(DoorRect), "Default inset should be valid.");
  }

  [Fact]
  public void DoorJambs_AreValid()
  {
    // Arrange: 0.1 m jambs, giving a 0.8 m door.
    var inset = new LilInset(0.1f, 0f, 0.1f, 0f);

    // Act/Assert: Accepted.
    Assert.True(inset.IsValidFor(DoorRect), "Jamb inset leaving a 0.8 m door should be valid.");
  }

  [Theory]
  [InlineData(-0.1f, 0f, 0f, 0f)]
  [InlineData(0f, -0.1f, 0f, 0f)]
  [InlineData(0f, 0f, -0.1f, 0f)]
  [InlineData(0f, 0f, 0f, -0.1f)]
  [InlineData(float.NaN, 0f, 0f, 0f)]
  [InlineData(0f, float.PositiveInfinity, 0f, 0f)]
  public void NegativeOrNonFiniteMargin_IsInvalid(float minU, float minV, float maxU, float maxV)
  {
    // Act/Assert: Each margin is checked.
    Assert.False(new LilInset(minU, minV, maxU, maxV).IsValidFor(DoorRect), $"Inset ({minU}, {minV}, {maxU}, {maxV}) should be invalid.");
  }

  [Theory]
  [InlineData(0.5f, 0f, 0.5f, 0f)]
  [InlineData(0f, 1f, 0f, 1f)]
  [InlineData(0.7f, 0f, 0.4f, 0f)]
  public void MarginsLeavingNoClearArea_AreInvalid(float minU, float minV, float maxU, float maxV)
  {
    // Act/Assert: Exactly zero or negative clear width/height is rejected.
    Assert.False(new LilInset(minU, minV, maxU, maxV).IsValidFor(DoorRect),
      $"Inset ({minU}, {minV}, {maxU}, {maxV}) leaves no clear area, so it should be invalid.");
  }
}
