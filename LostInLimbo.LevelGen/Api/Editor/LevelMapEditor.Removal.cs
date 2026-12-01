using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>
/// Removal: each method first clears every live reference to the object, then sets <c>Removed</c>. The
/// object stays in its list as a tombstone, so ids are never reused; pieces sourced from it are deleted.
/// </summary>
public sealed partial class LevelMapEditor
{
  #region Openings

  /// <summary>
  /// Remove an opening: clears <c>Opening</c> on the faces of its rect (boundary types and finishes stay, so
  /// the wall closes up), drops it from its passage and deletes the pieces sourced from it. A passage that
  /// loses an element goes back to <see cref="EnPassageState.Planned"/>.
  /// </summary>
  /// <param name="id">Id of a live opening.</param>
  /// <exception cref="ArgumentException">No such opening, or it is removed.</exception>
  /// <exception cref="InvalidOperationException">A live portal end lies on its faces (either side); remove the portal first.</exception>
  public void RemoveOpening(int id)
  {
    var opening = GetLive(Map.Openings, id, "Opening", nameof(id));
    foreach (var face in opening.Rect.Faces())
    {
      foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B })
      {
        if (PortalIndex.TryGetValue(new LilFaceSideRef(opening.SpaceId, face, side), out var end))
          throw new InvalidOperationException($"Portal {end.PortalId} ({end.End}) lies in opening {id}; remove the portal first.");
      }
    }

    // Everything is checked; from here on the call only writes.
    var space = Map.Spaces[opening.SpaceId - 1];
    foreach (var face in opening.Rect.Faces()) space.WriteFace(face, space.GetFace(face) with { Opening = 0 });
    if (opening.PassageId != 0) DropFromPassage(Map.Passages[opening.PassageId - 1], passage => passage.OpeningIds, id);
    DeletePieces(EnPieceSource.Opening, id);
    opening.Removed = true;
  }

  #endregion

  #region Features

  /// <summary>
  /// Remove a feature: turns its cells back to <see cref="EnCellFill.Empty"/> (space bounds shrink; the faces
  /// inside its box stay empty, so a builder rebuilds a slab there if it wants one), drops it from the
  /// passage listing it and deletes the pieces sourced from it. A passage that loses an element goes back to
  /// <see cref="EnPassageState.Planned"/>.
  /// </summary>
  /// <param name="id">Id of a live feature.</param>
  /// <exception cref="ArgumentException">No such feature, or it is removed.</exception>
  public void RemoveFeature(int id)
  {
    var feature = GetLive(Map.Features, id, "Feature", nameof(id));
    var space = Map.Spaces[feature.SpaceId - 1];
    var cellValue = LilCell.OfFeature(id);
    ForEachCellIn(feature.Box, cell =>
    {
      var current = space.GetCell(cell);
      if (current == cellValue) WriteCellTracked(space, cell, current, LilCell.Empty);
    });
    if (FindListingPassage(passage => passage.FeatureIds, id) is { } listing) DropFromPassage(listing, passage => passage.FeatureIds, id);
    DeletePieces(EnPieceSource.Feature, id);
    feature.Removed = true;
  }

  #endregion

  #region Portals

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
    if (FindListingPassage(passage => passage.PortalIds, id) is { } listing) DropFromPassage(listing, passage => passage.PortalIds, id);
    portal.Removed = true;
  }

  /// <summary>Remove the face sides of an end from the portal index, where they map to this portal.</summary>
  private void UnindexPortalEnd(LilPortalEnd end, int portalId)
  {
    if (!end.Rect.IsWithinLimits) return;
    foreach (var face in end.Rect.Faces())
    {
      var key = new LilFaceSideRef(end.SpaceId, face, end.Side);
      if (PortalIndex.TryGetValue(key, out var value) && value.PortalId == portalId) PortalIndex.Remove(key);
    }
  }

  #endregion

  #region Passages and entities

  /// <summary>
  /// Remove a passage: clears <c>PassageId</c> on its live openings. Features and portals hold no
  /// reference back; the tombstone keeps its element lists as history.
  /// </summary>
  /// <param name="id">Id of a live passage.</param>
  /// <exception cref="ArgumentException">No such passage, or it is removed.</exception>
  public void RemovePassage(int id)
  {
    var passage = GetLive(Map.Passages, id, "Passage", nameof(id));
    foreach (var openingId in passage.OpeningIds)
    {
      var opening = Map.Openings[openingId - 1];
      if (!opening.Removed && opening.PassageId == id) opening.PassageId = 0;
    }
    passage.Removed = true;
  }

  /// <summary>
  /// Remove an entity: deletes the pieces sourced from it and frees its POI for another entity. Nothing
  /// else refers to entities.
  /// </summary>
  /// <param name="id">Id of a live entity.</param>
  /// <exception cref="ArgumentException">No such entity, or it is removed.</exception>
  public void RemoveEntity(int id)
  {
    var entity = GetLive(Map.Entities, id, "Entity", nameof(id));
    if (entity.PoiId is { } poiId) _poiIds.Remove(poiId);
    DeletePieces(EnPieceSource.Entity, id);
    entity.Removed = true;
  }

  #endregion

  #region Areas and spaces

  /// <summary>
  /// Remove an area and its whole subtree. Every cell owned by an area of the subtree becomes owner 0
  /// (through the same bookkeeping as <see cref="SetOwner"/>, so the remaining ancestors' and the spaces'
  /// bounds shrink, and the removed areas end with <c>Bounds == null</c>); then the areas are flagged,
  /// deepest first.
  /// </summary>
  /// <remarks>
  /// The parent keeps the ids in <c>ChildIds</c>, so siblings' seeds and the indices of children added later
  /// are unchanged, and its state is left alone (re-expansion calls <see cref="ResetArea"/> afterwards).
  /// Entities anchored in the freed cells are not checked; the validator reports them.
  /// </remarks>
  /// <param name="id">Id of a live area.</param>
  /// <exception cref="ArgumentException">No such area, or it is removed.</exception>
  /// <exception cref="InvalidOperationException">A live passage refers to an area of the subtree; remove the passage first.</exception>
  public void RemoveArea(int id)
  {
    var root = GetLiveArea(id, nameof(id));
    var subtree = CollectLiveSubtree(root);
    var subtreeIds = new HashSet<int>();
    foreach (var area in subtree) subtreeIds.Add(area.Id);
    foreach (var passage in Map.Passages)
    {
      if (!passage.Removed && (subtreeIds.Contains(passage.AreaA) || subtreeIds.Contains(passage.AreaB)))
        throw new InvalidOperationException($"Passage {passage.Id} connects areas {passage.AreaA} and {passage.AreaB}, inside the subtree of area {id}; remove it first.");
    }

    // Everything is checked; from here on the call only writes. Free the cells in (space, cell) order.
    var cells = new SortedDictionary<int, SortedSet<LilPoint>>();
    foreach (var area in subtree)
    {
      if (area.Bounds is not { } bounds) continue;
      var space = Map.Spaces[area.SpaceId - 1];
      space.ForEachOwner(bounds, (cell, owner) =>
      {
        if (!subtreeIds.Contains(owner)) return;
        if (!cells.TryGetValue(space.Id, out var set)) cells.Add(space.Id, set = new SortedSet<LilPoint>(ChunkAddressing.KeyComparer));
        set.Add(cell);
      });
    }
    foreach (var (spaceId, set) in cells)
    {
      var space = Map.Spaces[spaceId - 1];
      foreach (var cell in set) WriteOwnerTracked(space, cell, 0);
    }

    subtree.Sort((left, right) => left.Depth != right.Depth ? right.Depth.CompareTo(left.Depth) : left.Id.CompareTo(right.Id));
    foreach (var area in subtree)
    {
      area.Removed = true;
      area.Bounds = null;
    }
  }

  /// <summary>
  /// Remove an empty space: deletes the pieces lying in it.
  /// </summary>
  /// <param name="id">Id of a live space.</param>
  /// <exception cref="ArgumentException">No such space, or it is removed.</exception>
  /// <exception cref="InvalidOperationException">
  /// A chunk of either grid holds non-default data (cells, faces or owners), or a live area, opening,
  /// feature, portal end or entity lies in the space.
  /// </exception>
  public void RemoveSpace(int id)
  {
    var space = GetLiveSpace(id, nameof(id));
    foreach (var key in space.Geometry.SortedKeys)
    {
      if (space.Geometry.TryGet(key, out var chunk) && !MapBinaryWriter.IsDefault(chunk))
        throw new InvalidOperationException($"Space {id} still holds cells or faces in chunk {key}; clear them first.");
    }
    foreach (var key in space.Owners.SortedKeys)
    {
      if (space.Owners.TryGet(key, out var chunk) && !MapBinaryWriter.IsDefault(chunk))
        throw new InvalidOperationException($"Space {id} still has owned cells in chunk {key}; free them first.");
    }
    ThrowIfLiveIn(Map.Areas, area => area.SpaceId == id, "Area", id);
    ThrowIfLiveIn(Map.Openings, opening => opening.SpaceId == id, "Opening", id);
    ThrowIfLiveIn(Map.Features, feature => feature.SpaceId == id, "Feature", id);
    ThrowIfLiveIn(Map.Portals, portal => portal.From.SpaceId == id || portal.To.SpaceId == id, "Portal", id);
    ThrowIfLiveIn(Map.Entities, entity => entity.SpaceId == id, "Entity", id);

    // Everything is checked; from here on the call only writes.
    Map.Pieces.RemoveAll(piece => piece.SpaceId == id);
    space.Removed = true;
    space.Bounds = null;
  }

  /// <summary>An area and its live descendants, parents before children.</summary>
  private List<LilMapArea> CollectLiveSubtree(LilMapArea root)
  {
    var subtree = new List<LilMapArea> { root };
    for (var index = 0; index < subtree.Count; index++)
    {
      foreach (var childId in subtree[index].ChildIds)
      {
        var child = Map.Areas[childId - 1];
        if (!child.Removed) subtree.Add(child);
      }
    }
    return subtree;
  }

  /// <summary>Throw when a live object matches (lies in the space being removed).</summary>
  private static void ThrowIfLiveIn<T>(List<T> objects, Predicate<T> liesInSpace, string what, int spaceId) where T : IMapObject
  {
    foreach (var item in objects)
    {
      if (!item.Removed && liesInSpace(item))
        throw new InvalidOperationException($"{what} {item.Id} lies in space {spaceId}; remove it first.");
    }
  }

  #endregion

  #region Helpers

  /// <summary>Get a live object of a list by id.</summary>
  /// <exception cref="ArgumentException">No such object, or it is removed.</exception>
  private static T GetLive<T>(List<T> objects, int id, string what, string paramName) where T : IMapObject
  {
    if (id <= 0 || id > objects.Count) throw new ArgumentException($"{what} {id} does not exist.", paramName);
    var item = objects[id - 1];
    if (item.Removed) throw new ArgumentException($"{what} {id} is removed.", paramName);
    return item;
  }

  /// <summary>The live passage whose list (picked by <paramref name="listOf"/>) holds an id; the lowest id wins.</summary>
  private LilPassage? FindListingPassage(Func<LilPassage, List<int>> listOf, int id)
  {
    foreach (var passage in Map.Passages)
    {
      if (!passage.Removed && listOf(passage).Contains(id)) return passage;
    }
    return null;
  }

  /// <summary>Drop an id from a passage's list; a realized passage goes back to planned.</summary>
  private static void DropFromPassage(LilPassage passage, Func<LilPassage, List<int>> listOf, int id)
  {
    if (!listOf(passage).Remove(id)) return;
    if (passage.State == EnPassageState.Realized) passage.State = EnPassageState.Planned;
  }

  /// <summary>Delete the pieces sourced from one opening, feature or entity, keeping the others in order.</summary>
  private void DeletePieces(EnPieceSource kind, int id) =>
    Map.Pieces.RemoveAll(piece => piece.Source.Kind == kind && piece.Source.Id == id);

  #endregion
}
