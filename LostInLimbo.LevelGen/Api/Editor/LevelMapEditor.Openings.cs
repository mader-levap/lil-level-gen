using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Openings: creation with rules, and removal.</summary>
public sealed partial class LevelMapEditor
{
  #region Add openings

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
  /// passable from both sides; on a one-way <see cref="EnPassageKind.Door"/>, <see cref="EnPassageKind.Vent"/>
  /// or <see cref="EnPassageKind.Drop"/> passage it is passable from one side only, and every cell on that side
  /// lies under the passage's <c>AreaA</c>. One-way portal passages are judged when the portal is added.
  /// On a passage already <see cref="EnPassageState.Realized"/>, the opening must fit the passage's kind (see
  /// <see cref="MarkPassageRealized"/>); a planned passage takes any.
  /// The new id is appended to the passage's <c>OpeningIds</c> and stored as the opening's <c>PassageId</c>. An opening nobody
  /// can pass (<see cref="EnOpeningPass.None"/>) belongs to no passage.
  /// </para>
  /// </remarks>
  /// <param name="spec">The opening's caller-set fields.</param>
  /// <returns>The new opening's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The space or passage is unknown or removed; the rect is invalid or outside the coordinate limits; the
  /// kind or <c>PassableFrom</c> is undefined; the inset is invalid for the rect; the frame is not
  /// finite, negative or wider than the inset; the frame protrusion is not finite, negative or 0.5 m or more; the lock
  /// list is null or holds a null, undefined, empty or repeated condition;
  /// the front side is undefined; an asset key has broken Unicode; a secret opening has a dressing; a dressing's depth is not
  /// finite, negative or 0.5 m or more, or set without a dressing; an arch is locked, secret or not passable from both sides; an
  /// opening nobody can pass has locks.
  /// </exception>
  /// <exception cref="InvalidOperationException">A placement or passage rule above is broken.</exception>
  public int AddOpening(LilOpeningSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    var space = GetLiveSpace(spec.SpaceId, nameof(spec));
    CheckRect(spec.Rect, nameof(spec));
    CheckDefined(spec.Kind, "Opening kind", nameof(spec));
    CheckDefined(spec.PassableFrom, "PassableFrom", nameof(spec));
    if (!spec.Inset.IsValidFor(spec.Rect))
      throw new ArgumentException(Invariant($"Inset {spec.Inset} has a negative or non-finite margin, or leaves no clear area in {spec.Rect}."), nameof(spec));
    if (!MapRules.IsValidFrame(spec.Frame, spec.Inset))
      throw new ArgumentException(Invariant($"Frame {spec.Frame} must be finite, at least 0 and at most the inset {spec.Inset} on every side."), nameof(spec));
    if (!MapRules.IsValidFrameProtrusion(spec.FrameProtrusion))
      throw new ArgumentException(
        Invariant($"FrameProtrusion {spec.FrameProtrusion} must be finite, at least 0 and below {MapRules.MaxFrameProtrusion} m."), nameof(spec));
    var locks = SortedLocks(spec.Locks, nameof(spec));
    if (MapRules.FindPassProblem(spec.Kind, spec.PassableFrom, locks.Count > 0, spec.Secret) is { } passProblem)
      throw new ArgumentException(passProblem, nameof(spec));
    CheckDefined(spec.Front, "Front", nameof(spec));
    CheckText(spec.Asset, "Asset", nameof(spec));
    CheckText(spec.DressingFront, "DressingFront", nameof(spec));
    CheckText(spec.DressingBack, "DressingBack", nameof(spec));
    if (spec.Secret && !(string.IsNullOrEmpty(spec.DressingFront) && string.IsNullOrEmpty(spec.DressingBack)))
      throw new ArgumentException("A secret opening can't have a dressing; its disguise is the opening asset.", nameof(spec));
    CheckDressingDepth(spec.DressingFront, spec.DressingFrontDepth, "DressingFrontDepth", nameof(spec));
    CheckDressingDepth(spec.DressingBack, spec.DressingBackDepth, "DressingBackDepth", nameof(spec));
    var passage = GetLinkedPassage(spec.PassageId, nameof(spec));

    CheckOpeningPlacement(space, spec);

    var opening = new LilOpening
    {
      Id = Map.Openings.Count + 1,
      SpaceId = spec.SpaceId,
      Rect = spec.Rect,
      Kind = spec.Kind,
      Inset = spec.Inset,
      Frame = spec.Frame,
      FrameProtrusion = spec.FrameProtrusion,
      PassageId = spec.PassageId,
      Locks = locks,
      Secret = spec.Secret,
      PassableFrom = spec.PassableFrom,
      Front = spec.Front,
      Mirrored = spec.Mirrored,
      DressingFrontDepth = spec.DressingFrontDepth,
      DressingBackDepth = spec.DressingBackDepth,
    };
    if (passage is not null) CheckOpeningForPassage(space, opening, passage);

    // Everything is checked; from here on the call only writes.
    opening.Asset = InternOptional(spec.Asset);
    opening.DressingFront = InternOptional(spec.DressingFront);
    opening.DressingBack = InternOptional(spec.DressingBack);
    StampOpening(space, spec.Rect, opening.Id);
    TouchFaces(space, spec.Rect);
    Map.Openings.Add(opening);
    passage?.OpeningIds.Add(opening.Id);
    return opening.Id;
  }

  /// <summary>Reject a dressing's depth outside its range, or one without a dressing.</summary>
  private static void CheckDressingDepth(string? dressing, float depth, string what, string paramName)
  {
    if (!MapRules.IsValidDressingDepth(depth, hasDressing: !string.IsNullOrEmpty(dressing)))
      throw new ArgumentException(
        Invariant($"{what} {depth} must be finite, at least 0 and below {MapRules.MaxDressingDepth} m, and 0 without a dressing."), paramName);
  }

  /// <summary>Kind and axis, bounds, and the faces: blocking, one boundary type, none cut.</summary>
  private void CheckOpeningPlacement(LilSpace space, LilOpeningSpec spec)
  {
    var rect = spec.Rect;
    if (!spec.Kind.FitsAxis(rect.Axis))
      throw new InvalidOperationException($"A {spec.Kind} can't lie on {rect.Axis} faces.");
    if (space.Bounds is not { } bounds || !MapRules.IsRectInBounds(rect, bounds))
      throw new InvalidOperationException(Invariant($"Rect {rect} lies outside the bounds of space {space.Id} ({space.Bounds?.ToString() ?? "none"})."));

    ushort? boundaryType = null;
    foreach (var face in rect.Faces())
    {
      var value = space.GetFace(face);
      if (value.Opening != 0)
        throw new InvalidOperationException(Invariant($"Face {face} is already cut by opening {value.Opening}."));
      if ((Map.BoundaryTypes[value.BoundaryType].Flags & EnBoundaryFlags.BlocksMovement) == 0)
        throw new InvalidOperationException(Invariant($"Face {face} has no movement-blocking boundary to cut."));
      if (boundaryType is { } first && first != value.BoundaryType)
        throw new InvalidOperationException(Invariant($"The faces of {rect} mix boundary types {first} and {value.BoundaryType}."));
      boundaryType = value.BoundaryType;
    }
  }

  /// <summary>Secrecy and direction rules of an opening realizing a passage, and its fit to the kind of a realized one.</summary>
  private void CheckOpeningForPassage(LilSpace space, LilOpening opening, LilPassage passage)
  {
    if (passage.Secret && !opening.Secret)
      throw new InvalidOperationException(Invariant($"Passage {passage.Id} is secret, so its openings must be secret."));

    if (MapRules.FindOpeningSideProblem(Map, space, opening.Rect, opening.PassableFrom, passage) is { } problem)
      throw new InvalidOperationException(problem);

    if (passage.State == EnPassageState.Realized && PassageRealization.FindOpeningProblem(Map, passage, opening) is { } misfit)
      throw new InvalidOperationException(DescribeMisfit(passage, misfit));
  }

  /// <summary>Set <c>Opening</c> on every face of a rect (0 clears it), keeping boundary types and finishes.</summary>
  private static void StampOpening(LilSpace space, LilFaceRect rect, int openingId)
  {
    foreach (var face in rect.Faces()) space.WriteFace(face, space.GetFace(face) with { Opening = openingId });
  }

  /// <summary>Copy locks sorted by type, then POI, rejecting a null list, null, undefined or empty conditions and repeats.</summary>
  private static List<LilCondition> SortedLocks(IReadOnlyList<LilCondition>? locks, string paramName)
  {
    if (locks is null) throw new ArgumentException("The lock list must not be null.", paramName);
    var sorted = new List<LilCondition>(locks.Count);
    foreach (var condition in locks)
    {
      if (condition is null) throw new ArgumentException("Locks must not be null.", paramName);
      CheckDefined(condition.Type, "Condition type", paramName);
      if (condition.RequiresPoi == Guid.Empty) throw new ArgumentException("A lock's RequiresPoi must not be empty.", paramName);
      sorted.Add(new LilCondition { Type = condition.Type, RequiresPoi = condition.RequiresPoi });
    }

    sorted.Sort(MapRules.CompareLocks);
    for (var index = 1; index < sorted.Count; index++)
    {
      if (sorted[index] == sorted[index - 1])
        throw new ArgumentException($"Lock {sorted[index].Type} on {sorted[index].RequiresPoi} is repeated.", paramName);
    }
    return sorted;
  }

  #endregion

  #region Del openings

  /// <summary>
  /// Remove an opening together with every object connected to it through <see cref="EnObjectLinkKind.Bound"/> links
  /// (see <see cref="RemoveBoundGroup"/>). Each removed opening: clears <c>Opening</c> on the faces of its rect
  /// (boundary types and finishes stay, so the wall closes up), drops it from its passage and deletes the pieces
  /// sourced from it. A passage that loses an element goes back to <see cref="EnPassageState.Planned"/>. Openings it was
  /// only <see cref="EnObjectLinkKind.Joined"/> to stay.
  /// </summary>
  /// <param name="id">Id of a live opening.</param>
  /// <returns>The removed objects, sorted by kind, then id; always contains the opening.</returns>
  /// <exception cref="ArgumentException">No such opening, or it is removed.</exception>
  /// <exception cref="InvalidOperationException">
  /// A live portal end lies on the faces (either side) of this or a bound opening; remove the portal first. Nothing changed.
  /// </exception>
  public IReadOnlyList<LilMapObjectRef> RemoveOpening(int id)
  {
    GetLive(Map.Openings, id, "Opening", nameof(id));
    return RemoveBoundGroup(LilMapObjectRef.Opening(id));
  }

  /// <summary>Reject removing an opening a live portal end lies in (either side of any of its faces).</summary>
  /// <exception cref="InvalidOperationException">A portal end lies in it.</exception>
  private void CheckOpeningRemovable(LilOpening opening)
  {
    foreach (var face in opening.Rect.Faces())
    {
      foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B })
      {
        if (PortalIndex.TryGetValue(new LilFaceSideRef(opening.SpaceId, face, side), out var end))
          throw new InvalidOperationException(Invariant($"Portal {end.PortalId} ({end.End}) lies in opening {opening.Id}; remove the portal first."));
      }
    }
  }

  /// <summary>Remove one live, checked opening (<see cref="CheckOpeningRemovable"/>); links are left to the caller.</summary>
  private void RemoveSingleOpening(LilOpening opening)
  {
    var id = opening.Id;
    var space = Map.Spaces[opening.SpaceId - 1];
    StampOpening(space, opening.Rect, 0);
    TouchFaces(space, opening.Rect);
    if (opening.PassageId != 0) DropFromPassage(Map.Passages[opening.PassageId - 1], passage => passage.OpeningIds, id);
    DeletePieces(EnPieceSource.Opening, id);
    opening.Removed = true;
  }

  #endregion
}
