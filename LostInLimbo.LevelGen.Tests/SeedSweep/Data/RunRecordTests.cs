using LostInLimbo.LevelGen.SeedSweep.Data;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Data;

/// <summary>Tests the derived properties of <see cref="RunRecord"/>.</summary>
public sealed class RunRecordTests
{
  [Fact]
  public void HasErrors_FollowsIssues()
  {
    // Arrange: A fresh record.
    var record = new RunRecord();

    // Assert: No issues, no errors.
    Assert.False(record.HasErrors);

    // Act: Record an error.
    record.Error("deliberate");

    // Assert: Now it has errors.
    Assert.True(record.HasErrors);
  }

  [Fact]
  public void HasErrors_WarningsOnly_IsFalse()
  {
    // Arrange: A record with a warning but no error.
    var record = new RunRecord();
    record.Warn("deliberate");

    // Act/Assert: Warnings never count as errors.
    Assert.False(record.HasErrors);
  }
}
