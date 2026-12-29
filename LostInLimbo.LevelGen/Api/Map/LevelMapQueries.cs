using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Map;

/// <summary>
/// Read-only helpers over a <see cref="LilMap"/>, for consumers that only read. Pure functions:
/// nothing here changes the map, and returned collections are detached copies.
/// </summary>
/// <remarks>
/// Helpers that follow references inside the map (<see cref="BlocksMovement"/>, <see cref="BlocksSight"/>,
/// <see cref="ResolveTheme"/>, <see cref="ResolveDegeneration"/>, <see cref="ResolveWear"/>) expect sound references; on a broken map they throw
/// <see cref="InvalidOperationException"/> rather than guess. Run the map validator to find out why.
/// </remarks>
public static class LevelMapQueries
{
  #region Object links

  /// <summary>
  /// The live links touching an object (at either end), ascending by id. Removed links are skipped; the reference itself
  /// is not checked, so an unknown or removed object simply has no links. The result is a detached list.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="reference">The object.</param>
  /// <returns>The links; empty when there are none.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static IReadOnlyList<LilObjectLink> GetLinks(LilMap map, LilMapObjectRef reference)
  {
    if (map == null) throw new ArgumentNullException(nameof(map));
    var links = new List<LilObjectLink>();
    foreach (var link in map.ObjectLinks.Live())
    {
      if (link.A == reference || link.B == reference) links.Add(link);
    }
    return links;
  }

  #endregion

  #region Strings and portals

  /// <summary>
  /// Build a string → id dictionary from <see cref="LilMap.Strings"/>. Ordinal (case-sensitive,
  /// culture-independent); a duplicate string (an invalid map) maps to its lowest id. The result is a
  /// detached copy; its iteration order is unspecified.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>A new dictionary from string to its index in <see cref="LilMap.Strings"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static IReadOnlyDictionary<string, int> GetStringIds(LilMap map)
  {
    if (map == null) throw new ArgumentNullException(nameof(map));
    var ids = new Dictionary<string, int>(map.Strings.Count, StringComparer.Ordinal);
    for (var id = 0; id < map.Strings.Count; id++)
    {
      var text = map.Strings[id];
      if (text != null && !ids.ContainsKey(text)) ids.Add(text, id);
    }
    return ids;
  }

  /// <summary>
  /// Build the portal index: every face side covered by a live portal end, mapped to that portal and
  /// end. When two ends claim the same face side (an invalid map), the lowest portal id wins. The
  /// result is a detached copy; its iteration order is unspecified.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>A new dictionary from face side to portal end.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static IReadOnlyDictionary<LilFaceSideRef, LilPortalEndRef> GetPortalIndex(LilMap map)
  {
    if (map == null) throw new ArgumentNullException(nameof(map));
    var index = new Dictionary<LilFaceSideRef, LilPortalEndRef>();
    foreach (var portal in map.Portals.Live())
    {
      AddEnd(index, portal.From, new LilPortalEndRef(portal.Id, EnPortalEnd.From));
      AddEnd(index, portal.To, new LilPortalEndRef(portal.Id, EnPortalEnd.To));
    }
    return index;
  }

  /// <summary>Add every face side of one portal end, keeping existing entries (lower ids come first).</summary>
  private static void AddEnd(Dictionary<LilFaceSideRef, LilPortalEndRef> index, LilPortalEnd end, LilPortalEndRef value)
  {
    if (!end.Rect.IsWithinLimits) return; // broken end: nothing sensible to index
    foreach (var key in end.FaceSides())
      if (!index.ContainsKey(key)) index.Add(key, value);
  }

  /// <summary>
  /// Get the rigid transform of a portal, carrying positions and directions from its <c>From</c> end to
  /// its <c>To</c> end.
  /// </summary>
  /// <remarks>
  /// The direction into <c>From</c> (away from <c>From.Side</c>) maps to the direction out of <c>To</c>
  /// (toward <c>To.Side</c>); <c>From</c>'s +V axis maps to <c>To</c>'s +V axis rotated by <c>Turn</c>,
  /// counter-clockwise seen from <c>To.Side</c>; the third axis follows from right-handedness (never a
  /// mirror). The center of <c>From.Rect</c> maps to the center of <c>To.Rect</c>, so with sizes matching
  /// under the turn the whole <c>From</c> rect maps onto the <c>To</c> rect. Deterministic; the rotation
  /// is exact up to float rounding.
  /// </remarks>
  /// <param name="portal">The portal; its ends need defined axes and sides.</param>
  /// <returns>The transform.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="portal"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">An end's axis or side, or the turn, is not a defined value.</exception>
  public static LilPortalTransform GetPortalTransform(LilPortal portal)
  {
    if (portal == null) throw new ArgumentNullException(nameof(portal));
    var (intoFrom, vFrom) = EndAxes(portal.From, entering: true);
    var (outOfTo, vTo) = EndAxes(portal.To, entering: false);
    var turnedV = RotateQuarter(vTo, outOfTo, portal.Turn);
    var wFrom = Vector3.Cross(intoFrom, vFrom);
    var wTo = Vector3.Cross(outOfTo, turnedV);

    // Row-vector convention (v' = v · M): row i of M is the image of basis vector e_i.
    Vector3 Image(Vector3 axis) => GetComponent(intoFrom, axis) * outOfTo + GetComponent(vFrom, axis) * turnedV + GetComponent(wFrom, axis) * wTo;
    var x = Image(Vector3.UnitX);
    var y = Image(Vector3.UnitY);
    var z = Image(Vector3.UnitZ);
    var matrix = new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
    var rotation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(matrix));
    var translation = RectCenter(portal.To.Rect) - Vector3.Transform(RectCenter(portal.From.Rect), rotation);
    return new LilPortalTransform(rotation, translation);
  }

  /// <summary>
  /// Unit normal of an end, pointing into the end (away from its side) when <paramref name="entering"/>,
  /// out of it (toward its side) otherwise; and the unit +V axis of its faces.
  /// </summary>
  private static (Vector3 Normal, Vector3 V) EndAxes(LilPortalEnd end, bool entering)
  {
    var normal = UnitAxis(end.Rect.Axis);
    var towardSide = end.Side switch
    {
      EnFaceSide.A => -normal,
      EnFaceSide.B => normal,
      _ => throw new ArgumentOutOfRangeException(nameof(end), end.Side, "Unknown EnFaceSide value."),
    };
    return (entering ? -towardSide : towardSide, UnitAxis(end.Rect.Axis.GetV()));
  }

  /// <summary>Rotate a vector by a quarter turn counter-clockwise about a unit axis (right-hand rule).</summary>
  private static Vector3 RotateQuarter(Vector3 vector, Vector3 axis, EnQuarterTurn turn)
  {
    var quarter = Vector3.Cross(axis, vector); // vector ⟂ axis: one quarter turn
    return turn switch
    {
      EnQuarterTurn.R0 => vector,
      EnQuarterTurn.R90 => quarter,
      EnQuarterTurn.R180 => -vector,
      EnQuarterTurn.R270 => -quarter,
      _ => throw new ArgumentOutOfRangeException(nameof(turn), turn, "Unknown EnQuarterTurn value."),
    };
  }

  /// <summary>Center of a face rect in meters.</summary>
  private static Vector3 RectCenter(LilFaceRect rect)
  {
    var normal = UnitAxis(rect.Axis);
    var u = UnitAxis(rect.Axis.GetU());
    var v = UnitAxis(rect.Axis.GetV());
    return normal * rect.Plane + u * (rect.MinU + rect.SizeU / 2f) + v * (rect.MinV + rect.SizeV / 2f);
  }

  /// <summary>Unit vector along an axis.</summary>
  private static Vector3 UnitAxis(EnDimension axis) => axis switch
  {
    EnDimension.X => Vector3.UnitX,
    EnDimension.Y => Vector3.UnitY,
    EnDimension.Z => Vector3.UnitZ,
    _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Unknown EnDimension value."),
  };

  /// <summary>Component of a vector along a unit basis vector.</summary>
  private static float GetComponent(Vector3 vector, Vector3 basis) => Vector3.Dot(vector, basis);

  #endregion

  #region Themes

  /// <summary>
  /// Resolve an area's effective theme path. Walking up from the area, the nearest area that sets a
  /// level decides it, and setting a level resets every level below it: an area setting
  /// <see cref="LilMapArea.Theme"/> fixes all three levels from its own fields, one setting only
  /// <see cref="LilMapArea.Subtheme"/> fixes subtheme and zone, one setting only
  /// <see cref="LilMapArea.Zone"/> fixes the zone. Nothing else is inherited.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="areaId">Id of the area (removed areas resolve too).</param>
  /// <returns>The effective path; <see cref="LilThemePath.Theme"/> is 0 when no ancestor sets a theme.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="areaId"/> names no area.</exception>
  /// <exception cref="InvalidOperationException">A parent id is out of range or the parents form a cycle.</exception>
  public static LilThemePath ResolveTheme(LilMap map, int areaId)
  {
    if (map == null) throw new ArgumentNullException(nameof(map));
    if (areaId < 1 || areaId > map.Areas.Count)
      throw new ArgumentOutOfRangeException(nameof(areaId), areaId, "No area with this id.");

    int theme = 0, subtheme = 0, zone = 0;
    // Number of levels still open, counted from the bottom: 3 = all, 2 = theme and subtheme, 1 = theme, 0 = none.
    var open = 3;
    var id = areaId;
    for (var steps = 0; open > 0 && id != 0; steps++)
    {
      if (steps >= map.Areas.Count)
        throw new InvalidOperationException(Invariant($"Area {areaId} has a parent cycle."));
      if (id < 1 || id > map.Areas.Count)
        throw new InvalidOperationException(Invariant($"Area {areaId} has an ancestor with out-of-range id {id}."));

      var area = map.Areas[id - 1];
      if (area.Theme != 0)
      {
        theme = area.Theme;
        if (open >= 2) subtheme = area.Subtheme;
        if (open >= 3) zone = area.Zone;
        open = 0;
      }
      else if (area.Subtheme != 0 && open >= 2)
      {
        subtheme = area.Subtheme;
        if (open >= 3) zone = area.Zone;
        open = 1;
      }
      else if (area.Zone != 0 && open >= 3)
      {
        zone = area.Zone;
        open = 2;
      }
      id = area.ParentId;
    }
    return new LilThemePath(theme, subtheme, zone);
  }

  /// <summary>
  /// Resolve an area's effective degeneration: that of the nearest area, itself included, up the tree that sets one, otherwise
  /// the map's (<see cref="LilMap.Degeneration"/>). It never changes once areas own cells, so it may be cached per area.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="areaId">Id of the area (removed areas resolve too).</param>
  /// <returns>The degeneration, at least 0 on a valid map.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="areaId"/> names no area.</exception>
  /// <exception cref="InvalidOperationException">A parent id is out of range or the parents form a cycle.</exception>
  public static float ResolveDegeneration(LilMap map, int areaId) => ResolveInherited(map, areaId, area => area.Degeneration) ?? map.Degeneration;

  /// <summary>
  /// Resolve how worn an area looks: the wear of the nearest area, itself included, up the tree that sets one, otherwise the map's
  /// (<see cref="LilMap.Wear"/>). It never changes once areas own cells, so it may be cached per area.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="areaId">Id of the area (removed areas resolve too).</param>
  /// <returns>The wear, 0 to 1 on a valid map.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="areaId"/> names no area.</exception>
  /// <exception cref="InvalidOperationException">A parent id is out of range or the parents form a cycle.</exception>
  public static float ResolveWear(LilMap map, int areaId) => ResolveInherited(map, areaId, area => area.Wear) ?? map.Wear;

  /// <summary>Find the value of the nearest area, itself included, up the tree that sets one.</summary>
  /// <param name="map">The map.</param>
  /// <param name="areaId">Id of the area.</param>
  /// <param name="valueOf">Gives an area's own value; null when it sets none.</param>
  /// <returns>The value; null when no area up the tree sets one.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="areaId"/> names no area.</exception>
  /// <exception cref="InvalidOperationException">A parent id is out of range or the parents form a cycle.</exception>
  private static float? ResolveInherited(LilMap map, int areaId, Func<LilMapArea, float?> valueOf)
  {
    if (map == null) throw new ArgumentNullException(nameof(map));
    if (areaId < 1 || areaId > map.Areas.Count)
      throw new ArgumentOutOfRangeException(nameof(areaId), areaId, "No area with this id.");

    var id = areaId;
    for (var steps = 0; id != 0; steps++)
    {
      if (steps >= map.Areas.Count)
        throw new InvalidOperationException(Invariant($"Area {areaId} has a parent cycle."));
      if (id < 1 || id > map.Areas.Count)
        throw new InvalidOperationException(Invariant($"Area {areaId} has an ancestor with out-of-range id {id}."));
      var area = map.Areas[id - 1];
      if (valueOf(area) is { } value) return value;
      id = area.ParentId;
    }
    return null;
  }

  #endregion

  #region Movement and sight

  /// <summary>
  /// Whether a face blocks movement: its boundary type has <see cref="EnBoundaryFlags.BlocksMovement"/>
  /// and no opening that passes movement (<see cref="OpeningKinds.GetPasses"/>) cuts it. Direction and locks of the
  /// opening are not considered.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="face">The face.</param>
  /// <returns><see langword="true"/> when the face blocks movement.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="spaceId"/> names no live space, or the face's axis is undefined.</exception>
  /// <exception cref="InvalidOperationException">The face refers to a missing boundary type or opening.</exception>
  public static bool BlocksMovement(LilMap map, int spaceId, LilFaceRef face)
  {
    return Blocks(map, spaceId, face, EnBoundaryFlags.BlocksMovement, passes => passes.Movement);
  }

  /// <summary>
  /// Whether a face blocks sight: its boundary type has <see cref="EnBoundaryFlags.BlocksSight"/> and no
  /// opening that passes sight cuts it.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="face">The face.</param>
  /// <returns><see langword="true"/> when the face blocks sight.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="spaceId"/> names no live space, or the face's axis is undefined.</exception>
  /// <exception cref="InvalidOperationException">The face refers to a missing boundary type or opening.</exception>
  public static bool BlocksSight(LilMap map, int spaceId, LilFaceRef face)
  {
    return Blocks(map, spaceId, face, EnBoundaryFlags.BlocksSight, passes => passes.Sight);
  }

  /// <summary>Shared rule of <see cref="BlocksMovement"/> and <see cref="BlocksSight"/>.</summary>
  private static bool Blocks(LilMap map, int spaceId, LilFaceRef face, EnBoundaryFlags flag, Func<LilOpeningPasses, bool> passes)
  {
    if (map == null) throw new ArgumentNullException(nameof(map));
    if (spaceId < 1 || spaceId > map.Spaces.Count || map.Spaces[spaceId - 1].Removed)
      throw new ArgumentOutOfRangeException(nameof(spaceId), spaceId, "No live space with this id.");

    var value = map.Spaces[spaceId - 1].GetFace(face);
    if (value.BoundaryType >= map.BoundaryTypes.Count)
      throw new InvalidOperationException(Invariant($"Face {face} refers to missing boundary type {value.BoundaryType}."));
    if ((map.BoundaryTypes[value.BoundaryType].Flags & flag) == 0) return false;
    if (value.Opening == 0) return true;
    if (value.Opening < 0 || value.Opening > map.Openings.Count)
      throw new InvalidOperationException(Invariant($"Face {face} refers to missing opening {value.Opening}."));
    return !passes(map.Openings[value.Opening - 1].Kind.GetPasses());
  }

  #endregion
}
