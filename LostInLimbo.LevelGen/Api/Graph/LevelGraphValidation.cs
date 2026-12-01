using System;
using LostInLimbo.LevelGen.Data.Config.Graph.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Validator;

namespace LostInLimbo.LevelGen.Api.Graph;

/// <summary>
/// Public entry point for verifying that a generated world's level graph is beatable:
/// start and exit exist, the player can reach every place, every conditioned passage
/// can be opened, and mandatory objectives stay completable across one-way passages -
/// both behind and beyond them - without softlocks.
/// </summary>
/// <remarks>
/// Only <see cref="LilWorld.Graph"/> is read; map, stats and phase are ignored. Intended for
/// tests, editor tooling and bulk verification loops over many seeds. See
/// <see cref="LilResult"/> for the result shape.
/// <para>
/// Checks run in gated stages: fundamentals, identifier indexes, structure, reachability.
/// Every check of a stage reports all problems it finds; an error in a stage skips the
/// later stages, which rely on it. Each issue carries a stable <see cref="EnIssueCode"/> and
/// the ids of the nodes, edges and POIs involved.
/// </para>
/// </remarks>
public static class LevelGraphValidation
{
  /// <summary>
  /// Validates the level graph of the given world.
  /// </summary>
  /// <param name="world">World whose graph is checked.</param>
  /// <param name="validatorOpt">
  /// Validator options. <see cref="CnfValidGraphOpt.Enabled"/> is ignored: it only switches the run
  /// during generation, and this method always validates.
  /// </param>
  /// <returns>
  /// A result with every issue found (checks run in gated stages, see the remarks of the type);
  /// its <see cref="LilResult.Success"/> is <see langword="true"/> when no error was found, i.e.
  /// the graph is beatable. Warnings never fail it. Deterministic for the same graph.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="world"/> or <paramref name="validatorOpt"/> is <see langword="null"/>.</exception>
  public static LilResult Validate(LilWorld world, CnfValidGraphOpt validatorOpt)
  {
    if (world is null) throw new ArgumentNullException(nameof(world));
    if (validatorOpt is null) throw new ArgumentNullException(nameof(validatorOpt));

    // Fresh validator per call: instances must not be shared across concurrent calls.
    return new GraphValidator(world.Graph, validatorOpt).Validate();
  }
}
