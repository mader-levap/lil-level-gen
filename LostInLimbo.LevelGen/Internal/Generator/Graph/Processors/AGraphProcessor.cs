using System;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Graph.Processors;

/// <summary>
/// Base of the graph processors: passes that rewrite or extend an already built graph in place,
/// each driven by its own options and its own random stream.
/// </summary>
/// <typeparam name="TOpt">Options record of the pass.</typeparam>
/// <remarks>
/// <para>
/// The base checks the arguments for null, stores them and derives the pass's random stream from
/// the graph sub-seed and the salt the pass passes in. Every pass uses a dedicated salt, so passes
/// never share a stream and adding a pass leaves the others' draws unchanged.
/// </para>
/// <para>
/// Derived constructors must validate their options in their own body, even when the graph is
/// empty, so bad options never pass silently. Validation is not a virtual call from here, which
/// lets a pass keep what validation prepares in its own read-only fields.
/// </para>
/// <para>
/// Deterministic for the same graph contents, options and seed, provided each pass keeps its own
/// ordering rules (see the derived classes).
/// </para>
/// </remarks>
internal abstract class AGraphProcessor<TOpt> where TOpt : class
{
  /// <summary>Graph the pass works on in place; may be empty.</summary>
  protected LilGraph Graph { get; }

  /// <summary>Options of the pass; validated by the derived constructor.</summary>
  protected TOpt Options { get; }

  /// <summary>Random stream of the pass, derived from <see cref="SeedGraph"/> and the pass salt.</summary>
  protected SeededRandom Random { get; }

  /// <summary>Graph sub-seed the random stream and any identifier derivations are based on.</summary>
  protected long SeedGraph { get; }

  /// <summary>
  /// Stores the inputs of the pass and derives its random stream.
  /// </summary>
  /// <param name="graph">Graph the pass works on in place; may be empty.</param>
  /// <param name="options">Options of the pass.</param>
  /// <param name="seedGraph">Graph sub-seed the random stream is derived from.</param>
  /// <param name="salt">Salt of the pass; keeps its stream apart from other passes' streams.</param>
  /// <exception cref="ArgumentNullException"><paramref name="graph"/> or <paramref name="options"/> is null.</exception>
  protected AGraphProcessor(LilGraph graph, TOpt options, long seedGraph, long salt)
  {
    if (graph is null) throw new ArgumentNullException(nameof(graph));
    if (options is null) throw new ArgumentNullException(nameof(options));

    Graph = graph;
    Options = options;
    SeedGraph = seedGraph;
    Random = new SeededRandom(SeedDerivation.Derive(seedGraph, salt));
  }

  /// <summary>Runs the pass over <see cref="Graph"/>.</summary>
  public abstract void Execute();
}
