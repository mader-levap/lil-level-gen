using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests <see cref="FeatureKinds"/>: direction, mount and shape rules per feature kind.</summary>
public sealed class FeatureKindsTests
{
  [Theory]
  [InlineData(EnFeatureKind.Stairs, true)]
  [InlineData(EnFeatureKind.Ramp, true)]
  [InlineData(EnFeatureKind.Ladder, false)]
  [InlineData(EnFeatureKind.Rope, false)]
  public void NeedsDirection_OnlyStairsAndRamps(EnFeatureKind kind, bool expected)
  {
    // Act/Assert: Kinds with an ascent need a direction.
    Assert.Equal(expected, kind.NeedsDirection());
  }

  [Theory]
  // Ladder: walls or free-standing.
  [InlineData(EnFeatureKind.Ladder, EnMount.None, true)]
  [InlineData(EnFeatureKind.Ladder, EnMount.XMinus, true)]
  [InlineData(EnFeatureKind.Ladder, EnMount.XPlus, true)]
  [InlineData(EnFeatureKind.Ladder, EnMount.YMinus, true)]
  [InlineData(EnFeatureKind.Ladder, EnMount.YPlus, true)]
  [InlineData(EnFeatureKind.Ladder, EnMount.Floor, false)]
  [InlineData(EnFeatureKind.Ladder, EnMount.Ceiling, false)]
  // Rope: ceiling or hanging free.
  [InlineData(EnFeatureKind.Rope, EnMount.None, true)]
  [InlineData(EnFeatureKind.Rope, EnMount.Ceiling, true)]
  [InlineData(EnFeatureKind.Rope, EnMount.Floor, false)]
  [InlineData(EnFeatureKind.Rope, EnMount.XMinus, false)]
  [InlineData(EnFeatureKind.Rope, EnMount.YPlus, false)]
  // Stairs and ramps: never mounted.
  [InlineData(EnFeatureKind.Stairs, EnMount.None, true)]
  [InlineData(EnFeatureKind.Stairs, EnMount.Floor, false)]
  [InlineData(EnFeatureKind.Stairs, EnMount.XPlus, false)]
  [InlineData(EnFeatureKind.Ramp, EnMount.None, true)]
  [InlineData(EnFeatureKind.Ramp, EnMount.Ceiling, false)]
  [InlineData(EnFeatureKind.Ramp, EnMount.YMinus, false)]
  public void AllowsMount_FollowsKindRules(EnFeatureKind kind, EnMount mount, bool expected)
  {
    // Act/Assert: Each kind allows exactly its mounts.
    Assert.Equal(expected, kind.AllowsMount(mount));
  }

  [Theory]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.None, false)]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Straight, true)]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.UTurn, true)]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Spiral, true)]
  [InlineData(EnFeatureKind.Ramp, EnFeatureShape.None, true)]
  [InlineData(EnFeatureKind.Ramp, EnFeatureShape.Straight, false)]
  [InlineData(EnFeatureKind.Ladder, EnFeatureShape.None, true)]
  [InlineData(EnFeatureKind.Ladder, EnFeatureShape.Spiral, false)]
  [InlineData(EnFeatureKind.Rope, EnFeatureShape.None, true)]
  [InlineData(EnFeatureKind.Rope, EnFeatureShape.UTurn, false)]
  public void AllowsShape_OnlyStairsHaveOne(EnFeatureKind kind, EnFeatureShape shape, bool expected)
  {
    // Act/Assert: Stairs need a shape; other kinds have none.
    Assert.True(kind.AllowsShape(shape) == expected, $"{kind} with {shape}: expected {expected}.");
  }

  [Fact]
  public void UndefinedValues_Throw()
  {
    // Act/Assert: Undefined kinds, mounts and shapes are rejected, naming the argument.
    Assert.Throws<ArgumentOutOfRangeException>("kind", () => ((EnFeatureKind)99).NeedsDirection());
    Assert.Throws<ArgumentOutOfRangeException>("kind", () => ((EnFeatureKind)99).AllowsMount(EnMount.None));
    Assert.Throws<ArgumentOutOfRangeException>("mount", () => EnFeatureKind.Stairs.AllowsMount((EnMount)99));
    Assert.Throws<ArgumentOutOfRangeException>("shape", () => EnFeatureKind.Stairs.AllowsShape((EnFeatureShape)99));
    Assert.Throws<ArgumentOutOfRangeException>("kind", () => ((EnFeatureKind)99).AllowsShape(EnFeatureShape.None));
  }
}
