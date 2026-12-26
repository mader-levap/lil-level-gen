using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="ThinnestPanel"/>: which of the offered panels stays, whatever the order they come in.</summary>
public sealed class ThinnestPanelTests
{
  /// <summary>Offer panels in order; each has its number as its boundary type.</summary>
  private static ThinnestPanel Offer(params (ushort Number, LilPoint Position, float Half)[] panels)
  {
    var best = default(ThinnestPanel);
    foreach (var (number, position, half) in panels)
      best.Offer(position, new PanelFace(new LilFaceRef(position, EnDimension.Z), new LilFace(number, 0, 0, 0)), half);
    return best;
  }

  [Fact]
  public void Offer_Nothing_LeavesItEmpty()
  {
    // Act/Assert: No panel, no thickness.
    Assert.True(Offer().Half == 0f, "Nothing was offered.");
  }

  [Fact]
  public void Offer_DifferentThicknesses_KeepsTheThinnest_InAnyOrder()
  {
    // Arrange: A thin panel at a higher position than a thick one.
    var thick = ((ushort)1, new LilPoint(0, 0, 0), 0.3f);
    var thin = ((ushort)2, new LilPoint(5, 5, 5), 0.1f);

    // Act/Assert: The thin one stays.
    foreach (var best in new[] { Offer(thick, thin), Offer(thin, thick) })
      Assert.True(best.Face.Face.BoundaryType == 2 && best.Half == 0.1f, $"Kept {best.Face} at {best.Half} m.");
  }

  [Theory]
  [InlineData(1, 5, 5, 2, 0, 0)]
  [InlineData(1, 2, 5, 1, 3, 0)]
  [InlineData(1, 2, 3, 1, 2, 4)]
  [InlineData(-2, 0, 0, -1, -5, -5)]
  public void Offer_EqualThicknesses_KeepsTheLowestXThenYThenZ_InAnyOrder(int lowX, int lowY, int lowZ, int highX, int highY, int highZ)
  {
    // Arrange: Two equally thin panels.
    var low = ((ushort)1, new LilPoint(lowX, lowY, lowZ), 0.1f);
    var high = ((ushort)2, new LilPoint(highX, highY, highZ), 0.1f);

    // Act/Assert: The one at the lower position stays.
    Assert.True(Offer(low, high).Face.Face.BoundaryType == 1, "Lower position offered first.");
    Assert.True(Offer(high, low).Face.Face.BoundaryType == 1, "Lower position offered last.");
  }
}
