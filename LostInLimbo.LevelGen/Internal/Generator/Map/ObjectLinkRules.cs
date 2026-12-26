using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Rules of object links shared by the map editor (which refuses a breaking link) and the validator (which reports
/// one), so both judge a link the same way. Pure and deterministic.
/// </summary>
internal static class ObjectLinkRules
{
  /// <summary>Whether removing one end of a live link of this kind removes the other end too.</summary>
  /// <param name="kind">Link kind.</param>
  /// <returns>True only for <see cref="EnObjectLinkKind.Bound"/>.</returns>
  public static bool Cascades(EnObjectLinkKind kind) => kind == EnObjectLinkKind.Bound;

  /// <summary>The live object a reference names, or null when its kind is unknown, its id out of range, or it is removed.</summary>
  /// <param name="map">The map.</param>
  /// <param name="reference">The reference.</param>
  /// <returns>The object, or null.</returns>
  public static IMapObject? GetLive(LilMap map, LilMapObjectRef reference) => reference.Kind switch
  {
    EnMapObjectKind.Opening => Live(map.Openings, reference.Id),
    EnMapObjectKind.Feature => Live(map.Features, reference.Id),
    EnMapObjectKind.Entity => Live(map.Entities, reference.Id),
    _ => null,
  };

  /// <summary>
  /// Why a link of this kind may not join two live objects, or null when it may. Only kind-specific rules: definedness,
  /// self links and duplicates are checked by the callers. <see cref="EnObjectLinkKind.Joined"/> needs two openings
  /// (<see cref="JoinedProblem"/>); <see cref="EnObjectLinkKind.Bound"/> joins anything.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="kind">A defined kind other than <see cref="EnObjectLinkKind.None"/>.</param>
  /// <param name="a">First end, live.</param>
  /// <param name="b">Second end, live.</param>
  /// <returns>The reason, or null.</returns>
  public static string? KindProblem(LilMap map, EnObjectLinkKind kind, LilMapObjectRef a, LilMapObjectRef b)
  {
    if (kind != EnObjectLinkKind.Joined) return null;
    if (a.Kind != EnMapObjectKind.Opening || b.Kind != EnMapObjectKind.Opening)
      return $"a Joined link needs two openings, not {a} and {b}";
    return JoinedProblem(map.Openings[a.Id - 1], map.Openings[b.Id - 1]);
  }

  /// <summary>
  /// Why two openings may not be joined into one wider opening, or null when they may: same space, same kind, same
  /// axis and plane, same rows (<c>MinV</c>, <c>SizeV</c>), and touching along U.
  /// </summary>
  /// <param name="a">First opening.</param>
  /// <param name="b">Second opening.</param>
  /// <returns>The reason, or null.</returns>
  public static string? JoinedProblem(LilOpening a, LilOpening b)
  {
    var name = Invariant($"openings {a.Id} and {b.Id}");
    if (a.SpaceId != b.SpaceId) return $"{name} lie in different spaces";
    if (a.Kind != b.Kind) return $"{name} are of different kinds ({a.Kind}, {b.Kind})";
    if (a.Rect.Axis != b.Rect.Axis || a.Rect.Plane != b.Rect.Plane) return $"{name} lie on different planes";
    if (a.Rect.MinV != b.Rect.MinV || a.Rect.SizeV != b.Rect.SizeV) return $"{name} span different rows";
    var touch = a.Rect.MinU + a.Rect.SizeU == b.Rect.MinU || b.Rect.MinU + b.Rect.SizeU == a.Rect.MinU;
    return touch ? null : $"{name} do not touch along the wall";
  }

  /// <summary>The live object at an id, or null when out of range or removed.</summary>
  private static IMapObject? Live<T>(List<T> objects, int id) where T : class, IMapObject =>
    id >= 1 && id <= objects.Count && !objects[id - 1].Removed ? objects[id - 1] : null;
}
