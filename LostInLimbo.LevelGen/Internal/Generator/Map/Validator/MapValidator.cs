using System;
using System.Collections.Generic;
using System.Threading;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Generator.Validation;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// Verifies that a level map is consistent and correctly filled.
/// </summary>
/// <remarks>
/// <para>
/// Checks run in gated stages. Every check of a stage runs and reports every problem it finds (see
/// <see cref="LilResult.Issues"/>); when a stage reports an error, the later stages are skipped,
/// because they would index out of range or repeat the same root cause thousands of times. Warnings
/// never gate. Stages, in order:
/// </para>
/// <list type="number">
/// <item>Fundamentals: the map and its lists exist, ids are dense, tables hold their entry 0 and are
/// not too large, chunk keys lie within the limits (<see cref="MapIntegrity.CheckFundamentals"/>).</item>
/// <item>References: every id, table index and string id in range and live
/// (<see cref="MapIntegrity.CheckReferences"/>).</item>
/// <item>Structure: tables, values, the grid and space bounds (<see cref="MapGeometryChecks"/>), then the
/// rules about objects: openings, features, passages, portals, the area tree, ownership, entities,
/// pieces and the order of id lists (<see cref="MapObjectChecks"/>).</item>
/// <item>Catalog, only for a world that has one: the map names only what the theme catalog has and uses it as the catalog says
/// (<see cref="MapCatalogChecks"/>).</item>
/// </list>
/// <para>
/// Stages 1 and 2 are shared with map editor construction. Issues of one code are capped at
/// <see cref="CnfValidMapOpt.MaxIssuesPerCode"/>; scans run in canonical order (see
/// <see cref="MapIntegrity"/>), so the result is deterministic. Read-only; not safe while another
/// thread writes the map.
/// </para>
/// </remarks>
/// <param name="map">Map to verify.</param>
/// <param name="options">Validator options.</param>
/// <param name="catalog">The world's theme catalog, which may have errors; null to check the map alone.</param>
/// <param name="style">Style of the world's configuration, for its knob values; null when unknown (default values).</param>
/// <param name="isFinished">Whether the map phase is over, so nothing is built anymore; false for a map still being built.</param>
internal sealed class MapValidator(LilMap? map, CnfValidMapOpt options, ThmCatalog? catalog = null, CnfStyle? style = null, bool isFinished = false)
{
  /// <summary>Map to verify.</summary>
  private readonly LilMap? _map = map;
  /// <summary>Validator options.</summary>
  private readonly CnfValidMapOpt _options = options;
  /// <summary>The world's theme catalog; null without one.</summary>
  private readonly ThmCatalog? _catalog = catalog;
  /// <summary>Style of the world's configuration; null when unknown.</summary>
  private readonly CnfStyle? _style = style;
  /// <summary>Whether nothing is built anymore.</summary>
  private readonly bool _isFinished = isFinished;

  /// <summary>Test hook called after each stage that ran, with its number (1-based).</summary>
  internal Action<int>? AfterStageHook { get; init; }

  /// <summary>
  /// Validates the given level map.
  /// </summary>
  /// <param name="cancellationToken">Token checked between stages, between checks and once per chunk in grid scans.</param>
  /// <returns>
  /// A result with every issue found by the stages that ran (see type remarks); its
  /// <see cref="LilResult.Success"/> is <see langword="true"/> when no error was found. Always
  /// validates; whether the generator runs it at all is decided by the caller
  /// (<see cref="CnfValidMapOpt.Enabled"/>).
  /// </returns>
  /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
  public LilResult Validate(CancellationToken cancellationToken = default)
  {
    var issues = new IssueCollector(_options.MaxIssuesPerCode);
    var stages = new List<Action>
    {
      () => MapIntegrity.CheckFundamentals(_map, issues, cancellationToken),
      () => MapIntegrity.CheckReferences(_map!, issues, cancellationToken),
      () =>
      {
        MapGeometryChecks.Check(_map!, issues, cancellationToken);
        MapObjectChecks.Check(_map!, _options, _isFinished, issues, cancellationToken);
      },
    };
    if (_catalog is not null) stages.Add(() => MapCatalogChecks.Check(_map!, _catalog, _style, issues, cancellationToken));

    for (var stage = 0; stage < stages.Count; stage++)
    {
      cancellationToken.ThrowIfCancellationRequested();
      stages[stage]();
      AfterStageHook?.Invoke(stage + 1);

      // Later stages rely on what this one verified.
      if (issues.HasErrors) break;
    }

    return issues.ToResult();
  }
}
