using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests <see cref="BoundaryKinds"/>: which face axes each boundary kind may lie on.</summary>
public sealed class BoundaryKindsTests
{
  [Theory]
  [InlineData(EnBoundaryKind.None, true, true)]
  [InlineData(EnBoundaryKind.Wall, true, false)]
  [InlineData(EnBoundaryKind.Slab, false, true)]
  [InlineData(EnBoundaryKind.Railing, true, false)]
  public void FitsAxis_FollowsOrientationRule(EnBoundaryKind kind, bool vertical, bool horizontal)
  {
    // Act/Assert: X and Y faces are vertical, Z faces horizontal.
    Assert.Equal(vertical, kind.FitsAxis(EnDimension.X));
    Assert.Equal(vertical, kind.FitsAxis(EnDimension.Y));
    Assert.Equal(horizontal, kind.FitsAxis(EnDimension.Z));
  }

  [Fact]
  public void FitsAxis_UndefinedValue_Throws()
  {
    // Act/Assert: Undefined kinds and axes are rejected, naming the argument (None included: the axis is still checked).
    Assert.Equal("kind", Assert.Throws<ArgumentOutOfRangeException>(() => ((EnBoundaryKind)99).FitsAxis(EnDimension.Z)).ParamName);
    Assert.Equal("axis", Assert.Throws<ArgumentOutOfRangeException>(() => EnBoundaryKind.None.FitsAxis((EnDimension)9)).ParamName);
  }
}
