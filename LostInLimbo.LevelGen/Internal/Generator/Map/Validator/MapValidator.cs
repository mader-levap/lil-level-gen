using System.Threading;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Validation;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// Verifies that a level map data is consistent and correctly filled.
/// </summary>
/// <remarks>
/// <para>Currently PLACEHOLDER.</para>
/// <para>
/// Reports every issue it finds in one result (see <see cref="LilResult.Issues"/>). Harmless
/// oddities are reported as warnings, which never fail validation.
/// </para>
/// </remarks>
/// <param name="map">Map to verify.</param>
/// <param name="options">Validator options.</param>
internal sealed class MapValidator(LilMap? map, CnfValidMapOpt options)
{
  /// <summary>Map to verify.</summary>
  private readonly LilMap? _map = map;
  /// <summary>Validator options.</summary>
  private readonly CnfValidMapOpt _options = options;

  /// <summary>
  /// Validates the given level map.
  /// </summary>
  /// <param name="cancellationToken">Token checked between checks (currently once, before the placeholder checks).</param>
  /// <returns>
  /// A result with every issue found; its <see cref="LilResult.Success"/> is <see langword="true"/>
  /// when no error was found. Always validates; whether the generator runs it at all is decided by
  /// the caller (<see cref="CnfValidMapOpt.Enabled"/>).
  /// </returns>
  /// <exception cref="System.OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
  public LilResult Validate(CancellationToken cancellationToken = default)
  {
    cancellationToken.ThrowIfCancellationRequested();
    var issues = new IssueCollector(_options.MaxIssuesPerCode);
    // TODO: CURRENTLY PLACEHOLDER - checks of UNDERTAKING_01 append to the collector.

    return issues.ToResult();
  }
}