using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result.Stats;

namespace LostInLimbo.LevelGen.Tests.Data.Config;

/// <summary>
/// Tests the invariants of the debug configuration section.
/// </summary>
public sealed class CnfDebugTests
{
  [Fact]
  public void Validate_WithNegativeTestBuilderSleep_ThrowsNamingTestBuilderSleep()
  {
    // Arrange: Debug config asking the test builder to sleep for a negative time.
    var debug = new CnfDebug { TestBuilderSleep = -1 };

    // Act/Assert: The out-of-range value is rejected naming the offending property.
    Assert.Throws<ArgumentOutOfRangeException>("TestBuilderSleep", () => debug.Validate());
  }

  [Fact]
  public void Validate_WithTestBuilderStepsBelowOne_ThrowsNamingTestBuilderSteps()
  {
    // Arrange: Debug config asking the test builder for less than one step.
    var debug = new CnfDebug { TestBuilderSteps = 0 };

    // Act/Assert: The out-of-range value is rejected naming the offending property.
    Assert.Throws<ArgumentOutOfRangeException>("TestBuilderSteps", () => debug.Validate());
  }

  [Fact]
  public void Validate_WithBoundaries_DoesNotThrow()
  {
    // Arrange: Debug config at the lowest valid values of both numeric settings.
    var debug = new CnfDebug { TestBuilderSleep = 0, TestBuilderSteps = 1 };

    // Act/Assert: The documented boundaries are inclusive, so validation completes normally.
    debug.Validate();
  }

  [Fact]
  public void Validate_WithDefaultInstance_DoesNotThrow()
  {
    // Arrange/Act: The default instance uses the documented defaults.
    var debug = CnfDebug.Default;

    // Assert: No invariant is violated, so validation completes normally.
    debug.Validate();
  }

  [Fact]
  public void Defaults_WithFreshInstance_HaveFailureHooksDisabled()
  {
    // Arrange/Act: A freshly constructed debug config.
    var debug = new CnfDebug();

    // Assert: No deliberate failure hook is active and no end phase is set unless a test sets them.
    Assert.False(debug.FailAtStart, "FailAtStart should be off by default.");
    Assert.False(debug.FailGraphBuild, "FailGraphBuild should be off by default.");
    Assert.False(debug.FailGraphValidation, "FailGraphValidation should be off by default.");
    Assert.Null(debug.EndAtPhase);
  }

  [Fact]
  public void Validate_WithUndefinedEndAtPhase_ThrowsNamingEndAtPhase()
  {
    // Arrange: Debug config stopping after a phase that does not exist.
    var debug = new CnfDebug { EndAtPhase = (EnPhase)99 };

    // Act/Assert: The undefined value is rejected naming the offending property.
    Assert.Throws<ArgumentOutOfRangeException>("EndAtPhase", () => debug.Validate());
  }

  [Theory]
  [InlineData(EnPhase.Prepass)]
  [InlineData(EnPhase.Graph)]
  [InlineData(EnPhase.Map)]
  [InlineData(EnPhase.Finalization)]
  [InlineData(EnPhase.Completed)]
  public void Validate_WithDefinedEndAtPhase_DoesNotThrow(EnPhase endAtPhase)
  {
    // Arrange: Debug config stopping after a defined phase.
    var debug = new CnfDebug { EndAtPhase = endAtPhase };

    // Act/Assert: Every defined phase is accepted.
    debug.Validate();
  }
}
