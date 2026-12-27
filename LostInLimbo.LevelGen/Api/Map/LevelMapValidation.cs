using System;
using System.Threading;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

namespace LostInLimbo.LevelGen.Api.Map;

/// <summary>
/// Public entry point for verifying that a world's map is structurally consistent. Intended for
/// tests, editor tooling (after hand edits and after loading) and bulk verification loops.
/// </summary>
/// <remarks>
/// <para>
/// Checked in gated stages: fundamentals, references and structure (geometry and the rules about map objects) of
/// <see cref="LilWorld.Map"/>, then, for a world with a theme catalog, whether the map fits it
/// (<see cref="LilWorldMeta.Catalog"/>, with the knob values of <see cref="LilWorldMeta.Config"/>, if there is one). Map-graph consistency checks will be added to this same entry point, so
/// callers do not change.
/// </para>
/// <para>
/// Once the map phase is over (<see cref="LilWorld.Phase"/> is <see cref="EnPhase.Finalization"/> or later), required passages
/// that were never built are errors. Before that, they may still come.
/// </para>
/// <para>
/// Issues of one code are capped at <see cref="CnfValidMapOpt.MaxIssuesPerCode"/>, followed by one
/// summary issue. See <see cref="LilResult"/> for the result shape.
/// </para>
/// </remarks>
public static class LevelMapValidation
{
  /// <summary>
  /// Validates the map of the given world.
  /// </summary>
  /// <param name="world">World whose map is checked.</param>
  /// <param name="validatorOpt">
  /// Validator options. <see cref="CnfValidMapOpt.Enabled"/> is ignored: it only switches the run
  /// during generation, and this method always validates.
  /// </param>
  /// <param name="cancellationToken">Token checked during validation; validation only reads, so nothing needs undoing.</param>
  /// <returns>
  /// A result with every issue found; its <see cref="LilResult.Success"/> is <see langword="true"/>
  /// when no error was found. Warnings never fail it. Deterministic for the same map.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="world"/> or <paramref name="validatorOpt"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="validatorOpt"/> is invalid (see <see cref="CnfValidMapOpt.Validate"/>).</exception>
  /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
  public static LilResult Validate(LilWorld world, CnfValidMapOpt validatorOpt, CancellationToken cancellationToken = default)
  {
    if (world is null) throw new ArgumentNullException(nameof(world));
    if (validatorOpt is null) throw new ArgumentNullException(nameof(validatorOpt));
    validatorOpt.Validate();
    cancellationToken.ThrowIfCancellationRequested();

    // Fresh validator per call: instances must not be shared across concurrent calls.
    return new MapValidator(world.Map, validatorOpt, world.Meta.Catalog, world.Meta.Config?.Style, isFinished: world.Phase >= EnPhase.Finalization)
      .Validate(cancellationToken);
  }
}
