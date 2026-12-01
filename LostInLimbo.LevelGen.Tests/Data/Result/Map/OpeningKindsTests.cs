using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests <see cref="OpeningKinds"/>: the fixed per-kind table.</summary>
public sealed class OpeningKindsTests
{
  [Theory]
  [InlineData(EnOpeningKind.Doorway, true, true)]
  [InlineData(EnOpeningKind.Window, false, true)]
  [InlineData(EnOpeningKind.Arch, true, true)]
  [InlineData(EnOpeningKind.Hole, true, true)]
  [InlineData(EnOpeningKind.Vent, true, true)]
  [InlineData(EnOpeningKind.Hatch, true, true)]
  public void GetPasses_FollowsKindTable(EnOpeningKind kind, bool movement, bool sight)
  {
    // Act/Assert: The fixed table.
    Assert.Equal(new LilOpeningPasses(movement, sight), kind.GetPasses());
  }

  [Fact]
  public void GetPasses_UndefinedKind_Throws()
  {
    // Act/Assert: Undefined kinds are rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => ((EnOpeningKind)99).GetPasses());
  }

  [Theory]
  [InlineData(EnOpeningKind.Doorway, true, false)]
  [InlineData(EnOpeningKind.Arch, true, false)]
  [InlineData(EnOpeningKind.Hatch, false, true)]
  [InlineData(EnOpeningKind.Window, true, true)]
  [InlineData(EnOpeningKind.Hole, true, true)]
  [InlineData(EnOpeningKind.Vent, true, true)]
  public void FitsAxis_FollowsKindTable(EnOpeningKind kind, bool vertical, bool horizontal)
  {
    // Act/Assert: X and Y faces are vertical, Z faces horizontal.
    Assert.Equal(vertical, kind.FitsAxis(EnDimension.X));
    Assert.Equal(vertical, kind.FitsAxis(EnDimension.Y));
    Assert.Equal(horizontal, kind.FitsAxis(EnDimension.Z));
  }

  [Fact]
  public void FitsAxis_UndefinedValue_Throws()
  {
    // Act/Assert: Undefined kinds and axes are rejected, naming the argument.
    Assert.Equal("kind", Assert.Throws<ArgumentOutOfRangeException>(() => ((EnOpeningKind)99).FitsAxis(EnDimension.X)).ParamName);
    Assert.Equal("axis", Assert.Throws<ArgumentOutOfRangeException>(() => EnOpeningKind.Hole.FitsAxis((EnDimension)9)).ParamName);
  }
}
