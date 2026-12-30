using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Map rules applied both by the map editor (refusing a write) and by the map validator (reporting a
/// broken map), kept in one place so the two never drift apart. Pure and deterministic.
/// </summary>
internal static class MapRules
{
  /// <summary>
  /// Whether a rect lies within a box: its plane in [min, max] (faces on the max edge count as inside), its U
  /// and V ranges inside.
  /// </summary>
  /// <param name="rect">Rect to test.</param>
  /// <param name="bounds">Box (min inclusive, max exclusive in cells).</param>
  /// <returns><see langword="true"/> when the rect lies within the box.</returns>
  public static bool IsRectInBounds(LilFaceRect rect, LilBox bounds)
  {
    var (minPlane, minU, minV) = FaceAddressing.FromPoint(rect.Axis, bounds.Min);
    var (maxPlane, maxU, maxV) = FaceAddressing.FromPoint(rect.Axis, bounds.Max);
    return rect.Plane >= minPlane && rect.Plane <= maxPlane
      && rect.MinU >= minU && rect.MaxU <= maxU
      && rect.MinV >= minV && rect.MaxV <= maxV;
  }

  /// <summary>
  /// Whether a mount of a cell has support: <see cref="EnMount.Floor"/> needs a movement-blocking boundary or
  /// a solid cell below; walls and <see cref="EnMount.Ceiling"/> need a mountable boundary or a solid cell
  /// behind. A cell beyond the coordinate limits is never solid. Openings are not considered.
  /// </summary>
  /// <param name="map">Map holding the boundary types.</param>
  /// <param name="space">Space of the cell.</param>
  /// <param name="cell">The mounted cell.</param>
  /// <param name="mount">Face of the cell; not <see cref="EnMount.None"/>.</param>
  /// <returns><see langword="true"/> when the face holds the mount.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="mount"/> names no face.</exception>
  public static bool HasSupport(LilMap map, LilSpace space, LilPoint cell, EnMount mount)
  {
    var (face, side) = FaceAddressing.FaceOf(cell, mount);
    var needed = mount == EnMount.Floor ? EnBoundaryFlags.BlocksMovement : EnBoundaryFlags.Mountable;
    if ((map.BoundaryTypes[space.GetFace(face).BoundaryType].Flags & needed) != 0) return true;

    var behind = face.GetCell(side.Opposite());
    return CoordinateLimits.IsCellInLimits(behind) && space.GetCell(behind).Fill == EnCellFill.Solid;
  }

  /// <summary>
  /// The one-cell layer of a box of cells next to a face: the cells that touch what a feature or an entity with that
  /// mount is mounted on (e.g. the top layer for <see cref="EnMount.Ceiling"/>, a whole side for a wall mount).
  /// </summary>
  /// <param name="box">Feature box or entity footprint.</param>
  /// <param name="mount">Face; not <see cref="EnMount.None"/>.</param>
  /// <returns>The layer.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="mount"/> names no face.</exception>
  public static LilBox MountedLayer(LilBox box, EnMount mount)
  {
    var min = box.Min;
    var size = box.Size;
    return mount switch
    {
      EnMount.XMinus => new LilBox(min, size with { X = 1 }),
      EnMount.XPlus => new LilBox(min with { X = box.Max.X - 1 }, size with { X = 1 }),
      EnMount.YMinus => new LilBox(min, size with { Y = 1 }),
      EnMount.YPlus => new LilBox(min with { Y = box.Max.Y - 1 }, size with { Y = 1 }),
      EnMount.Floor => new LilBox(min, size with { Z = 1 }),
      EnMount.Ceiling => new LilBox(min with { Z = box.Max.Z - 1 }, size with { Z = 1 }),
      _ => throw new ArgumentOutOfRangeException(nameof(mount), mount, "Mount must name one of the six faces."),
    };
  }

  /// <summary>Order of opening locks: by <see cref="LilCondition.Type"/>, then <see cref="LilCondition.RequiresPoi"/>.</summary>
  /// <param name="left">First lock.</param>
  /// <param name="right">Second lock.</param>
  /// <returns>Negative, zero or positive, as <see cref="IComparable{T}.CompareTo"/>.</returns>
  public static int CompareLocks(LilCondition left, LilCondition right) =>
    left.Type != right.Type ? left.Type.CompareTo(right.Type) : left.RequiresPoi.CompareTo(right.RequiresPoi);

  /// <summary>Whether every cell of a box lies under an area (owned by it or a descendant); unowned cells are under nothing.</summary>
  /// <param name="map">The map.</param>
  /// <param name="space">Space of the cells.</param>
  /// <param name="cells">The cells.</param>
  /// <param name="areaId">The area.</param>
  /// <returns><see langword="true"/> when all cells lie under the area.</returns>
  public static bool AreAllCellsUnder(LilMap map, LilSpace space, LilBox cells, int areaId)
  {
    var all = true;
    space.ForEachOwner(cells, (_, owner) => all &= AreaTree.IsUnder(map, owner, areaId));
    return all;
  }

  /// <summary>
  /// Whether two cell owners lie under a passage's <c>AreaA</c> and <c>AreaB</c>, one each, either way around;
  /// owner 0 (unowned) is under nothing.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="first">Owner of one cell.</param>
  /// <param name="second">Owner of the other cell.</param>
  /// <param name="passage">The passage.</param>
  /// <returns><see langword="true"/> when one owner is under <c>AreaA</c> and the other under <c>AreaB</c>.</returns>
  public static bool AreOwnersBetween(LilMap map, int first, int second, LilPassage passage) =>
    (AreaTree.IsUnder(map, first, passage.AreaA) && AreaTree.IsUnder(map, second, passage.AreaB))
    || (AreaTree.IsUnder(map, first, passage.AreaB) && AreaTree.IsUnder(map, second, passage.AreaA));

  /// <summary>Whether an opening's <c>PassableFrom</c> lets the player through from a side.</summary>
  /// <param name="passableFrom">The opening's setting.</param>
  /// <param name="side">The side the player comes from.</param>
  /// <returns><see langword="true"/> for <see cref="EnOpeningPass.Both"/> or the matching side.</returns>
  public static bool IsPassableFrom(EnOpeningPass passableFrom, EnFaceSide side) =>
    passableFrom == EnOpeningPass.Both || passableFrom == (side == EnFaceSide.A ? EnOpeningPass.FromSideA : EnOpeningPass.FromSideB);

  /// <summary>
  /// Why an opening's <c>PassableFrom</c> breaks its passage's direction: on a one-way door, vent or drop it names
  /// one side, all of whose cells lie under <c>AreaA</c>; on any other passage it is <c>Both</c>. One-way portal
  /// passages are judged by the portal, but <see cref="EnOpeningPass.None"/> fits no passage at all.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="space">Space of the opening.</param>
  /// <param name="rect">The opening's rect.</param>
  /// <param name="passableFrom">The opening's setting.</param>
  /// <param name="passage">The passage; kind and direction defined.</param>
  /// <returns><see langword="null"/> when the rule holds; otherwise the problem.</returns>
  public static string? FindOpeningSideProblem(LilMap map, LilSpace space, LilFaceRect rect, EnOpeningPass passableFrom, LilPassage passage)
  {
    if (passableFrom == EnOpeningPass.None)
      return Invariant($"An opening nobody can pass (PassableFrom None) can't belong to a passage, but it would to passage {passage.Id}.");
    var oneWay = passage.Direction == EnPassageDirection.OneWay;
    if (oneWay && passage.Kind == EnPassageKind.Portal) return null;
    if (!oneWay || passage.Kind is not (EnPassageKind.Door or EnPassageKind.Vent or EnPassageKind.Drop))
      return passableFrom == EnOpeningPass.Both ? null
        : Invariant($"Openings of passage {passage.Id} ({passage.Direction} {passage.Kind}) are passable from both sides.");

    if (passableFrom == EnOpeningPass.Both)
      return Invariant($"Passage {passage.Id} is one-way, so its opening is passable from the AreaA side only.");
    var side = passableFrom == EnOpeningPass.FromSideA ? EnFaceSide.A : EnFaceSide.B;
    return AreAllCellsUnder(map, space, rect.GetCells(side), passage.AreaA) ? null
      : Invariant($"PassableFrom {passableFrom}: the cells on that side of {rect} are not all under area {passage.AreaA} ") +
        Invariant($"(AreaA of one-way passage {passage.Id}).");
  }

  /// <summary>
  /// Why an opening's <c>PassableFrom</c>, locks and secrecy don't go together: an arch has nothing that could hold anyone back,
  /// so it is open from both sides, without locks and not secret; an opening nobody can pass has no locks, since no key would
  /// help.
  /// </summary>
  /// <param name="kind">Kind of the opening.</param>
  /// <param name="passableFrom">From which sides it can be passed.</param>
  /// <param name="hasLocks">Whether it has locks.</param>
  /// <param name="isSecret">Whether it is secret.</param>
  /// <returns><see langword="null"/> when they do; otherwise the problem as a sentence.</returns>
  public static string? FindPassProblem(EnOpeningKind kind, EnOpeningPass passableFrom, bool hasLocks, bool isSecret)
  {
    if (kind == EnOpeningKind.Arch)
    {
      if (passableFrom != EnOpeningPass.Both) return $"An arch has no leaf, so it is passable from both sides, not {passableFrom}.";
      if (hasLocks) return "An arch has no leaf, so it can't be locked.";
      if (isSecret) return "An arch has no leaf, so it can't be secret.";
    }
    return passableFrom == EnOpeningPass.None && hasLocks ? "An opening nobody can pass (PassableFrom None) can't have locks." : null;
  }

  /// <summary>Whether two portal end rects have matching sizes under a turn (U and V swapped for <c>R90</c> and <c>R270</c>).</summary>
  /// <param name="from">Rect of <c>From</c>.</param>
  /// <param name="to">Rect of <c>To</c>.</param>
  /// <param name="turn">The portal's turn.</param>
  /// <returns><see langword="true"/> when the sizes match.</returns>
  public static bool PortalSizesMatch(LilFaceRect from, LilFaceRect to, EnQuarterTurn turn)
  {
    var swapped = turn is EnQuarterTurn.R90 or EnQuarterTurn.R270;
    var (toU, toV) = swapped ? (to.SizeV, to.SizeU) : (to.SizeU, to.SizeV);
    return from.SizeU == toU && from.SizeV == toV;
  }

  /// <summary>
  /// Why a portal end's faces don't let the player through from its side: either no face has a
  /// movement-blocking boundary, or every face carries one opening whose rect equals the end's rect, whose kind
  /// passes movement and which is passable from that side. An opening with an undefined kind or
  /// <c>PassableFrom</c> (only in a broken map, reported by the validator as such) is not judged.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="space">Space of the end.</param>
  /// <param name="end">The end; rect within the limits, side defined.</param>
  /// <returns><see langword="null"/> when passable; otherwise the problem.</returns>
  public static string? FindPortalEndBlock(LilMap map, LilSpace space, LilPortalEnd end)
  {
    var openingId = space.GetFace(end.Rect.GetFace(end.Rect.MinU, end.Rect.MinV)).Opening;
    foreach (var face in end.Rect.Faces())
    {
      var value = space.GetFace(face);
      if (value.Opening != openingId)
        return Invariant($"the faces of {end.Rect} are not covered by one opening (face {face}).");
      if (openingId == 0 && (map.BoundaryTypes[value.BoundaryType].Flags & EnBoundaryFlags.BlocksMovement) != 0)
        return Invariant($"face {face} blocks movement and carries no opening.");
    }
    if (openingId == 0) return null;

    var opening = map.Openings[openingId - 1];
    if (!EnumBytes.IsDefined(opening.Kind) || !EnumBytes.IsDefined(opening.PassableFrom)) return null;
    if (opening.Rect != end.Rect)
      return Invariant($"opening {openingId} has rect {opening.Rect}, not the end's rect {end.Rect}.");
    if (!opening.Kind.GetPasses().Movement)
      return Invariant($"opening {openingId} is a {opening.Kind}, which doesn't pass movement.");
    return IsPassableFrom(opening.PassableFrom, end.Side) ? null : Invariant($"opening {openingId} is not passable from side {end.Side}.");
  }

  /// <summary>The first cell on a portal end's side that is solid or unowned, with the reason.</summary>
  /// <param name="space">Space of the end.</param>
  /// <param name="end">The end; rect within the limits, side defined.</param>
  /// <returns><see langword="null"/> when every cell is non-solid and owned; otherwise the cell and the problem.</returns>
  public static (LilPoint Cell, string Problem)? FindPortalEndCellProblem(LilSpace space, LilPortalEnd end)
  {
    (LilPoint, string)? problem = null;
    space.ForEachCell(end.Rect.GetCells(end.Side), (cell, value) =>
    {
      if (problem is not null) return;
      if (value.Fill == EnCellFill.Solid) problem = (cell, Invariant($"cell {cell} on the end's side is solid."));
      else if (space.GetOwner(cell) == 0) problem = (cell, Invariant($"cell {cell} on the end's side is not owned."));
    });
    return problem;
  }

  /// <summary>
  /// Whether a mounted entity's position lies on the plane of the mounted face of its anchor cell, within
  /// <see cref="MapTolerances.PositionEpsilon"/>.
  /// </summary>
  /// <param name="position">Position in meters.</param>
  /// <param name="anchor">Anchor cell.</param>
  /// <param name="mount">Face of the anchor cell; not <see cref="EnMount.None"/>.</param>
  /// <returns><see langword="true"/> when the position lies on the plane.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="mount"/> names no face.</exception>
  public static bool IsOnMountPlane(Vector3 position, LilPoint anchor, EnMount mount)
  {
    var (face, _) = FaceAddressing.FaceOf(anchor, mount);
    var coordinate = face.Axis switch { EnDimension.X => position.X, EnDimension.Y => position.Y, _ => position.Z };
    return Math.Abs(coordinate - face.Plane) <= MapTolerances.PositionEpsilon;
  }

  /// <summary>Whether a position lies in the closed box of a cell, within <see cref="MapTolerances.PositionEpsilon"/>.</summary>
  /// <param name="position">Position in meters.</param>
  /// <param name="anchor">Anchor cell.</param>
  /// <returns><see langword="true"/> when the position lies in <c>[x, x+1] × [y, y+1] × [z, z+1]</c> (with the epsilon).</returns>
  public static bool IsInAnchorBox(Vector3 position, LilPoint anchor) =>
    IsInRange(position.X, anchor.X) && IsInRange(position.Y, anchor.Y) && IsInRange(position.Z, anchor.Z);

  /// <summary>
  /// Whether a position lies in the closed box of a block of cells, within <see cref="MapTolerances.PositionEpsilon"/>:
  /// the rule for a carried entity's position, which must lie in its own footprint (its anchor is a cell of its support's
  /// footprint, and its pivot may rise past it: a book standing on its edge has its pivot mid-height).
  /// </summary>
  /// <param name="position">Position in meters.</param>
  /// <param name="cells">The cells, <c>[Min, Max)</c>.</param>
  /// <returns><see langword="true"/> when the position lies in <c>[Min, Max]</c> on every axis (with the epsilon).</returns>
  public static bool IsInCellsBox(Vector3 position, LilBox cells) =>
    IsInRange(position.X, cells.Min.X, cells.Max.X) && IsInRange(position.Y, cells.Min.Y, cells.Max.Y) && IsInRange(position.Z, cells.Min.Z, cells.Max.Z);

  /// <summary>
  /// Whether an entity's position lies where it must: in its closed anchor box (<see cref="IsInAnchorBox"/>) on the grid;
  /// in the closed box of its own footprint (<see cref="IsInCellsBox"/>) when carried. Null when that footprint can't be
  /// computed (a bad type, rotation or position, reported by other rules).
  /// </summary>
  /// <param name="map">The map, for the entity's type.</param>
  /// <param name="entity">The entity; finite position.</param>
  /// <returns>Whether the position is placed right, or null when unknown.</returns>
  public static bool? IsPositionPlaced(LilMap map, LilEntity entity)
  {
    if (entity.Support == 0) return IsInAnchorBox(entity.Position, entity.Anchor);
    if (entity.Type == 0 || entity.Type >= map.EntityTypes.Count || !EntityFootprint.CanCompute(entity, map.EntityTypes[entity.Type])) return null;
    return IsInCellsBox(entity.Position, EntityFootprint.Cells(entity, map.EntityTypes[entity.Type]));
  }

  /// <summary>Whether a coordinate lies in <c>[cell, cell + 1]</c> within <see cref="MapTolerances.PositionEpsilon"/>.</summary>
  private static bool IsInRange(float value, int cell) => IsInRange(value, cell, cell + 1);

  /// <summary>Whether a coordinate lies in <c>[min, max]</c> within <see cref="MapTolerances.PositionEpsilon"/>.</summary>
  private static bool IsInRange(float value, int min, int max) =>
    value >= min - MapTolerances.PositionEpsilon && value <= max + MapTolerances.PositionEpsilon;

  #region Facades

  /// <summary>Smallest width of a bay in cells.</summary>
  public const int MinBayWidth = 2;

  /// <summary>Largest width of a bay in cells.</summary>
  public const int MaxBayWidth = 3;

  /// <summary>
  /// Why the facades of one area break the rules: each is a wall (axis X or Y) within the coordinate limits with a defined front;
  /// its bays, if it has any, are <see cref="MinBayWidth"/> or <see cref="MaxBayWidth"/> cells wide and add up to its length; no
  /// two overlap.
  /// </summary>
  /// <param name="facades">The facades; they and their bay lists not null.</param>
  /// <returns><see langword="null"/> when the rules hold; otherwise the first problem as a sentence.</returns>
  public static string? FindFacadeProblem(IReadOnlyList<LilFacade> facades)
  {
    for (var index = 0; index < facades.Count; index++)
    {
      var facade = facades[index];
      var rect = facade.Rect;
      if (rect.Axis is not (EnDimension.X or EnDimension.Y)) return Invariant($"Facade {index} lies on {rect.Axis} faces; a facade is a wall.");
      if (!rect.IsWithinLimits) return Invariant($"Facade {index} has rect {rect}, which is empty or outside the coordinate limits.");
      if (!EnumBytes.IsDefined(facade.Front)) return Invariant($"Facade {index} has the undefined front {(int)facade.Front}.");
      if (FindBayProblem(facade) is { } bayProblem) return Invariant($"Facade {index}: {bayProblem}");
      for (var other = 0; other < index; other++)
        if (facades[other].Rect.Intersects(rect)) return Invariant($"Facades {other} and {index} overlap.");
    }
    return null;
  }

  /// <summary>Why the bays of a facade don't divide it; null when they do or there are none.</summary>
  private static string? FindBayProblem(LilFacade facade)
  {
    if (facade.Bays.Count == 0) return null;
    var length = 0L;
    foreach (var bay in facade.Bays)
    {
      if (bay is < MinBayWidth or > MaxBayWidth) return Invariant($"a bay is {bay} cells wide; bays have {MinBayWidth} or {MaxBayWidth}.");
      length += bay;
    }
    return length == facade.Rect.SizeU ? null : Invariant($"its bays add up to {length} cells, but it is {facade.Rect.SizeU} long.");
  }

  #endregion

  #region Object values

  /// <summary>
  /// Whether a boundary type's kind is valid: defined, and <see cref="EnBoundaryKind.None"/> exactly for entry 0
  /// of the table (the reserved "no boundary" entry).
  /// </summary>
  /// <param name="kind">The kind.</param>
  /// <param name="isEntryZero">Whether the boundary type is entry 0.</param>
  /// <returns><see langword="true"/> when the kind is valid.</returns>
  public static bool IsValidBoundaryKind(EnBoundaryKind kind, bool isEntryZero) =>
    EnumBytes.IsDefined(kind) && (kind == EnBoundaryKind.None) == isEntryZero;

  /// <summary>Whether a boundary type's flags are valid: only defined bits, and none at all on entry 0.</summary>
  /// <param name="flags">The flags.</param>
  /// <param name="isEntryZero">Whether the boundary type is entry 0.</param>
  /// <returns><see langword="true"/> when the flags are valid.</returns>
  public static bool IsValidBoundaryFlags(EnBoundaryFlags flags, bool isEntryZero) =>
    EnumBytes.HasOnlyDefinedBits(flags) && (!isEntryZero || flags == EnBoundaryFlags.None);

  /// <summary>
  /// Whether a boundary type's thickness is valid: exactly 0 on entry 0, otherwise finite with
  /// 0 &lt; thickness &lt; 1 (meters).
  /// </summary>
  /// <param name="thickness">Thickness in meters.</param>
  /// <param name="isEntryZero">Whether the boundary type is entry 0.</param>
  /// <returns><see langword="true"/> when the thickness is valid.</returns>
  public static bool IsValidBoundaryThickness(float thickness, bool isEntryZero) =>
    isEntryZero ? thickness == 0f : float.IsFinite(thickness) && thickness > 0f && thickness < 1f;

  /// <summary>
  /// Whether pieces of a source may have hidden sides: not those of features and entities, whose shape isn't their piece's box.
  /// </summary>
  /// <param name="source">Kind of source.</param>
  /// <returns><see langword="true"/> when <see cref="LilPiece.HiddenSides"/> may be set.</returns>
  public static bool AllowsHiddenSides(EnPieceSource source) => source is not (EnPieceSource.Feature or EnPieceSource.Entity);

  /// <summary>
  /// Whether something is near enough to a wall, slab or opening to count as touching it: at most
  /// <see cref="MapTolerances.WallContactDistance"/> away, with <see cref="MapTolerances.PositionEpsilon"/> as slack, so
  /// that a thing exactly at that distance counts wherever it stands, whatever float rounding makes of it.
  /// </summary>
  /// <param name="gap">The distance in meters; below 0 when it reaches in.</param>
  /// <returns><see langword="true"/> when it counts as touching.</returns>
  public static bool IsInWallContact(float gap) => gap <= MapTolerances.WallContactDistance + MapTolerances.PositionEpsilon;

  /// <summary>
  /// Whether an opening's <see cref="LilOpening.Frame"/> is valid: finite, at least 0, and at most the inset on every side, within
  /// <see cref="MapTolerances.PositionEpsilon"/>.
  /// </summary>
  /// <param name="frame">Widths of the frame.</param>
  /// <param name="inset">The opening's inset.</param>
  /// <returns><see langword="true"/> when it is valid.</returns>
  public static bool IsValidFrame(LilInset frame, LilInset inset)
  {
    return Fits(frame.MinU, inset.MinU) && Fits(frame.MinV, inset.MinV) && Fits(frame.MaxU, inset.MaxU) && Fits(frame.MaxV, inset.MaxV);

    static bool Fits(float width, float margin) => width >= 0f && width <= margin + MapTolerances.PositionEpsilon;
  }

  /// <summary>
  /// How far an opening's frame may stand out of its wall's surface, meters (exclusive). Half a wall is thinner than half
  /// a cell, so a frame below this never reaches past the cell beside it.
  /// </summary>
  public const float MaxFrameProtrusion = 0.5f;

  /// <summary>
  /// Whether an opening's <see cref="LilOpening.FrameProtrusion"/> is valid: finite, at least 0 and below
  /// <see cref="MaxFrameProtrusion"/>.
  /// </summary>
  /// <param name="protrusion">The protrusion in meters.</param>
  /// <returns><see langword="true"/> when it is valid.</returns>
  public static bool IsValidFrameProtrusion(float protrusion) => protrusion >= 0f && protrusion < MaxFrameProtrusion;

  /// <summary>
  /// How far a dressing may stand out of its wall's surface, meters (exclusive): as far as a frame, for the same reason.
  /// </summary>
  public const float MaxDressingDepth = MaxFrameProtrusion;

  /// <summary>
  /// Whether the depth of an opening's dressing is valid: finite, at least 0 and below <see cref="MaxDressingDepth"/>; exactly 0
  /// without a dressing.
  /// </summary>
  /// <param name="depth">The depth in meters.</param>
  /// <param name="hasDressing">Whether that side has a dressing.</param>
  /// <returns><see langword="true"/> when it is valid.</returns>
  public static bool IsValidDressingDepth(float depth, bool hasDressing) => hasDressing ? depth >= 0f && depth < MaxDressingDepth : depth == 0f;

  /// <summary>Whether a degeneration, of a map or an area, is valid: finite and at least 0.</summary>
  /// <param name="degeneration">The value.</param>
  /// <returns><see langword="true"/> when it is valid.</returns>
  public static bool IsValidDegeneration(float degeneration) => float.IsFinite(degeneration) && degeneration >= 0f;

  /// <summary>Whether a wear, of a map or an area, is valid: from 0 to 1.</summary>
  /// <param name="wear">The value.</param>
  /// <returns><see langword="true"/> when it is valid.</returns>
  public static bool IsValidWear(float wear) => wear is >= 0f and <= 1f;

  /// <summary>
  /// Whether an entity's <see cref="LilEntity.Variant"/> is valid for its kind: null, or at least 0 on anything but a
  /// <see cref="EnEntityKind.Reserve"/>. Whether its asset has that many looks is not known here.
  /// </summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="variant">The variant.</param>
  /// <returns><see langword="true"/> when it is valid.</returns>
  public static bool IsValidVariant(EnEntityKind kind, int? variant) => variant is null || (variant >= 0 && kind != EnEntityKind.Reserve);

  /// <summary>
  /// Whether an entity type's occupancy is valid: only defined bits, none at all on entry 0, and <see cref="EnOccupancy.Exact"/> only
  /// together with <see cref="EnOccupancy.Body"/> and without <see cref="EnOccupancy.Surface"/>.
  /// </summary>
  /// <param name="occupancy">The occupancy flags.</param>
  /// <param name="isEntryZero">Whether the entity type is entry 0.</param>
  /// <returns><see langword="true"/> when the occupancy is valid.</returns>
  public static bool IsValidOccupancy(EnOccupancy occupancy, bool isEntryZero) =>
    EnumBytes.HasOnlyDefinedBits(occupancy) && (!isEntryZero || occupancy == EnOccupancy.None)
    && ((occupancy & EnOccupancy.Exact) == 0 || occupancy == (EnOccupancy.Exact | EnOccupancy.Body));

  /// <summary>Whether an entity of a kind may have a type's occupancy: only a reservation is <see cref="EnOccupancy.Exact"/>.</summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="occupancy">Occupancy of its type.</param>
  /// <returns><see langword="true"/> when it may.</returns>
  public static bool IsOccupancyFor(EnEntityKind kind, EnOccupancy occupancy) => kind == EnEntityKind.Reserve || (occupancy & EnOccupancy.Exact) == 0;

  /// <summary>
  /// Most cells an entity may cover: as many as a cube of 64 m. Far more than furniture and the space kept clear in a long room need; it
  /// keeps the collision slots of an entity in a broken map from growing until the memory runs out.
  /// </summary>
  public const int MaxFootprintCells = 64 * 64 * 64;

  /// <summary>
  /// Whether an entity type's local box is valid. Entry 0 has a zero box. Other entries have finite corners
  /// within the coordinate limits, <paramref name="min"/> ≤ <paramref name="max"/> on every axis and at least room for the
  /// box in <see cref="MaxFootprintCells"/> cells (turned, an entity may still cover more, see <c>EntityFootprint</c>); with
  /// <see cref="EnOccupancy.Body"/> the box has a positive extent on every axis (a body has volume), while a
  /// <see cref="EnOccupancy.Surface"/> item may be flat (a decal) and a marker may be a point.
  /// </summary>
  /// <param name="min">Minimum corner, meters, relative to the pivot.</param>
  /// <param name="max">Maximum corner, meters, relative to the pivot.</param>
  /// <param name="occupancy">The entity type's occupancy; only its <see cref="EnOccupancy.Body"/> bit is read.</param>
  /// <param name="isEntryZero">Whether the entity type is entry 0.</param>
  /// <returns><see langword="true"/> when the box is valid.</returns>
  public static bool IsValidEntityTypeBox(Vector3 min, Vector3 max, EnOccupancy occupancy, bool isEntryZero)
  {
    if (isEntryZero) return min == Vector3.Zero && max == Vector3.Zero;
    if (!CoordinateLimits.IsPositionInLimits(min) || !CoordinateLimits.IsPositionInLimits(max)) return false;
    var size = max - min;
    if ((double)MathF.Max(size.X, 1) * MathF.Max(size.Y, 1) * MathF.Max(size.Z, 1) > MaxFootprintCells) return false;
    if ((occupancy & EnOccupancy.Body) != 0) return min.X < max.X && min.Y < max.Y && min.Z < max.Z;
    return min.X <= max.X && min.Y <= max.Y && min.Z <= max.Z;
  }

  /// <summary>
  /// Whether an entity type's inner box is valid: zero on entry 0; otherwise finite corners, <paramref name="innerMin"/>
  /// ≤ <paramref name="innerMax"/> on every axis, and within the type's box (within
  /// <see cref="MapTolerances.PositionEpsilon"/>).
  /// </summary>
  /// <param name="boxMin">Minimum corner of the type's box.</param>
  /// <param name="boxMax">Maximum corner of the type's box.</param>
  /// <param name="innerMin">Minimum corner of the inner box.</param>
  /// <param name="innerMax">Maximum corner of the inner box.</param>
  /// <param name="isEntryZero">Whether the entity type is entry 0.</param>
  /// <returns><see langword="true"/> when the inner box is valid.</returns>
  public static bool IsValidInnerBox(Vector3 boxMin, Vector3 boxMax, Vector3 innerMin, Vector3 innerMax, bool isEntryZero)
  {
    if (isEntryZero) return innerMin == Vector3.Zero && innerMax == Vector3.Zero;
    return IsFinite(innerMin) && IsFinite(innerMax)
      && innerMin.X <= innerMax.X && innerMin.Y <= innerMax.Y && innerMin.Z <= innerMax.Z
      && IsWithin(innerMin, boxMin, boxMax) && IsWithin(innerMax, boxMin, boxMax);
  }

  /// <summary>How far a map collision box may reach past the box on each side, meters: a cell, as far as overlaps are searched.</summary>
  public const float MaxMapCollisionReach = 1f;

  /// <summary>
  /// What is wrong with an entity type's map collision boxes, or null. Entry 0 has none; those of another entry have finite
  /// corners, min below max on every axis, and reach at most <see cref="MaxMapCollisionReach"/> past the type's box on each side (within
  /// <see cref="MapTolerances.PositionEpsilon"/>). They may leave parts of that box out.
  /// </summary>
  /// <param name="box">The type's box.</param>
  /// <param name="collisions">The map collision boxes; none is null.</param>
  /// <param name="isEntryZero">Whether the entity type is entry 0.</param>
  /// <returns>The problem, to be put into a sentence, or null.</returns>
  public static string? MapCollisionProblem(LilLocalBox box, IReadOnlyList<LilMapCollision> collisions, bool isEntryZero)
  {
    if (collisions.Count == 0) return null;
    if (isEntryZero) return "entry 0 has none";
    var reach = new Vector3(MaxMapCollisionReach);
    var (low, high) = (box.Min - reach, box.Max + reach);
    foreach (var collision in collisions)
    {
      var (min, max) = (collision.Min, collision.Max);
      if (!IsFinite(min) || !IsFinite(max) || min.X >= max.X || min.Y >= max.Y || min.Z >= max.Z || !IsWithin(min, low, high) || !IsWithin(max, low, high))
        return Invariant($"{collision} must have finite corners, min below max on every axis, and reach at most {MaxMapCollisionReach} m past the box {box}");
    }
    return null;
  }

  /// <summary>Whether an entity type collides by its own box: it lists no map collision boxes, or invalid ones (a broken map).</summary>
  /// <param name="type">The entity type.</param>
  /// <returns>True when its box counts, false when only its list does.</returns>
  public static bool CollidesByItsBox(LilEntityType type) =>
    type.MapCollisions.Count == 0 || MapCollisionProblem(type.Box, type.MapCollisions, isEntryZero: false) is not null;

  /// <summary>The boxes an entity type collides by: its map collision boxes, or its own box as a solid one (<see cref="CollidesByItsBox"/>).</summary>
  /// <param name="type">The entity type.</param>
  /// <returns>The boxes in the local frame, meters; at least one.</returns>
  public static IReadOnlyList<LilMapCollision> MapCollisionsOf(LilEntityType type) =>
    CollidesByItsBox(type) ? [new LilMapCollision(type.Box.Min, type.Box.Max)] : type.MapCollisions;

  /// <summary>
  /// Whether a feature's outer box is valid: finite corners, a positive extent on every axis, within
  /// <c>[0, box size]</c>, and filling the box where the kind needs it: every kind in height (its floors decide it),
  /// stairs and ramps along a cardinal <see cref="LilFeature.Direction"/>, a <see cref="EnFeatureShape.Spiral"/> on
  /// every axis; a wall-mounted ladder's touches its mount's side of the box. Comparisons with the box allow
  /// <see cref="MapTolerances.PositionEpsilon"/>.
  /// </summary>
  /// <param name="feature">The feature, with a defined kind, shape and mount.</param>
  /// <returns><see langword="true"/> when the outer box is valid.</returns>
  public static bool IsValidFeatureOuter(LilFeature feature)
  {
    var (size, min, max) = (DrawnFit.ToVector(feature.Box.Size), feature.OuterMin, feature.OuterMax);
    if (!IsValidInnerBox(Vector3.Zero, size, min, max, isEntryZero: false)) return false;
    if (!(min.X < max.X && min.Y < max.Y && min.Z < max.Z)) return false;
    if (!feature.FillsBox(EnDimension.Z)) return false;
    if (feature.Shape == EnFeatureShape.Spiral) return feature.FillsBox(EnDimension.X) && feature.FillsBox(EnDimension.Y);
    if (feature.Kind.NeedsDirection() && feature.Direction is { } direction && direction.IsCardinal())
      return feature.FillsBox(direction.GetOffset().X != 0 ? EnDimension.X : EnDimension.Y);
    if (feature.Kind != EnFeatureKind.Ladder) return true;
    return feature.Mount switch
    {
      EnMount.XMinus => min.X <= MapTolerances.PositionEpsilon,
      EnMount.XPlus => max.X >= size.X - MapTolerances.PositionEpsilon,
      EnMount.YMinus => min.Y <= MapTolerances.PositionEpsilon,
      EnMount.YPlus => max.Y >= size.Y - MapTolerances.PositionEpsilon,
      _ => true,
    };
  }

  /// <summary>
  /// Whether a feature's outer box spans its whole box along an axis (within <see cref="MapTolerances.PositionEpsilon"/>).
  /// </summary>
  /// <param name="feature">The feature.</param>
  /// <param name="axis">The axis.</param>
  /// <returns><see langword="true"/> when it does.</returns>
  public static bool FillsBox(this LilFeature feature, EnDimension axis)
  {
    var (min, max, size) = axis switch
    {
      EnDimension.X => (feature.OuterMin.X, feature.OuterMax.X, feature.Box.Size.X),
      EnDimension.Y => (feature.OuterMin.Y, feature.OuterMax.Y, feature.Box.Size.Y),
      _ => (feature.OuterMin.Z, feature.OuterMax.Z, feature.Box.Size.Z),
    };
    return min <= MapTolerances.PositionEpsilon && max >= size - MapTolerances.PositionEpsilon;
  }

  /// <summary>
  /// Whether a feature's inner box is valid: finite corners, min ≤ max on every axis, and within its outer box (within
  /// <see cref="MapTolerances.PositionEpsilon"/>).
  /// </summary>
  /// <param name="feature">The feature, with a valid outer box (<see cref="IsValidFeatureOuter"/>).</param>
  /// <returns><see langword="true"/> when the inner box is valid.</returns>
  public static bool IsValidFeatureInner(LilFeature feature) =>
    IsValidInnerBox(feature.OuterMin, feature.OuterMax, feature.InnerMin, feature.InnerMax, isEntryZero: false);

  /// <summary>Whether every component of a vector is finite.</summary>
  private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

  /// <summary>Whether a point lies in a closed box, within the position epsilon.</summary>
  private static bool IsWithin(Vector3 point, Vector3 min, Vector3 max)
  {
    var epsilon = MapTolerances.PositionEpsilon;
    return point.X >= min.X - epsilon && point.Y >= min.Y - epsilon && point.Z >= min.Z - epsilon
      && point.X <= max.X + epsilon && point.Y <= max.Y + epsilon && point.Z <= max.Z + epsilon;
  }

  /// <summary>Whether a rotation is finite and of unit length within <see cref="MapTolerances.RotationEpsilon"/>.</summary>
  /// <param name="rotation">The rotation.</param>
  /// <returns><see langword="true"/> for a finite unit quaternion.</returns>
  public static bool IsUnitRotation(Quaternion rotation)
  {
    var length = rotation.Length();
    return float.IsFinite(length) && Math.Abs(length - 1f) <= MapTolerances.RotationEpsilon;
  }

  /// <summary>
  /// Whether a feature's direction suits its kind: kinds that need one (stairs, ramps) have a cardinal
  /// direction, other kinds have none.
  /// </summary>
  /// <param name="kind">The feature kind; defined.</param>
  /// <param name="direction">The direction; defined when set (the caller checks).</param>
  /// <returns><see langword="true"/> when the direction suits the kind.</returns>
  public static bool IsValidFeatureDirection(EnFeatureKind kind, EnDir? direction) =>
    kind.NeedsDirection() == direction.HasValue && (direction is not { } set || set.IsCardinal());

  /// <summary>Whether an entity's POI link suits its kind: a non-empty POI id is set exactly on POI entities.</summary>
  /// <param name="kind">The entity kind.</param>
  /// <param name="poiId">The POI id, if any.</param>
  /// <returns><see langword="true"/> when the link suits the kind.</returns>
  public static bool IsValidPoiLink(EnEntityKind kind, Guid? poiId) =>
    (kind == EnEntityKind.Poi) == poiId.HasValue && poiId != Guid.Empty;

  #endregion

  /// <summary>The turn about Z (up) that points local +Y in a cardinal direction: identity for north.</summary>
  /// <param name="direction">A cardinal direction.</param>
  /// <returns>The rotation.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is not cardinal.</exception>
  public static Quaternion YawToward(EnDir direction) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, direction switch
  {
    EnDir.N => 0f,
    EnDir.E => -MathF.PI / 2,
    EnDir.S => MathF.PI,
    EnDir.W => MathF.PI / 2,
    _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Not a cardinal direction."),
  });
}
