using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Catalogs.Home;

/// <summary>Tests which levels can be started with home's catalog.</summary>
public sealed class HomeStartTests
{
  /// <summary>Longest wait for the run.</summary>
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

  [Fact]
  public void Start_WithABuilderWithoutNeeds_Finishes()
  {
    // Arrange: The builder that only counts steps, in every era.
    foreach (var era in HomeLooks.Eras)
    {
      var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = 0, TestBuilderSteps = 2 }) with { Style = HomeLooks.StyleOf(era) };
      var session = new LevelGenSession();

      // Act: Run a level.
      Assert.True(session.Start(EnRunKind.All, config, HomeCatalog.Shared), "Start was refused.");
      Assert.True(SpinWait.SpinUntil(() => session.Status().Result != EnGenResult.Running, Timeout), "The run doesn't end.");

      // Assert: It worked.
      var status = session.Status();
      Assert.True(status.Result == EnGenResult.Finished, $"{era}: the run ended {status.Result} ({status.Error?.Message}).");
    }
  }

  [Fact]
  public void Start_WithThePlaceholder_IsRefused()
  {
    // Act: Start with the default builder, which furnishes from the debug theme.
    var session = new LevelGenSession();
    var exception = Assert.Throws<ArgumentException>("catalog", () => session.Start(EnRunKind.All, CnfLevelGeneration.Default, HomeCatalog.Shared));

    // Assert: The message says what is missing.
    Assert.Contains("needs theme 'debug'", exception.Message);
  }
}
