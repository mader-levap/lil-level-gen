using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests <see cref="MapText"/>: the exact text forms used in editor and validator messages.</summary>
public sealed class MapTextTests
{
  [Fact]
  public void Format_Point_IsParenthesizedTriple()
  {
    // Act/Assert: Negative coordinates keep their sign.
    Assert.Equal("(-3, 0, 12)", MapText.Format(new LilPoint(-3, 0, 12)));
  }

  [Fact]
  public void Describe_Face_IsCellAndAxis()
  {
    // Act/Assert: The owning cell, then the axis.
    Assert.Equal("((1, -2, 3), Y)", MapText.Describe(new LilFaceRef(new LilPoint(1, -2, 3), EnDimension.Y)));
  }

  [Fact]
  public void Describe_Box_IsMinAndSize()
  {
    // Act/Assert: Minimum corner, then size.
    Assert.Equal("(-1, 2, 0) size (4, 5, 6)", MapText.Describe(new LilBox(new LilPoint(-1, 2, 0), new LilPoint(4, 5, 6))));
  }

  [Fact]
  public void Describe_NullBox_IsNull()
  {
    // Act/Assert: No bounds read as "null".
    Assert.Equal("null", MapText.Describe((LilBox?)null));
  }
}
