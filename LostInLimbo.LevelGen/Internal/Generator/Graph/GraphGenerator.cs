using System;
using System.Threading;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Validator;
using LostInLimbo.LevelGen.Internal.Generator.Prepass;

namespace LostInLimbo.LevelGen.Internal.Generator.Graph;

/// <summary>
/// <para>Generates an abstract graph representing the level and its features. Modifies <c>LilGraph</c>.</para>
/// </summary>
/// <remarks>
/// <para>
/// Dispatches to the <see cref="AGraphBuilder"/> implementation selected by configuration
/// (see <see cref="GraphBuilderFactory"/>) and optionally calls graph validator.
/// </para>
/// <para>
/// Prepares the graph generator. Assumes the config was already validated by the API layer
/// (see <see cref="CnfLevelGeneration.Validate"/>) before the run was claimed.
/// </para>
/// </remarks>
/// <param name="config">Configuration data for level generation.
/// Must not be <see langword="null"/> and must be valid.</param>
/// <param name="prepData">Preparatory data based on config.</param>
/// <param name="world">World to modify.</param>
internal sealed class GraphGenerator(CnfLevelGeneration config, PrepData prepData, LilWorld world)
{
  /// <summary>Configuration data for level generation.</summary>
  private readonly CnfLevelGeneration _config = config;
  /// <summary>Preparatory data based on config.</summary>
  private readonly PrepData _prepData = prepData;

  /// <summary>World: partial or complete result of generation.</summary>
  private readonly LilWorld _world = world;

  /// <summary>
  /// Test-only hook invoked after a successful build, before the metadata pass. Lets tests
  /// act (e.g. cancel the token) while the graph is already filled. Null in production.
  /// </summary>
  internal Action? AfterBuildHook { get; init; }

  /// <summary>
  /// Creates the whole graph and optionally validates it. It is treated as a single step.
  /// </summary>
  /// <remarks>
  /// The deliberate debug failure of <see cref="CnfDebug.FailGraphValidation"/> is reported
  /// instead of running the real validator, and independently of whether validation is enabled
  /// (see <see cref="CnfValidGraphOpt.Enabled"/>). The deliberate debug warning of
  /// <see cref="CnfDebug.WarnGraphValidation"/> is appended to a successful validation result,
  /// also independently of whether validation is enabled.
  /// </remarks>
  /// <param name="cancellationToken">
  /// Token checked between build, metadata and validation and inside each of them.
  /// </param>
  /// <returns>
  /// The outcome of the run: <see cref="EnGenerationOutcome.Success"/>,
  /// <see cref="EnGenerationOutcome.BuildFailed"/> (graph may be partially mutated) or
  /// <see cref="EnGenerationOutcome.ValidationFailed"/> (built graph is intact), each failed outcome
  /// carrying its errors; a successful outcome carries the validation warnings, if any.
  /// </returns>
  /// <exception cref="OperationCanceledException">
  /// The token was cancelled. The world's graph is reset to an empty one first, so no
  /// partial graph is ever kept.
  /// </exception>
  public GraphRunResult Execute(CancellationToken cancellationToken = default)
  {
    try
    {
      return ExecuteStages(cancellationToken);
    }
    catch (OperationCanceledException)
    {
      // Builders require an empty graph, so a half-built one must never survive: a run paused
      // by precedence over cancellation publishes its world and later re-runs this phase.
      _world.Graph = new LilGraph();
      throw;
    }
  }

  /// <summary>Runs build, metadata and validation, checking the token between them.</summary>
  /// <param name="cancellationToken">Token of the run.</param>
  /// <returns>The outcome of the run; see <see cref="Execute"/>.</returns>
  private GraphRunResult ExecuteStages(CancellationToken cancellationToken)
  {
    cancellationToken.ThrowIfCancellationRequested();
    AGraphBuilder builder = GraphBuilderFactory.Create(_config.Graph.GraphBuilder);
    LilResult graphGenResult = builder.Run(_config, _prepData, _world.Graph, cancellationToken);
    if (!graphGenResult.Success)
      return GraphRunResult.FailBuild(graphGenResult);

    AfterBuildHook?.Invoke();

    cancellationToken.ThrowIfCancellationRequested();
    GraphMetadata graphMetadata = new(_world.Graph);
    graphMetadata.Generate(cancellationToken);

    if (_config.Debug?.FailGraphValidation == true)
      return GraphRunResult.FailValidation(LilResult.Fail(EnIssueCode.DebugFailure, "Deliberate validation failure."));

    cancellationToken.ThrowIfCancellationRequested();
    // Enabled is the generator's switch; the validator itself always validates.
    LilResult graphValidationResult = _config.Graph.ValidatorOpts.Enabled
      ? new GraphValidator(_world.Graph, _config.Graph.ValidatorOpts).Validate(cancellationToken)
      : LilResult.Succeed();
    if (!graphValidationResult.Success) return GraphRunResult.FailValidation(graphValidationResult);

    if (_config.Debug?.WarnGraphValidation == true)
      graphValidationResult = LilResult.FromIssues(
      [
        .. graphValidationResult.Issues,
        new LilIssue(EnIssueSeverity.Warning, EnIssueCode.DebugWarning, "Deliberate validation warning."),
      ]);

    return GraphRunResult.Succeed(graphValidationResult);
  }
}