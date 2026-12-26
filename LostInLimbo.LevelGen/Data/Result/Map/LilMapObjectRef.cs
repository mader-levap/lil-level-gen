using System;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Names one map object across the linkable object lists: its kind (which list) and its id there. Ordered by kind,
/// then id, so collections of references can be sorted deterministically.
/// </summary>
/// <param name="Kind">Which object list; never <see cref="EnMapObjectKind.None"/> in a valid reference.</param>
/// <param name="Id">Id in that list (index + 1).</param>
public readonly record struct LilMapObjectRef(EnMapObjectKind Kind, int Id) : IComparable<LilMapObjectRef>
{
  /// <summary>A reference to an opening.</summary>
  /// <param name="id">Opening id.</param>
  /// <returns>The reference.</returns>
  public static LilMapObjectRef Opening(int id) => new(EnMapObjectKind.Opening, id);

  /// <summary>A reference to a feature.</summary>
  /// <param name="id">Feature id.</param>
  /// <returns>The reference.</returns>
  public static LilMapObjectRef Feature(int id) => new(EnMapObjectKind.Feature, id);

  /// <summary>A reference to an entity.</summary>
  /// <param name="id">Entity id.</param>
  /// <returns>The reference.</returns>
  public static LilMapObjectRef Entity(int id) => new(EnMapObjectKind.Entity, id);

  /// <inheritdoc/>
  public int CompareTo(LilMapObjectRef other)
  {
    var byKind = Kind.CompareTo(other.Kind);
    return byKind != 0 ? byKind : Id.CompareTo(other.Id);
  }

  /// <inheritdoc/>
  public override string ToString() => Invariant($"{Kind} {Id}");
}
