using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Status;

namespace LostInLimbo.LevelGen.Tests.Status;

/// <summary>
/// Tests <see cref="EnGenResultExtensions"/>.
/// </summary>
public sealed class EnGenResultExtensionsTests
{
  [Theory]
  [InlineData(EnGenResult.Paused, true)]
  [InlineData(EnGenResult.Finished, true)]
  [InlineData(EnGenResult.ValidationError, true)]
  [InlineData(EnGenResult.None, false)]
  [InlineData(EnGenResult.Running, false)]
  [InlineData(EnGenResult.Error, false)]
  [InlineData(EnGenResult.Cancelled, false)]
  public void CarriesWorld_ReturnsTrueOnlyForStableTerminalStates(EnGenResult result, bool expected)
  {
    // Act: Classify the result.
    var carriesWorld = result.CarriesWorld();

    // Assert: Only Paused, Finished and ValidationError expose a world.
    Assert.Equal(expected, carriesWorld);
  }

  [Fact]
  public void CarriesWorld_CasesCoverEveryResultValue()
  {
    // Arrange: Number of values classified by the theory above.
    const int classifiedValues = 7;

    // Act: Count the enum members.
    var count = Enum.GetValues(typeof(EnGenResult)).Length;

    // Assert: A new result value must be added to the theory with its decision.
    Assert.Equal(classifiedValues, count);
  }
}
