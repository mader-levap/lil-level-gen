using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests <see cref="PassageKinds"/>: allowed directions per passage kind.</summary>
public sealed class PassageKindsTests
{
  [Theory]
  [InlineData(EnPassageKind.Door, true, true)]
  [InlineData(EnPassageKind.Vent, true, true)]
  [InlineData(EnPassageKind.Portal, true, true)]
  [InlineData(EnPassageKind.Open, true, false)]
  [InlineData(EnPassageKind.Stairs, true, false)]
  [InlineData(EnPassageKind.Climb, true, false)]
  [InlineData(EnPassageKind.Drop, false, true)]
  public void AllowsDirection_FollowsDirectionTable(EnPassageKind kind, bool bidirectional, bool oneWay)
  {
    // Act/Assert: The "Direction per kind" table.
    Assert.Equal(bidirectional, kind.AllowsDirection(EnPassageDirection.Bidirectional));
    Assert.Equal(oneWay, kind.AllowsDirection(EnPassageDirection.OneWay));
  }

  [Fact]
  public void AllowsDirection_UndefinedValue_Throws()
  {
    // Act/Assert: Undefined kinds and directions are rejected, naming the argument.
    Assert.Equal("kind", Assert.Throws<ArgumentOutOfRangeException>(() => ((EnPassageKind)99).AllowsDirection(EnPassageDirection.OneWay)).ParamName);
    Assert.Equal("direction", Assert.Throws<ArgumentOutOfRangeException>(() => EnPassageKind.Door.AllowsDirection((EnPassageDirection)9)).ParamName);
  }
}
