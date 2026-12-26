using System;
using System.Threading;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result.Map;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Test;

/// <summary>
/// Debug and test builder that only imitates work: each map step sleeps and builds nothing, and the map is complete
/// after <see cref="CnfDebug.TestBuilderSteps"/> steps. Never used for real levels.
/// </summary>
/// <remarks>
/// The map stays empty, so the generator calls <see cref="BuildRoot"/> on every step; one call is one step. The sleep
/// is a plain <see cref="Thread.Sleep(int)"/>, not cancellable: cancellation is checked between steps.
/// </remarks>
internal sealed class MapBuilderTest : AMapBuilder
{
  /// <summary>Registered name of this builder.</summary>
  public const string BuilderName = "test";

  /// <inheritdoc/>
  public override string Name => BuilderName;

  /// <inheritdoc/>
  public override void BuildRoot(MapBuildContext context)
  {
    var debug = context.Config.Debug ?? CnfDebug.Default;
    Thread.Sleep(debug.TestBuilderSleep / debug.TestBuilderSteps);
  }

  /// <inheritdoc/>
  /// <exception cref="InvalidOperationException">Always: this builder creates no areas.</exception>
  public override void ExpandArea(MapBuildContext context, LilMapArea area) =>
    throw new InvalidOperationException(Invariant($"The '{BuilderName}' builder creates no areas and cannot expand area {area.Id}."));

  /// <inheritdoc/>
  public override bool IsComplete(MapBuildContext context) => context.Stats.Steps >= Steps(context);

  /// <inheritdoc/>
  public override float EstimateProgress(MapBuildContext context) =>
    Math.Min(1f, (float)context.Stats.Steps / Steps(context));

  /// <summary>Configured step count.</summary>
  private static int Steps(MapBuildContext context) => (context.Config.Debug ?? CnfDebug.Default).TestBuilderSteps;
}
