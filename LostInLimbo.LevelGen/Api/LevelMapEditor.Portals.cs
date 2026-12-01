using System;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Api;

/// <summary>Object creation with rules: portals, and marking passages realized.</summary>
public sealed partial class LevelMapEditor
{
  #region Portals

  /// <summary>
  /// Link two face rectangles by a portal and add both ends to the portal index. The transform between
  /// the ends is <see cref="LevelMapQueries.GetPortalTransform"/>.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Each end's faces let the player through from its side: either none has a movement-blocking boundary
  /// (a portal in open air), or every face carries one opening whose rect equals the end's rect, whose kind
  /// passes movement and whose <c>PassableFrom</c> is <c>Both</c> or that side (the opening carries locks,
  /// secrecy and direction). The cells on each end's side are not solid and are owned; the cells behind may
  /// be anything. No face side of an end is already used by a live portal end, and the two ends don't share one.
  /// </para>
  /// <para>
  /// With a passage, the portal's direction equals the passage's, and for a one-way passage the cells on
  /// <c>From</c>'s side lie under <c>AreaA</c> and those on <c>To</c>'s side under <c>AreaB</c>. The new id
  /// is appended to the passage's <c>PortalIds</c>.
  /// </para>
  /// </remarks>
  /// <param name="spec">The portal's caller-set fields.</param>
  /// <returns>The new portal's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// A space or the passage is unknown or removed; a rect is invalid or outside the coordinate limits; a
  /// side, the turn or the direction is undefined; the sizes don't match under the turn (U and V swapped for
  /// <c>R90</c> and <c>R270</c>).
  /// </exception>
  /// <exception cref="InvalidOperationException">An end or passage rule above is broken.</exception>
  public int AddPortal(LilPortalSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    var fromSpace = CheckPortalEndInput(spec.From, "From");
    var toSpace = CheckPortalEndInput(spec.To, "To");
    if (!EnumBytes<EnQuarterTurn>.IsDefined((byte)spec.Turn)) throw new ArgumentException($"Turn {spec.Turn} is not defined.", nameof(spec));
    if (!EnumBytes<EnPassageDirection>.IsDefined((byte)spec.Direction)) throw new ArgumentException($"Direction {spec.Direction} is not defined.", nameof(spec));
    var swapped = spec.Turn is EnQuarterTurn.R90 or EnQuarterTurn.R270;
    var (toU, toV) = swapped ? (spec.To.Rect.SizeV, spec.To.Rect.SizeU) : (spec.To.Rect.SizeU, spec.To.Rect.SizeV);
    if (spec.From.Rect.SizeU != toU || spec.From.Rect.SizeV != toV)
      throw new ArgumentException($"End sizes {spec.From.Rect.SizeU}×{spec.From.Rect.SizeV} and {spec.To.Rect.SizeU}×{spec.To.Rect.SizeV} don't match under {spec.Turn}.", nameof(spec));
    var passage = GetLinkedPassage(spec.PassageId, nameof(spec));

    CheckPortalEnd(fromSpace, spec.From, "From");
    CheckPortalEnd(toSpace, spec.To, "To");
    if (spec.From.SpaceId == spec.To.SpaceId && spec.From.Side == spec.To.Side && spec.From.Rect.Intersects(spec.To.Rect))
      throw new InvalidOperationException("The two ends share a face on the same side.");
    if (passage is not null) CheckPortalForPassage(spec, passage, fromSpace, toSpace);

    // Everything is checked; from here on the call only writes.
    var portal = new LilPortal { Id = Map.Portals.Count + 1, From = spec.From, To = spec.To, Turn = spec.Turn, Direction = spec.Direction };
    Map.Portals.Add(portal);
    IndexPortalEnd(spec.From, new LilPortalEndRef(portal.Id, EnPortalEnd.From));
    IndexPortalEnd(spec.To, new LilPortalEndRef(portal.Id, EnPortalEnd.To));
    passage?.PortalIds.Add(portal.Id);
    return portal.Id;
  }

  /// <summary>Input checks of one end; returns its live space.</summary>
  private LilSpace CheckPortalEndInput(LilPortalEnd end, string name)
  {
    var space = GetLiveSpace(end.SpaceId, "spec");
    if (!end.Rect.IsWithinLimits) throw new ArgumentException($"{name}: rect {end.Rect} is invalid or outside the coordinate limits.", "spec");
    if (!EnumBytes<EnFaceSide>.IsDefined((byte)end.Side)) throw new ArgumentException($"{name}: side {end.Side} is not defined.", "spec");
    return space;
  }

  /// <summary>State checks of one end: passable faces, cells on its side, face sides free.</summary>
  private void CheckPortalEnd(LilSpace space, LilPortalEnd end, string name)
  {
    var openingId = space.GetFace(end.Rect.GetFace(end.Rect.MinU, end.Rect.MinV)).Opening;
    foreach (var face in end.Rect.Faces())
    {
      var value = space.GetFace(face);
      if (value.Opening != openingId)
        throw new InvalidOperationException($"{name}: the faces of {end.Rect} are not covered by one opening (face {face}).");
      if (openingId == 0 && (Map.BoundaryTypes[value.BoundaryType].Flags & EnBoundaryFlags.BlocksMovement) != 0)
        throw new InvalidOperationException($"{name}: face {face} blocks movement and carries no opening.");
      if (PortalIndex.TryGetValue(new LilFaceSideRef(end.SpaceId, face, end.Side), out var used))
        throw new InvalidOperationException($"{name}: face {face} side {end.Side} is already used by portal {used.PortalId} ({used.End}).");
    }

    if (openingId != 0)
    {
      var opening = Map.Openings[openingId - 1];
      if (opening.Rect != end.Rect)
        throw new InvalidOperationException($"{name}: opening {openingId} has rect {opening.Rect}, not the end's rect {end.Rect}.");
      if (!opening.Kind.GetPasses().Movement)
        throw new InvalidOperationException($"{name}: opening {openingId} is a {opening.Kind}, which doesn't pass movement.");
      var side = end.Side == EnFaceSide.A ? EnOpeningPass.FromSideA : EnOpeningPass.FromSideB;
      if (opening.PassableFrom != EnOpeningPass.Both && opening.PassableFrom != side)
        throw new InvalidOperationException($"{name}: opening {openingId} is not passable from side {end.Side}.");
    }

    space.ForEachCell(end.Rect.GetCells(end.Side), (cell, value) =>
    {
      if (value.Fill == EnCellFill.Solid) throw new InvalidOperationException($"{name}: cell {cell} on the end's side is solid.");
      if (space.GetOwner(cell) == 0) throw new InvalidOperationException($"{name}: cell {cell} on the end's side is not owned.");
    });
  }

  /// <summary>Direction agreement with the passage, and the area sides of a one-way passage.</summary>
  private void CheckPortalForPassage(LilPortalSpec spec, LilPassage passage, LilSpace fromSpace, LilSpace toSpace)
  {
    if (spec.Direction != passage.Direction)
      throw new InvalidOperationException($"The portal is {spec.Direction} but passage {passage.Id} is {passage.Direction}.");
    if (passage.Direction != EnPassageDirection.OneWay) return;
    if (!AllCellsUnder(fromSpace, spec.From, passage.AreaA))
      throw new InvalidOperationException($"From's side is not all under area {passage.AreaA} (AreaA of one-way passage {passage.Id}).");
    if (!AllCellsUnder(toSpace, spec.To, passage.AreaB))
      throw new InvalidOperationException($"To's side is not all under area {passage.AreaB} (AreaB of one-way passage {passage.Id}).");
  }

  /// <summary>Whether every cell on an end's side lies under an area.</summary>
  private bool AllCellsUnder(LilSpace space, LilPortalEnd end, int areaId)
  {
    var all = true;
    space.ForEachOwner(end.Rect.GetCells(end.Side), (_, owner) => all &= AreaTree.IsUnder(Map, owner, areaId));
    return all;
  }

  /// <summary>Add every face side of an end to the portal index.</summary>
  private void IndexPortalEnd(LilPortalEnd end, LilPortalEndRef value)
  {
    foreach (var face in end.Rect.Faces()) PortalIndex.Add(new LilFaceSideRef(end.SpaceId, face, end.Side), value);
  }

  #endregion

  #region Realization

  /// <summary>
  /// Mark a passage realized once its linked elements realize its kind. Strict: at least one required
  /// element, and every linked element of the type the realization table names fits the kind (e.g. a
  /// <c>Door</c> passage's openings are all doorways, arches or holes on walls). Calling it on a realized
  /// passage checks again.
  /// </summary>
  /// <param name="id">Id of a live passage.</param>
  /// <exception cref="ArgumentException">No such passage, or it is removed.</exception>
  /// <exception cref="InvalidOperationException">The elements don't realize the kind; the message names why.</exception>
  public void MarkPassageRealized(int id)
  {
    var passage = GetLinkedPassage(id, nameof(id)) ?? throw new ArgumentException("Passage 0 does not exist.", nameof(id));
    var problem = PassageRealization.FindProblem(Map, passage);
    if (problem is not null)
      throw new InvalidOperationException($"Passage {id} ({passage.Kind}) is not realized: {problem}");
    passage.State = EnPassageState.Realized;
  }

  #endregion
}
