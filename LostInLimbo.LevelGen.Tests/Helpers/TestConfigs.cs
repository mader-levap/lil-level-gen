using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Config set-ups shared by tests.
/// </summary>
internal static class TestConfigs
{
  /// <summary>Name of the map builder that only steps and sleeps (see <see cref="CnfDebug.TestBuilderSteps"/>).</summary>
  public const string TestBuilder = "test";

  /// <summary>
  /// The default generation config with the given debug section and the test map builder forced, so map runs take
  /// the configured test builder steps whatever the default builder is; add other sections with <c>with</c>.
  /// </summary>
  /// <param name="debug">Debug section to use.</param>
  /// <returns>A config equal to <see cref="CnfLevelGeneration.Default"/> except for its debug section and forced builder.</returns>
  public static CnfLevelGeneration WithDebug(CnfDebug debug) => CnfLevelGeneration.Default with
  {
    Debug = debug,
    Map = CnfMap.Default with { DebugOpts = new CnfMapDebug { ForcedBuilder = TestBuilder } },
  };
}
