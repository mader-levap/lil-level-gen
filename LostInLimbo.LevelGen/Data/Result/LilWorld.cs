using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Stats;

namespace LostInLimbo.LevelGen.Data.Result;

/// <summary>
/// Result of generation.
/// </summary>
/// <remarks>
/// <para>
/// Pure, mutable data. Saved and loaded as binary data by <see cref="Api.Serializers.LevelGenWorldSerializer"/>.
/// All fields in all classes are serialized, including debug data, except <see cref="RunId"/>.
/// </para>
/// <para>
/// <see cref="Api.LevelGenSession.World"/> returns a private deep copy on every call, so a
/// consumer may modify it freely without affecting the generator or other callers. A
/// <c>with</c> expression copies only top-level references; use <see cref="WorldCopy.Copy"/>
/// for a fully detached copy.
/// </para>
/// </remarks>
public sealed record LilWorld
{
  /// <summary>Current phase of generation.</summary>
  public EnPhase Phase { get; set; } = EnPhase.Prepass;

  /// <summary>
  /// Properties the configuration was generated from; <see langword="null"/> when unknown (built by hand, or a run
  /// started without them). Information for consumers only: generation never reads them.
  /// </summary>
  public PropMain? Props { get; set; }

  /// <summary>
  /// Configuration this world is generated with; <see langword="null"/> for a world built by hand. A partial world
  /// needs it to be continued (see <see cref="Api.LevelGenSession.Restore"/>).
  /// </summary>
  public CnfLevelGeneration? Config { get; set; }

  /// <summary>Abstract representation of the level.</summary>
  public LilGraph Graph { get; set; } = new();

  /// <summary>Concrete representation of the map that can be used for generating meshes and objects in game.</summary>
  public LilMap Map { get; set; } = new();

  /// <summary>Statistics.</summary>
  public LilStats Stats { get; set; } = new();

  /// <summary>
  /// Id of the run that produced this world, or 0 when it does not come from a <see cref="Api.LevelGenSession"/>
  /// (built by hand or loaded).
  /// </summary>
  /// <remarks>
  /// <para>
  /// Each <see cref="Api.LevelGenSession.Start"/> (a run from scratch) and each
  /// <see cref="Api.LevelGenSession.Restore"/> takes the next id of its session: 1, 2, 3 and so on;
  /// <see cref="Api.LevelGenSession.Resume"/> keeps it, and <see cref="Api.LevelGenSession.Clear"/> does not reset
  /// the count. Ids are unique within one session only: a consumer following several sessions pairs the id
  /// with its session. The generator never reads it, so the same seed still gives the same world.
  /// </para>
  /// <para>
  /// Not serialized: it describes the session's run, not the world's content, so a loaded world has id 0.
  /// </para>
  /// <para>
  /// For a consumer redrawing only changed chunks: rebuild fully when the id differs from the drawn world's, when it
  /// is 0, or when <see cref="LilMap.RealizedRevision"/> went down; otherwise redraw
  /// <see cref="LilSpace.ChunksChangedSince"/> the drawn world's realized revision. A new run counts revisions from
  /// the start again and reuses space ids, so revisions alone cannot tell runs apart.
  /// </para>
  /// </remarks>
  public long RunId { get; set; }
}
