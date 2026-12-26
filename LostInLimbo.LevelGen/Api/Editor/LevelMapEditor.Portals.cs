using System;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Portals: creation with rules and removal, and marking passages realized.</summary>
public sealed partial class LevelMapEditor
{
  #region Add portals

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
    CheckDefined(spec.Turn, "Turn", nameof(spec));
    CheckDefined(spec.Direction, "Direction", nameof(spec));
    if (!MapRules.PortalSizesMatch(spec.From.Rect, spec.To.Rect, spec.Turn))
      throw new ArgumentException(
        Invariant($"End sizes {spec.From.Rect.SizeU}×{spec.From.Rect.SizeV} and {spec.To.Rect.SizeU}×{spec.To.Rect.SizeV} don't match under {spec.Turn}."),
        nameof(spec));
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
    TouchFaces(fromSpace, spec.From.Rect);
    TouchFaces(toSpace, spec.To.Rect);
    return portal.Id;
  }

  /// <summary>Input checks of one end; returns its live space.</summary>
  private LilSpace CheckPortalEndInput(LilPortalEnd end, string name)
  {
    var space = GetLiveSpace(end.SpaceId, "spec");
    CheckRect(end.Rect, "spec", $"{name}: rect");
    CheckDefined(end.Side, $"{name}: side", "spec");
    return space;
  }

  /// <summary>State checks of one end: passable faces, cells on its side, face sides free.</summary>
  private void CheckPortalEnd(LilSpace space, LilPortalEnd end, string name)
  {
    if (MapRules.FindPortalEndBlock(Map, space, end) is { } block)
      throw new InvalidOperationException($"{name}: {block}");
    foreach (var key in end.FaceSides())
    {
      if (PortalIndex.TryGetValue(key, out var used))
        throw new InvalidOperationException(Invariant($"{name}: face {key.Face} side {end.Side} is already used by portal {used.PortalId} ({used.End})."));
    }
    if (MapRules.FindPortalEndCellProblem(space, end) is { } cellProblem)
      throw new InvalidOperationException($"{name}: {cellProblem.Problem}");
  }

  /// <summary>Direction agreement with the passage, and the area sides of a one-way passage.</summary>
  private void CheckPortalForPassage(LilPortalSpec spec, LilPassage passage, LilSpace fromSpace, LilSpace toSpace)
  {
    if (spec.Direction != passage.Direction)
      throw new InvalidOperationException(Invariant($"The portal is {spec.Direction} but passage {passage.Id} is {passage.Direction}."));
    if (passage.Direction != EnPassageDirection.OneWay) return;
    if (!MapRules.AreAllCellsUnder(Map, fromSpace, spec.From.Rect.GetCells(spec.From.Side), passage.AreaA))
      throw new InvalidOperationException(Invariant($"From's side is not all under area {passage.AreaA} (AreaA of one-way passage {passage.Id})."));
    if (!MapRules.AreAllCellsUnder(Map, toSpace, spec.To.Rect.GetCells(spec.To.Side), passage.AreaB))
      throw new InvalidOperationException(Invariant($"To's side is not all under area {passage.AreaB} (AreaB of one-way passage {passage.Id})."));
  }

  /// <summary>Add every face side of an end to the portal index.</summary>
  private void IndexPortalEnd(LilPortalEnd end, LilPortalEndRef value)
  {
    foreach (var key in end.FaceSides()) PortalIndex.Add(key, value);
  }

  #endregion

  #region Del portals

  /// <summary>
  /// Remove a portal: removes its ends from the portal index and drops it from the passage listing it. A
  /// passage that loses an element goes back to <see cref="EnPassageState.Planned"/>.
  /// </summary>
  /// <param name="id">Id of a live portal.</param>
  /// <exception cref="ArgumentException">No such portal, or it is removed.</exception>
  public void RemovePortal(int id)
  {
    var portal = GetLive(Map.Portals, id, "Portal", nameof(id));
    UnindexPortalEnd(portal.From, id);
    UnindexPortalEnd(portal.To, id);
    UnlinkFromListingPassage(passage => passage.PortalIds, id);
    TouchFaces(Map.Spaces[portal.From.SpaceId - 1], portal.From.Rect);
    TouchFaces(Map.Spaces[portal.To.SpaceId - 1], portal.To.Rect);
    portal.Removed = true;
  }

  /// <summary>Remove the face sides of an end from the portal index, where they map to this portal.</summary>
  private void UnindexPortalEnd(LilPortalEnd end, int portalId)
  {
    if (!end.Rect.IsWithinLimits) return;
    foreach (var key in end.FaceSides())
    {
      if (PortalIndex.TryGetValue(key, out var value) && value.PortalId == portalId) PortalIndex.Remove(key);
    }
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
    var passage = GetLive(Map.Passages, id, "Passage", nameof(id));
    var problem = PassageRealization.FindProblem(Map, passage);
    if (problem is not null)
      throw new InvalidOperationException(Invariant($"Passage {id} ({passage.Kind}) is not realized: {problem}"));
    passage.State = EnPassageState.Realized;
  }

  /// <summary>Message refusing an element that doesn't fit the kind of a realized passage.</summary>
  private static string DescribeMisfit(LilPassage passage, string problem) =>
    Invariant($"Passage {passage.Id} ({passage.Kind}) is Realized and the new element doesn't fit it: {problem}");

  #endregion
}
