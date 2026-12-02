using LostInLimbo.LevelGen.Data.Config;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Config set-ups shared by tests.
/// </summary>
internal static class TestConfigs
{
  /// <summary>The default generation config with the given debug section; add other sections with <c>with</c>.</summary>
  /// <param name="debug">Debug section to use.</param>
  /// <returns>A config equal to <see cref="CnfLevelGeneration.Default"/> except for its debug section.</returns>
  public static CnfLevelGeneration WithDebug(CnfDebug debug) => CnfLevelGeneration.Default with { Debug = debug };
}
