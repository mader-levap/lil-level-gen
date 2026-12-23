using System;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Graph.Proc;

/// <summary>
/// <para>Configuration of the secret-nodes processor (<c>ProcRelSecrets</c>).</para>
/// </summary>
/// <remarks>
/// Zero-valued behavior: <see cref="Amount"/> 0 disables the processor entirely;
/// <see cref="ChanceSecretInSecret"/> 0 never nests a secret behind another secret;
/// <see cref="ChanceTwoPassages"/> 0 never creates a secret with two passages, so the
/// three two-passage parameters never influence generation.
/// </remarks>
public sealed record CnfProcRelSecretsOpt
{
  /// <summary>Maximum allowed amount - keeps generation cost bounded.</summary>
  public const int MaxAmount = 110;

  #region Defaults

  /// <summary>
  /// Default instance: one secret node and a ten percent chance of secret-in-secret
  /// nesting.
  /// </summary>
  public static CnfProcRelSecretsOpt Default { get; } = new()
  {
    Amount = 1,
    ChanceSecretInSecret = 0.1f,
  };

  #endregion

  #region Fields

  /// <summary>
  /// Number of secret nodes to append; 0 disables the processor. Must not be negative. The hard cap is <see cref="MaxAmount"/>.
  /// </summary>
  public int Amount { get; init; } = 1;

  /// <summary>
  /// Hard cap on the number of passages a secret node created by this processor may
  /// have - entry passage, exit passage and nested secrets included. Applied to every
  /// created secret node as <see cref="LilNode.MaxEdges"/>. With 1, no secret gets two passages.
  /// <para>Must be at least 1.</para>
  /// </summary>
  public int MaxEdges { get; init; } = 3;

  /// <summary>
  /// Per-secret chance that, instead of attaching to a random ordinary node, the new
  /// secret attaches to a secret created earlier by the same processor - a
  /// secret-in-secret. The first secret always attaches to an ordinary node.
  /// <para>Must be a finite value within [0, 1].</para>
  /// </summary>
  public float ChanceSecretInSecret { get; init; } = 0.1f;

  /// <summary>
  /// Per-secret chance that the secret node has two passages instead of one. Only consulted when
  /// <see cref="MaxEdges"/> is at least 2.
  /// <para>Must be a finite value within [0, 1].</para>
  /// </summary>
  public float ChanceTwoPassages { get; init; } = 0.0f;

  /// <summary>
  /// When a secret gets two passages, per-secret chance that the passage in and the
  /// passage out connect the same node (<c>A -&gt; S -&gt; A</c>, both one way) instead of
  /// leading to a different nearby node. Only consulted when the host node still has two
  /// free relationship slots; otherwise the processor searches for a different exit node.
  /// <para>Must be a finite value within [0, 1].</para>
  /// </summary>
  public float ChanceReturnToHost { get; init; } = 0.5f;

  /// <summary>
  /// When a secret gets two passages, per-secret chance that conditional passages are
  /// ignored while searching for the exit node - the secret may then shortcut past
  /// conditional passages. When the roll misses, exit nodes that are only reachable over
  /// conditional passages are not eligible. Rolled once at the start of each two-passage
  /// secret, so a secret either allows conditional passages on its exit path or not at
  /// all. Only consulted when <see cref="ChanceTwoPassages"/> hits.
  /// <para>Must be a finite value within [0, 1].</para>
  /// </summary>
  public float ChanceIgnoreConditionals { get; init; } = 0.1f;

  /// <summary>
  /// Maximum relationship distance (hops, ignoring passage direction) between the host
  /// node and the exit node of a two-passage secret. Nearer exit nodes are proportionally
  /// more likely to be picked; nodes at the same distance are equally likely. Only
  /// consulted when <see cref="ChanceTwoPassages"/> hits.
  /// <para>Must be within [1, <see cref="CnfGraph.MaxSize"/>].</para>
  /// </summary>
  public int MaxExitDistance { get; init; } = 3;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that this config can be used for generation.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A value is out of range.</exception>
  public void Validate()
  {
    ConfigChecks.AtLeast(Amount, 0, nameof(Amount));
    ConfigChecks.AtMost(Amount, MaxAmount, nameof(Amount));
    ConfigChecks.AtLeast(MaxEdges, 1, nameof(MaxEdges));

    ConfigChecks.Chance(ChanceSecretInSecret, nameof(ChanceSecretInSecret));
    ConfigChecks.Chance(ChanceTwoPassages, nameof(ChanceTwoPassages));
    ConfigChecks.Chance(ChanceReturnToHost, nameof(ChanceReturnToHost));
    ConfigChecks.Chance(ChanceIgnoreConditionals, nameof(ChanceIgnoreConditionals));
    ConfigChecks.AtLeast(MaxExitDistance, 1, nameof(MaxExitDistance));
    ConfigChecks.AtMost(MaxExitDistance, CnfGraph.MaxSize, nameof(MaxExitDistance));
  }

  #endregion
}
