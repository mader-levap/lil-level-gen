using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Proc;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Prop.Resolvers.Graph;

namespace LostInLimbo.LevelGen.Tests.Prop;

/// <summary>
/// Sweeps <see cref="ConfigGenerator"/> across every allowed difficulty (0 through
/// <see cref="PropMain.MaxDifficulty"/>) with many seeded generations each. Asserts that
/// every generated configuration validates and keeps to hard caps and relational invariants.
/// </summary>
/// <remarks>
/// Gameplay focuses on low difficulties, but the whole allowed range must still produce valid
/// data. All runs are deterministic: seed = <c>difficulty * SeedsPerDifficulty + i</c>, so any
/// reported (difficulty, seed) pair reproduces the exact configuration. Violations are
/// collected per difficulty and reported together, so one failure does not hide others.
/// </remarks>
[Trait("Category", "Stress")]
public sealed class ConfigGeneratorHighDifficultyTests
{
  /// <summary>Number of seeded generations per difficulty.</summary>
  private const int SeedsPerDifficulty = 256;

  /// <summary>Fixed text seed so only the supporting draw stream varies across the sweep.</summary>
  private const string TextSeed = "mordor";

  /// <summary>Maximum number of violations listed in a failure message.</summary>
  private const int MaxReportedViolations = 5;

  /// <summary>Every allowed difficulty, 0 through <see cref="PropMain.MaxDifficulty"/> inclusive.</summary>
  public static TheoryData<int> AllDifficulties()
  {
    var data = new TheoryData<int>();
    for (int difficulty = 0; difficulty <= PropMain.MaxDifficulty; difficulty++)
      data.Add(difficulty);
    return data;
  }

  [Theory]
  [MemberData(nameof(AllDifficulties))]
  public void Execute_WithSeedSweepAtDifficulty_ProducesOnlyValidConfigurations(int difficulty)
  {
    // Arrange: Violation buffer for this difficulty.
    var violations = new List<string>();

    for (int i = 0; i < SeedsPerDifficulty; i++)
    {
      // Arrange: Unique, reproducible supporting seed per (difficulty, iteration).
      long seed = (long)difficulty * SeedsPerDifficulty + i;
      var propMain = new PropMain { TextSeed = TextSeed, Difficulty = difficulty, ManyThemes = true };

      // Act: Generate the configuration.
      var config = new ConfigGenerator(propMain, DebugThemeCatalog.Shared, seed).Execute();

      // Assert: Collect every violated rule for this seed.
      foreach (var violation in CheckConfiguration(config, difficulty))
        violations.Add($"seed {seed}: {violation}");
    }

    // Assert: No seed produced an invalid configuration.
    if (violations.Count > 0)
    {
      var sample = string.Join(Environment.NewLine, violations.Take(MaxReportedViolations));
      Assert.Fail(
        $"Difficulty {difficulty}: {violations.Count} violation(s) across {SeedsPerDifficulty} seeds. " +
        $"First {Math.Min(MaxReportedViolations, violations.Count)}:{Environment.NewLine}{sample}");
    }
  }

  /// <summary>
  /// Checks one generated configuration against validation, hard caps and relational invariants.
  /// </summary>
  /// <param name="config">Generated configuration.</param>
  /// <param name="difficulty">Difficulty the configuration was generated for.</param>
  /// <returns>Descriptions of every violated rule; empty when the configuration is valid.</returns>
  private static List<string> CheckConfiguration(CnfLevelGeneration config, int difficulty)
  {
    var violations = new List<string>();
    var graph = config.Graph;
    var objectives = graph.ProcOpts.NodeObjectives;

    // Full validation; record the message instead of throwing so the sweep continues.
    try
    {
      config.Validate();
    }
    catch (ArgumentException exception)
    {
      violations.Add($"Validate threw {exception.GetType().Name}: {exception.Message}");
    }

    // Hard caps, checked separately so the report names the offending value directly.
    if (graph.Size > CnfGraph.MaxSize)
      violations.Add($"Size {graph.Size} > CnfGraph.MaxSize {CnfGraph.MaxSize}");
    if (graph.ProcOpts.RelSecrets.Amount > CnfProcRelSecretsOpt.MaxAmount)
      violations.Add($"RelSecrets.Amount {graph.ProcOpts.RelSecrets.Amount} > MaxAmount {CnfProcRelSecretsOpt.MaxAmount}");

    // Relational invariants of the resolvers, valid across the whole difficulty range.
    var (sizeMin, sizeMax) = ConfigGenerator.ResolveSizeRange(difficulty);
    if (graph.Size < sizeMin || graph.Size > sizeMax)
      violations.Add($"Size {graph.Size} outside [{sizeMin}, {sizeMax}]");
    var maxConnectivity = GraphResolverExpect.MaxConnectivity(graph.Size, difficulty);
    if (graph.Connectivity < 0 || graph.Connectivity > maxConnectivity)
      violations.Add($"Connectivity {graph.Connectivity} outside [0, {maxConnectivity}]");
    var minComplexity = GraphResolverExpect.MinComplexity(graph.Size, difficulty);
    var maxComplexity = GraphResolverExpect.MaxComplexity(graph.Size, difficulty);
    if (graph.Complexity < minComplexity || graph.Complexity > maxComplexity)
      violations.Add($"Complexity {graph.Complexity} outside [{minComplexity}, {maxComplexity}]");
    var maxSecretAmount = GraphResolverExpect.MaxSecretAmount(graph.Size, difficulty);
    if (graph.ProcOpts.RelSecrets.Amount < 0 || graph.ProcOpts.RelSecrets.Amount > maxSecretAmount)
      violations.Add($"RelSecrets.Amount {graph.ProcOpts.RelSecrets.Amount} outside [0, {maxSecretAmount}]");
    var goalMax = GraphResolverExpect.MaxGoalAmount(graph.Size, difficulty);
    if (objectives.GoalAmount < 1 || objectives.GoalAmount > goalMax)
      violations.Add($"GoalAmount {objectives.GoalAmount} outside [1, {goalMax}]");
    var optGoalMax = GraphResolverExpect.MaxOptGoalAmount(graph.Size, difficulty);
    if (objectives.OptGoalAmount < 0 || objectives.OptGoalAmount > optGoalMax)
      violations.Add($"OptGoalAmount {objectives.OptGoalAmount} outside [0, {optGoalMax}]");

    // General section.
    if (config.General.Wear is not (>= 0f and <= 1f)) violations.Add($"Wear {config.General.Wear} is not from 0 to 1");
    float degeneration = config.General.Degeneration;
    if (float.IsNaN(degeneration) || float.IsInfinity(degeneration) || degeneration < 0f)
      violations.Add($"Degeneration {degeneration} is not finite and >= 0");

    // OneNode stays excluded from random builder picking.
    if (graph.GraphBuilder.Builder == EnGraphBuilder.OneNode)
      violations.Add("Builder is OneNode");

    return violations;
  }
}
