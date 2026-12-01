using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Api;

/// <summary>Object creation with rules: openings, features and passage links.</summary>
public sealed partial class LevelMapEditor
{
  #region Openings

  /// <summary>
  /// Cut an opening into a rectangle of faces: stamps <c>Opening = Id</c> into every face of the rect,
  /// keeping each face's boundary type and finishes.
  /// </summary>
  /// <remarks>
  /// <para>
  /// The faces must all carry one boundary type with <see cref="EnBoundaryFlags.BlocksMovement"/> (a gate in
  /// a railing is fine, a hole in a curtain means nothing), none may be cut already, the kind must fit the
  /// rect's axis (<see cref="OpeningKinds.FitsAxis"/>), and the rect must lie within the space's bounds
  /// (faces on the max edge count as inside; a space without bounds has room for none).
  /// </para>
  /// <para>
  /// With a passage: a secret passage needs a secret opening; on a bidirectional passage the opening is
  /// passable from both sides; on a one-way <see cref="EnPassageKind.Door"/> or <see cref="EnPassageKind.Vent"/>
  /// passage it is passable from one side only, and every cell on that side lies under the passage's
  /// <c>AreaA</c>; on a one-way <see cref="EnPassageKind.Drop"/> passage it is passable from both sides
  /// (gravity makes the drop one-way). One-way portal passages are judged when the portal is added.
  /// The new id is appended to the passage's <c>OpeningIds</c> and stored as the opening's <c>PassageId</c>.
  /// </para>
  /// </remarks>
  /// <param name="spec">The opening's caller-set fields.</param>
  /// <returns>The new opening's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The space or passage is unknown or removed; the rect is invalid or outside the coordinate limits; the
  /// kind or <c>PassableFrom</c> is undefined; the inset is invalid for the rect; the lock list is null or
  /// holds a null, undefined, empty or repeated condition.
  /// </exception>
  /// <exception cref="InvalidOperationException">A placement or passage rule above is broken.</exception>
  public int AddOpening(LilOpeningSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    var space = GetLiveSpace(spec.SpaceId, nameof(spec));
    if (!spec.Rect.IsWithinLimits) throw new ArgumentException($"Rect {spec.Rect} is invalid or outside the coordinate limits.", nameof(spec));
    if (!EnumBytes<EnOpeningKind>.IsDefined((byte)spec.Kind)) throw new ArgumentException($"Opening kind {spec.Kind} is not defined.", nameof(spec));
    if (!EnumBytes<EnOpeningPass>.IsDefined((byte)spec.PassableFrom)) throw new ArgumentException($"PassableFrom {spec.PassableFrom} is not defined.", nameof(spec));
    if (!spec.Inset.IsValidFor(spec.Rect))
      throw new ArgumentException($"Inset {spec.Inset} has a negative or non-finite margin, or leaves no clear area in {spec.Rect}.", nameof(spec));
    var locks = SortedLocks(spec.Locks, nameof(spec));
    var passage = GetLinkedPassage(spec.PassageId, nameof(spec));

    CheckOpeningPlacement(space, spec);
    if (passage is not null) CheckOpeningForPassage(space, spec, passage);

    // Everything is checked; from here on the call only writes.
    var opening = new LilOpening
    {
      Id = Map.Openings.Count + 1,
      SpaceId = spec.SpaceId,
      Rect = spec.Rect,
      Kind = spec.Kind,
      Inset = spec.Inset,
      PassageId = spec.PassageId,
      Locks = locks,
      Secret = spec.Secret,
      PassableFrom = spec.PassableFrom,
    };
    foreach (var face in spec.Rect.Faces()) space.WriteFace(face, space.GetFace(face) with { Opening = opening.Id });
    Map.Openings.Add(opening);
    passage?.OpeningIds.Add(opening.Id);
    return opening.Id;
  }

  /// <summary>Kind and axis, bounds, and the faces: blocking, one boundary type, none cut.</summary>
  private void CheckOpeningPlacement(LilSpace space, LilOpeningSpec spec)
  {
    var rect = spec.Rect;
    if (!spec.Kind.FitsAxis(rect.Axis))
      throw new InvalidOperationException($"A {spec.Kind} can't lie on {rect.Axis} faces.");
    if (space.Bounds is not { } bounds || !IsRectInBounds(rect, bounds))
      throw new InvalidOperationException($"Rect {rect} lies outside the bounds of space {space.Id} ({space.Bounds?.ToString() ?? "none"}).");

    ushort? boundaryType = null;
    foreach (var face in rect.Faces())
    {
      var value = space.GetFace(face);
      if (value.Opening != 0)
        throw new InvalidOperationException($"Face {face} is already cut by opening {value.Opening}.");
      if ((Map.BoundaryTypes[value.BoundaryType].Flags & EnBoundaryFlags.BlocksMovement) == 0)
        throw new InvalidOperationException($"Face {face} has no movement-blocking boundary to cut.");
      if (boundaryType is { } first && first != value.BoundaryType)
        throw new InvalidOperationException($"The faces of {rect} mix boundary types {first} and {value.BoundaryType}.");
      boundaryType = value.BoundaryType;
    }
  }

  /// <summary>Secrecy and direction rules of an opening realizing a passage.</summary>
  private void CheckOpeningForPassage(LilSpace space, LilOpeningSpec spec, LilPassage passage)
  {
    if (passage.Secret && !spec.Secret)
      throw new InvalidOperationException($"Passage {passage.Id} is secret, so its openings must be secret.");

    var oneWay = passage.Direction == EnPassageDirection.OneWay;
    if (oneWay && passage.Kind == EnPassageKind.Portal) return;
    if (!oneWay || passage.Kind is not (EnPassageKind.Door or EnPassageKind.Vent))
    {
      if (spec.PassableFrom != EnOpeningPass.Both)
        throw new InvalidOperationException($"Openings of passage {passage.Id} ({passage.Direction} {passage.Kind}) are passable from both sides.");
      return;
    }

    if (spec.PassableFrom == EnOpeningPass.Both)
      throw new InvalidOperationException($"Passage {passage.Id} is one-way, so its opening is passable from the AreaA side only.");
    var side = spec.PassableFrom == EnOpeningPass.FromSideA ? EnFaceSide.A : EnFaceSide.B;
    var underA = true;
    space.ForEachOwner(spec.Rect.GetCells(side), (_, owner) => underA &= AreaTree.IsUnder(Map, owner, passage.AreaA));
    if (!underA)
      throw new InvalidOperationException($"PassableFrom {spec.PassableFrom}: the cells on that side of {spec.Rect} are not all under area {passage.AreaA} (AreaA of one-way passage {passage.Id}).");
  }

  /// <summary>Whether a rect lies within a box: its plane in [min, max] (max-edge faces count), its U and V ranges inside.</summary>
  private static bool IsRectInBounds(LilFaceRect rect, LilBox bounds)
  {
    var (minPlane, minU, minV) = FaceAddressing.FromPoint(rect.Axis, bounds.Min);
    var (maxPlane, maxU, maxV) = FaceAddressing.FromPoint(rect.Axis, bounds.Max);
    return rect.Plane >= minPlane && rect.Plane <= maxPlane
      && rect.MinU >= minU && rect.MaxU <= maxU
      && rect.MinV >= minV && rect.MaxV <= maxV;
  }

  /// <summary>Copy locks sorted by type, then POI, rejecting a null list, null, undefined or empty conditions and repeats.</summary>
  private static List<LilCondition> SortedLocks(IReadOnlyList<LilCondition>? locks, string paramName)
  {
    if (locks is null) throw new ArgumentException("The lock list must not be null.", paramName);
    var sorted = new List<LilCondition>(locks.Count);
    foreach (var condition in locks)
    {
      if (condition is null) throw new ArgumentException("Locks must not be null.", paramName);
      if (!EnumBytes<EnConditionType>.IsDefined((byte)condition.Type)) throw new ArgumentException($"Condition type {condition.Type} is not defined.", paramName);
      if (condition.RequiresPoi == Guid.Empty) throw new ArgumentException("A lock's RequiresPoi must not be empty.", paramName);
      sorted.Add(new LilCondition { Type = condition.Type, RequiresPoi = condition.RequiresPoi });
    }

    sorted.Sort((left, right) => left.Type != right.Type ? left.Type.CompareTo(right.Type) : left.RequiresPoi.CompareTo(right.RequiresPoi));
    for (var index = 1; index < sorted.Count; index++)
    {
      if (sorted[index] == sorted[index - 1])
        throw new ArgumentException($"Lock {sorted[index].Type} on {sorted[index].RequiresPoi} is repeated.", paramName);
    }
    return sorted;
  }

  #endregion

  #region Features

  /// <summary>
  /// Place a feature: writes a feature cell into every cell of the box (space bounds grow) and clears every
  /// face between two cells of the box to the default (no boundary, no finishes).
  /// </summary>
  /// <remarks>
  /// <para>
  /// Every cell of the box must be <see cref="EnCellFill.Empty"/> (carve first; a feature never replaces a
  /// solid or another feature), and no face inside the box may carry an opening (an opening is never cut
  /// silently).
  /// </para>
  /// <para>
  /// A mounted ladder or rope needs support, by the same rule as wall and ceiling mounts of entities: a
  /// boundary type with <see cref="EnBoundaryFlags.Mountable"/> on the named face, or a solid cell behind it.
  /// A ladder needs it at every cell of the box on the mounted side; a rope at every cell of the box's top
  /// layer. Openings are not considered.
  /// </para>
  /// <para>With a passage, the new id is appended to the passage's <c>FeatureIds</c>.</para>
  /// </remarks>
  /// <param name="spec">The feature's caller-set fields.</param>
  /// <returns>The new feature's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The space or passage is unknown or removed; the box is invalid or outside the coordinate limits; the
  /// kind or mount is undefined or the mount not allowed for the kind (<see cref="FeatureKinds.AllowsMount"/>);
  /// a direction is missing on stairs or ramps, set on another kind, undefined or not cardinal.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// A cell of the box is not empty; an opening has faces inside the box; a mounted ladder or rope has no support.
  /// </exception>
  public int AddFeature(LilFeatureSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    var space = GetLiveSpace(spec.SpaceId, nameof(spec));
    CheckFeatureInput(spec);
    var passage = GetLinkedPassage(spec.PassageId, nameof(spec));
    var innerRects = InnerRects(spec.Box);
    CheckFeatureState(space, spec, innerRects);

    // Everything is checked; from here on the call only writes.
    var feature = new LilFeature
    {
      Id = Map.Features.Count + 1,
      SpaceId = spec.SpaceId,
      Kind = spec.Kind,
      Box = spec.Box,
      Direction = spec.Direction,
      Mount = spec.Mount,
    };
    var cellValue = LilCell.OfFeature(feature.Id);
    ForEachCellIn(spec.Box, cell => WriteCellTracked(space, cell, LilCell.Empty, cellValue));
    foreach (var rect in innerRects) space.FillFaces(rect, default);
    Map.Features.Add(feature);
    passage?.FeatureIds.Add(feature.Id);
    return feature.Id;
  }

  /// <summary>Checks of a feature spec that need nothing from the map.</summary>
  private static void CheckFeatureInput(LilFeatureSpec spec)
  {
    const string param = nameof(spec);
    CheckBox(spec.Box, param);
    if (!EnumBytes<EnFeatureKind>.IsDefined((byte)spec.Kind)) throw new ArgumentException($"Feature kind {spec.Kind} is not defined.", param);
    if (!EnumBytes<EnMount>.IsDefined((byte)spec.Mount)) throw new ArgumentException($"Mount {spec.Mount} is not defined.", param);
    if (spec.Kind.NeedsDirection() != spec.Direction.HasValue)
      throw new ArgumentException($"A {spec.Kind} {(spec.Kind.NeedsDirection() ? "needs a" : "takes no")} direction.", param);
    if (spec.Direction is { } direction && (!EnumBytes<EnDir>.IsDefined((byte)direction) || !direction.IsCardinal()))
      throw new ArgumentException($"Direction {direction} is not a cardinal direction.", param);
    if (!spec.Kind.AllowsMount(spec.Mount))
      throw new ArgumentException($"A {spec.Kind} can't have mount {spec.Mount}.", param);
  }

  /// <summary>Empty cells, no opening inside the box, support of a mounted ladder or rope.</summary>
  private void CheckFeatureState(LilSpace space, LilFeatureSpec spec, List<LilFaceRect> innerRects)
  {
    ForEachCellIn(spec.Box, cell =>
    {
      var fill = space.GetCell(cell).Fill;
      if (fill != EnCellFill.Empty)
        throw new InvalidOperationException($"Cell {cell} is {fill}; a feature needs empty cells (carve first).");
    });
    foreach (var rect in innerRects)
    {
      foreach (var face in rect.Faces())
      {
        var opening = space.GetFace(face).Opening;
        if (opening != 0) throw new InvalidOperationException($"Opening {opening} has face {face} inside the feature's box.");
      }
    }

    if (spec.Mount == EnMount.None) return;
    ForEachCellIn(MountedLayer(spec.Box, spec.Mount), cell =>
    {
      if (!HasSupport(space, cell, spec.Mount))
        throw new InvalidOperationException($"The {spec.Kind} has no support at mount {spec.Mount} of cell {cell}.");
    });
  }

  /// <summary>The faces between two cells of a box, one rect per inner plane (none along an axis of size 1).</summary>
  private static List<LilFaceRect> InnerRects(LilBox box)
  {
    var rects = new List<LilFaceRect>();
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      var (plane, minU, minV) = FaceAddressing.FromPoint(axis, box.Min);
      var (depth, sizeU, sizeV) = FaceAddressing.FromPoint(axis, box.Size);
      for (var offset = 1; offset < depth; offset++) rects.Add(new LilFaceRect(axis, plane + offset, minU, minV, sizeU, sizeV));
    }
    return rects;
  }

  /// <summary>The one-cell layer of a box next to the face a mount names (e.g. the top layer for <see cref="EnMount.Ceiling"/>).</summary>
  private static LilBox MountedLayer(LilBox box, EnMount mount)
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

  #endregion

  #region Passage links

  /// <summary>The live passage a new element links to, or <see langword="null"/> for id 0.</summary>
  /// <exception cref="ArgumentException">No such passage, or it is removed.</exception>
  private LilPassage? GetLinkedPassage(int id, string paramName)
  {
    if (id == 0) return null;
    if (id < 0 || id > Map.Passages.Count) throw new ArgumentException($"Passage {id} does not exist.", paramName);
    var passage = Map.Passages[id - 1];
    if (passage.Removed) throw new ArgumentException($"Passage {id} is removed.", paramName);
    return passage;
  }

  #endregion
}
