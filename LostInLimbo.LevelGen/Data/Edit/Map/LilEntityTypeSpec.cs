using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddEntityType"/>: the caller-set fields of a
/// <see cref="LilEntityType"/>. The editor interns <see cref="Key"/> and assigns the table index.
/// </summary>
/// <remarks>
/// <see cref="Key"/> is the entry's identity: adding the same key again with identical fields returns
/// the existing index, with different fields it is rejected.
/// </remarks>
public sealed record LilEntityTypeSpec
{
  /// <summary>Semantic key, e.g. "ent.lamp.standing"; non-empty.</summary>
  public string Key { get; init; } = "";

  /// <summary>Minimum corner of the local box, metres, relative to the pivot; finite and within the coordinate limits.</summary>
  public Vector3 BoxMin { get; init; }

  /// <summary>
  /// Maximum corner of the local box, metres, relative to the pivot; finite, within the coordinate limits and
  /// at least <see cref="BoxMin"/> on every axis (greater on every axis for <see cref="EnOccupancy.Body"/>).
  /// </summary>
  public Vector3 BoxMax { get; init; }

  /// <summary>Slots the entity claims; only defined flags.</summary>
  public EnOccupancy Occupancy { get; init; }
}
