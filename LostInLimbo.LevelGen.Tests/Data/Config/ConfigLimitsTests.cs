using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
using LostInLimbo.LevelGen.Data.Config.Graph.Proc;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;

namespace LostInLimbo.LevelGen.Tests.Data.Config;

/// <summary>
/// Tests the range of every numeric setting: its limits are allowed and the next value is not. Everything is validated from the
/// root config, so a section that isn't reached from there fails too.
/// </summary>
public sealed class ConfigLimitsTests
{
  /// <summary>How far outside its range a decimal setting is tested.</summary>
  private const float FractionStep = 0.01f;

  /// <summary>Range of a whole-number setting.</summary>
  /// <param name="With">Default root config with the setting changed.</param>
  /// <param name="Min">Lowest allowed value.</param>
  /// <param name="Max">Highest allowed value; null for none.</param>
  private sealed record WholeLimit(Func<int, CnfLevelGeneration> With, int Min, int? Max = null);

  /// <summary>Range of a decimal setting.</summary>
  /// <param name="With">Default root config with the setting changed.</param>
  /// <param name="Max">Highest allowed value; null for none. The lowest is always 0.</param>
  private sealed record FractionLimit(Func<float, CnfLevelGeneration> With, float? Max = null);

  #region Settings

  /// <summary>Whole-number settings, by section and property.</summary>
  private static readonly Dictionary<string, WholeLimit> WholeLimits = new()
  {
    ["Root.ConfigVersion"] = new(value => CnfLevelGeneration.Default with { ConfigVersion = value }, 1),
    ["Graph.Size"] = new(value => Graph(graph => graph with { Size = value }), 1, CnfGraph.MaxSize),
    ["Graph.Connectivity"] = new(value => Graph(graph => graph with { Connectivity = value }), 0),
    ["Graph.Complexity"] = new(value => Graph(graph => graph with { Complexity = value }), 0),
    ["Simple.MaxExtraDegree"] = new(value => Simple(simple => simple with { MaxExtraDegree = value }), 0),
    ["Simple.MaxExtraDegreeStar"] = new(value => Simple(simple => simple with { MaxExtraDegreeStar = value }), 2),
    ["Linear.MaxEdges"] = new(value => Linear(linear => linear with { MaxEdges = value }), 2),
    ["Linear.MaxExtraDegree"] = new(value => Linear(linear => linear with { MaxExtraDegree = value }), 0),
    ["Linear.MaxConditionPerRel"] = new(value => Linear(linear => linear with { MaxConditionPerRel = value }), 1),
    ["Linear.MaxConditionDistance"] = new(value => Linear(linear => linear with { MaxConditionDistance = value }), 0, CnfGraph.MaxSize),
    ["Linear.MaxSkipDistance"] = new(value => Linear(linear => linear with { MaxSkipDistance = value }), 0, CnfGraph.MaxSize),
    ["RelSecrets.Amount"] = new(value => Secrets(secrets => secrets with { Amount = value }), 0, CnfProcRelSecretsOpt.MaxAmount),
    ["RelSecrets.MaxEdges"] = new(value => Secrets(secrets => secrets with { MaxEdges = value }), 1),
    ["RelSecrets.MaxExitDistance"] = new(value => Secrets(secrets => secrets with { MaxExitDistance = value }), 1, CnfGraph.MaxSize),
    ["NodeObjectives.GoalAmount"] = new(value => Objectives(goals => goals with { GoalAmount = value }), 0),
    ["NodeObjectives.OptGoalAmount"] = new(value => Objectives(goals => goals with { OptGoalAmount = value }), 0),
    ["NodeObjectives.WeightNoPoi"] = new(value => Objectives(goals => goals with { WeightNoPoi = value }), 1, CnfProcNodeObjectivesOpt.MaxWeight),
    ["NodeObjectives.WeightOtherPoi"] = new(value => Objectives(goals => goals with { WeightOtherPoi = value }), 1, CnfProcNodeObjectivesOpt.MaxWeight),
    ["NodeObjectives.WeightStartExitPoi"] = new(value => Objectives(goals => goals with { WeightStartExitPoi = value }), 1, CnfProcNodeObjectivesOpt.MaxWeight),
    // Linear steps, because the default curve would pass the int range long before the step cap.
    ["NodeRelSize.Steps"] = new(value => RelSize(size => size with { Steps = value, Curve = EnRelSizeCurve.Linear, Growth = 1f }), 1, CnfProcNodeRelSizeOpt.MaxSteps),
    // The largest whole number below 2^31 that a float can hold.
    ["NodeRelSize.MinSize"] = new(value => RelSize(size => size with { MinSize = value, Steps = 1 }), 1, 2147483520),
    ["NodeStyle.GroupCount"] = new(value => Proc(proc => proc with { NodeStyle = proc.NodeStyle with { GroupCount = value } }), 1),
    ["ObstaclePlacer.MaxConditionsPerEdge"] = new(value => Obstacles(placer => placer with { MaxConditionsPerEdge = value }), 1),
    ["ObstaclePlacer.MaxEdgesPerObstacle"] = new(value => Obstacles(placer => placer with { MaxEdgesPerObstacle = value }), 1),
    ["ObstaclePlacer.MaxEdgesPerObstacleFallback"] = new(value => Obstacles(placer => placer with { MaxEdgesPerObstacleFallback = value }), 1),
    ["ObstaclePlacer.SmallComplexityMax"] = new(value => Obstacles(placer => placer with { SmallComplexityMax = value }), 0),
    ["ObstaclePlacer.FreeStackedConditions"] = new(value => Obstacles(placer => placer with { FreeStackedConditions = value }), 0),
    ["MapValidator.MaxIssuesPerCode"] = new(value => MapValidator(options => options with { MaxIssuesPerCode = value }), 0),
  };

  /// <summary>Decimal settings, by section and property.</summary>
  private static readonly Dictionary<string, FractionLimit> FractionLimits = new()
  {
    ["General.Degeneration"] = new(value => CnfLevelGeneration.Default with { General = CnfGeneral.Default with { Degeneration = value } }),
    ["General.Wear"] = new(value => CnfLevelGeneration.Default with { General = CnfGeneral.Default with { Wear = value } }, 1f),
    ["Simple.ChokepointChance"] = new(value => Simple(simple => simple with { ChokepointChance = value }), 1f),
    ["Linear.ChanceObstacleBypass"] = new(value => Linear(linear => linear with { ChanceObstacleBypass = value }), 1f),
    ["Linear.ChanceReserveSecretSlots"] = new(value => Linear(linear => linear with { ChanceReserveSecretSlots = value }), 1f),
    ["RelSecrets.ChanceSecretInSecret"] = new(value => Secrets(secrets => secrets with { ChanceSecretInSecret = value }), 1f),
    ["RelSecrets.ChanceTwoPassages"] = new(value => Secrets(secrets => secrets with { ChanceTwoPassages = value }), 1f),
    ["RelSecrets.ChanceReturnToHost"] = new(value => Secrets(secrets => secrets with { ChanceReturnToHost = value }), 1f),
    ["RelSecrets.ChanceIgnoreConditionals"] = new(value => Secrets(secrets => secrets with { ChanceIgnoreConditionals = value }), 1f),
    ["NodeRelSize.Skew"] = new(value => RelSize(size => size with { Skew = value }), 1f),
    ["NodeRelSize.BiasRelationships"] = new(value => RelSize(size => size with { BiasRelationships = value })),
    ["NodeRelSize.BiasPois"] = new(value => RelSize(size => size with { BiasPois = value })),
    ["ObstaclePlacer.MainShare"] = new(value => Obstacles(placer => placer with { MainShare = value }), 1f),
    ["ObstaclePlacer.ChanceReserveSide"] = new(value => Obstacles(placer => placer with { ChanceReserveSide = value }), 1f),
    ["ObstaclePlacer.ChanceReserveSideOnly"] = new(value => Obstacles(placer => placer with { ChanceReserveSideOnly = value }), 1f),
    ["ObstaclePlacer.ChanceNestSolution"] = new(value => Obstacles(placer => placer with { ChanceNestSolution = value }), 1f),
    ["ObstaclePlacer.ChanceStack"] = new(value => Obstacles(placer => placer with { ChanceStack = value }), 1f),
    ["ObstaclePlacer.ChanceSecretBypass"] = new(value => Obstacles(placer => placer with { ChanceSecretBypass = value }), 1f),
    ["ObstaclePlacer.ChanceBypass"] = new(value => Obstacles(placer => placer with { ChanceBypass = value }), 1f),
    ["ObstaclePlacer.MaxStackLoad"] = new(value => Obstacles(placer => placer with { MaxStackLoad = value })),
    ["ObstaclePlacer.CutCostHalving"] = new(value => Obstacles(placer => placer with { CutCostHalving = value })),
    ["MapValidator.MinWindowGlass"] = new(value => MapValidator(options => options with { MinWindowGlass = value })),
    ["MapValidator.MinWalkWidth"] = new(value => MapValidator(options => options with { MinWalkWidth = value })),
    ["MapValidator.MinWalkHeight"] = new(value => MapValidator(options => options with { MinWalkHeight = value })),
    ["MapValidator.MinCrawlSize"] = new(value => MapValidator(options => options with { MinCrawlSize = value })),
  };

  /// <summary>Default config with a changed graph section.</summary>
  private static CnfLevelGeneration Graph(Func<CnfGraph, CnfGraph> change) =>
    CnfLevelGeneration.Default with { Graph = change(CnfGraph.Default) };

  /// <summary>Default config using the Simple builder with changed options.</summary>
  private static CnfLevelGeneration Simple(Func<CnfGraphBuilderSimple, CnfGraphBuilderSimple> change) =>
    Graph(graph => graph with { GraphBuilder = new CnfGraphBuilder { Builder = EnGraphBuilder.Simple, CnfSimple = change(CnfGraphBuilderSimple.Default) } });

  /// <summary>Default config using the Linear builder with changed options.</summary>
  private static CnfLevelGeneration Linear(Func<CnfGraphBuilderLinear, CnfGraphBuilderLinear> change) =>
    Graph(graph => graph with { GraphBuilder = new CnfGraphBuilder { Builder = EnGraphBuilder.Linear, CnfLinear = change(CnfGraphBuilderLinear.Default) } });

  /// <summary>Default config with changed processor options.</summary>
  private static CnfLevelGeneration Proc(Func<CnfProcOpt, CnfProcOpt> change) => Graph(graph => graph with { ProcOpts = change(CnfProcOpt.Default) });

  /// <summary>Default config with changed secret relationship options.</summary>
  private static CnfLevelGeneration Secrets(Func<CnfProcRelSecretsOpt, CnfProcRelSecretsOpt> change) =>
    Proc(proc => proc with { RelSecrets = change(proc.RelSecrets) });

  /// <summary>Default config with changed node objective options.</summary>
  private static CnfLevelGeneration Objectives(Func<CnfProcNodeObjectivesOpt, CnfProcNodeObjectivesOpt> change) =>
    Proc(proc => proc with { NodeObjectives = change(proc.NodeObjectives) });

  /// <summary>Default config with changed obstacle placer options.</summary>
  private static CnfLevelGeneration Obstacles(Func<CnfProcObstaclePlacerOpt, CnfProcObstaclePlacerOpt> change) =>
    Proc(proc => proc with { ObstaclePlacer = change(proc.ObstaclePlacer) });

  /// <summary>Default config with changed relative size options.</summary>
  private static CnfLevelGeneration RelSize(Func<CnfProcNodeRelSizeOpt, CnfProcNodeRelSizeOpt> change) =>
    Proc(proc => proc with { NodeRelSize = change(proc.NodeRelSize) });

  /// <summary>Default config with changed map validator options.</summary>
  private static CnfLevelGeneration MapValidator(Func<CnfValidMapOpt, CnfValidMapOpt> change) =>
    CnfLevelGeneration.Default with { Map = CnfLevelGeneration.Default.Map with { ValidatorOpts = change(CnfValidMapOpt.Default) } };

  /// <summary>Names of the whole-number settings.</summary>
  public static TheoryData<string> WholeSettings => new(WholeLimits.Keys);

  /// <summary>Names of the decimal settings.</summary>
  public static TheoryData<string> FractionSettings => new(FractionLimits.Keys);

  #endregion

  /// <summary>Asserts that validation accepts a config.</summary>
  private static void AssertAccepted(CnfLevelGeneration config, string setting, object value)
  {
    var error = Record.Exception(config.Validate);
    Assert.True(error is null, $"{setting} = {value} should be allowed, but: {error?.Message}");
  }

  /// <summary>Asserts that validation rejects a config, naming the property.</summary>
  private static void AssertRejected(CnfLevelGeneration config, string setting, object value)
  {
    var error = Record.Exception(config.Validate);
    Assert.True(error is ArgumentOutOfRangeException, $"{setting} = {value} should be out of range, but got: {error?.Message ?? "no error"}");
    Assert.Equal(setting.Split('.')[1], ((ArgumentOutOfRangeException)error!).ParamName);
  }

  [Theory]
  [MemberData(nameof(WholeSettings))]
  public void Validate_WholeSetting_AllowsExactlyItsRange(string setting)
  {
    // Arrange: Range of the setting.
    var limit = WholeLimits[setting];

    // Act/Assert: The lower limit is allowed, one less isn't.
    AssertAccepted(limit.With(limit.Min), setting, limit.Min);
    AssertRejected(limit.With(limit.Min - 1), setting, limit.Min - 1);

    // Act/Assert: The same at the upper limit, if there is one.
    if (limit.Max is not { } max) return;
    AssertAccepted(limit.With(max), setting, max);
    AssertRejected(limit.With(max + 1), setting, max + 1);
  }

  [Theory]
  [MemberData(nameof(FractionSettings))]
  public void Validate_DecimalSetting_AllowsExactlyItsRange(string setting)
  {
    // Arrange: Range of the setting.
    var limit = FractionLimits[setting];

    // Act/Assert: 0 is allowed; below it and anything not finite isn't.
    AssertAccepted(limit.With(0f), setting, 0f);
    foreach (var value in new[] { -FractionStep, float.NaN, float.PositiveInfinity }) AssertRejected(limit.With(value), setting, value);

    // Act/Assert: The same at the upper limit, if there is one.
    if (limit.Max is not { } max) return;
    AssertAccepted(limit.With(max), setting, max);
    AssertRejected(limit.With(max + FractionStep), setting, max + FractionStep);
  }

  [Fact]
  public void Validate_WithNullSection_ThrowsNamingTheSection()
  {
    // Arrange: Configs that miss one section each.
    var config = CnfLevelGeneration.Default;
    var cases = new Dictionary<string, CnfLevelGeneration>
    {
      ["Style"] = config with { Style = null! },
      ["Map"] = config with { Map = null! },
      ["ValidatorOpts"] = config with { Map = config.Map with { ValidatorOpts = null! } },
    };

    // Act/Assert: Each is reported by name, and the graph's validator options too.
    foreach (var (section, broken) in cases) Assert.Throws<ArgumentException>(section, broken.Validate);
    Assert.Throws<ArgumentException>("ValidatorOpts", Graph(graph => graph with { ValidatorOpts = null! }).Validate);
  }
}
