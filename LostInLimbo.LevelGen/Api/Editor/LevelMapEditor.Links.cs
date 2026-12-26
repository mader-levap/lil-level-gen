using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Object links: adding and removing them, and the cascading removal of bound objects.</summary>
public sealed partial class LevelMapEditor
{
  #region Add links

  /// <summary>
  /// Link two different live objects (openings, features, entities). The link's kind says what it means:
  /// <see cref="EnObjectLinkKind.Bound"/> makes removing either end remove both; <see cref="EnObjectLinkKind.Joined"/>
  /// makes two neighboring openings one wider opening. The ends keep their order (by convention the owner first).
  /// Stamps the chunks of both ends, since realization may depend on links.
  /// </summary>
  /// <param name="spec">The link's caller-set fields.</param>
  /// <returns>The new link's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The kind is undefined or <see cref="EnObjectLinkKind.None"/>; both ends are the same object; an end is unknown or
  /// removed; the ends break the kind's rule (<see cref="EnObjectLinkKind.Joined"/>: two openings in one space, of one
  /// kind, on the same plane and rows, touching along U).
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// A live link of the same kind already joins the same objects (in either order: every kind so far is symmetric).
  /// </exception>
  public int AddLink(LilObjectLinkSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    CheckDefined(spec.Kind, "Link kind", nameof(spec));
    if (spec.Kind == EnObjectLinkKind.None) throw new ArgumentException("Link kind must not be None.", nameof(spec));
    if (spec.A == spec.B) throw new ArgumentException($"A link needs two different objects; both are {spec.A}.", nameof(spec));
    CheckLiveRef(spec.A, nameof(spec));
    CheckLiveRef(spec.B, nameof(spec));
    if (ObjectLinkRules.KindProblem(Map, spec.Kind, spec.A, spec.B) is { } problem)
      throw new ArgumentException($"Cannot link {spec.A} and {spec.B} ({spec.Kind}): {problem}.", nameof(spec));
    if (FindLink(spec.Kind, spec.A, spec.B) is { } existing)
      throw new InvalidOperationException(Invariant($"Link {existing} ({spec.Kind}) already joins {spec.A} and {spec.B}."));

    var link = new LilObjectLink { Id = Map.ObjectLinks.Count + 1, Kind = spec.Kind, A = spec.A, B = spec.B };
    Map.ObjectLinks.Add(link);
    IndexLink(link);
    TouchObject(link.A);
    TouchObject(link.B);
    return link.Id;
  }

  #endregion

  #region Del links

  /// <summary>Remove a link only; both objects stay. Stamps the chunks of both ends.</summary>
  /// <param name="id">Id of a live link.</param>
  /// <exception cref="ArgumentException">No such link, or it is removed.</exception>
  public void RemoveLink(int id) => RemoveLink(GetLive(Map.ObjectLinks, id, "Link", nameof(id)));

  /// <summary>
  /// Remove a live object and everything reachable from it (<see cref="BoundGroup"/>): objects of any kind over live
  /// cascading links, and the entities a support carries. Every member is checked first (an opening must hold no portal
  /// end), so a refused removal changes nothing; then the members are removed in reference order, and every live link
  /// touching one of them, whatever the link's kind, is removed, stamping its surviving end (a window loses its joined
  /// neighbor, so its piece changes). Deterministic.
  /// </summary>
  /// <param name="start">A live object.</param>
  /// <returns>The removed objects, sorted by kind, then id.</returns>
  /// <exception cref="InvalidOperationException">A member cannot be removed.</exception>
  private IReadOnlyList<LilMapObjectRef> RemoveBoundGroup(LilMapObjectRef start)
  {
    var group = BoundGroup(start);
    foreach (var member in group)
    {
      if (member.Kind == EnMapObjectKind.Opening) CheckOpeningRemovable(Map.Openings[member.Id - 1]);
    }

    // Everything is checked; from here on the call only writes.
    foreach (var member in group)
    {
      switch (member.Kind)
      {
        case EnMapObjectKind.Opening: RemoveSingleOpening(Map.Openings[member.Id - 1]); break;
        case EnMapObjectKind.Feature: RemoveSingleFeature(Map.Features[member.Id - 1]); break;
        case EnMapObjectKind.Entity: RemoveSingleEntity(Map.Entities[member.Id - 1]); break;
      }
    }
    foreach (var member in group)
    {
      if (!_linksByObject.TryGetValue(member, out var links)) continue;
      foreach (var linkId in links.ToArray()) RemoveLink(Map.ObjectLinks[linkId - 1]);
    }
    return group;
  }

  /// <summary>
  /// The live object and every live object reachable from it over live cascading links
  /// (<see cref="ObjectLinkRules.Cascades"/>) and from supports to what they carry, in reference order (by kind, then
  /// id), so the result never depends on hash order.
  /// </summary>
  private List<LilMapObjectRef> BoundGroup(LilMapObjectRef start)
  {
    var group = new SortedSet<LilMapObjectRef> { start };
    var queue = new Queue<LilMapObjectRef>();
    queue.Enqueue(start);
    while (queue.Count > 0)
    {
      var current = queue.Dequeue();
      if (current.Kind == EnMapObjectKind.Entity && _carriedBySupport.TryGetValue(current.Id, out var carried))
      {
        foreach (var id in carried)
        {
          var other = LilMapObjectRef.Entity(id);
          if (group.Add(other)) queue.Enqueue(other);
        }
      }
      if (!_linksByObject.TryGetValue(current, out var links)) continue;
      foreach (var linkId in links)
      {
        var link = Map.ObjectLinks[linkId - 1];
        if (!ObjectLinkRules.Cascades(link.Kind)) continue;
        var other = link.A == current ? link.B : link.A;
        if (group.Add(other)) queue.Enqueue(other);
      }
    }
    return group.ToList();
  }

  #endregion

  #region Link helpers

  /// <summary>Reject a reference that names no live object.</summary>
  /// <exception cref="ArgumentException">The kind is undefined or None, or the object is unknown or removed.</exception>
  private void CheckLiveRef(LilMapObjectRef reference, string paramName)
  {
    switch (reference.Kind)
    {
      case EnMapObjectKind.Opening: GetLive(Map.Openings, reference.Id, "Opening", paramName); break;
      case EnMapObjectKind.Feature: GetLive(Map.Features, reference.Id, "Feature", paramName); break;
      case EnMapObjectKind.Entity: GetLive(Map.Entities, reference.Id, "Entity", paramName); break;
      default: throw new ArgumentException($"Object kind {reference.Kind} cannot be linked.", paramName);
    }
  }

  /// <summary>The id of a live link of a kind joining two objects (any order: every kind so far is symmetric), or null.</summary>
  private int? FindLink(EnObjectLinkKind kind, LilMapObjectRef a, LilMapObjectRef b)
  {
    if (!_linksByObject.TryGetValue(a, out var links)) return null;
    foreach (var linkId in links)
    {
      var link = Map.ObjectLinks[linkId - 1];
      if (link.Kind == kind && (link.A == b || link.B == b)) return link.Id;
    }
    return null;
  }

  /// <summary>Add a live link to the index under both ends.</summary>
  private void IndexLink(LilObjectLink link)
  {
    foreach (var end in new[] { link.A, link.B })
    {
      if (!_linksByObject.TryGetValue(end, out var links)) _linksByObject.Add(end, links = []);
      links.Add(link.Id);
    }
  }

  /// <summary>Tombstone a live link, drop it from the index and stamp the chunks of its live ends.</summary>
  private void RemoveLink(LilObjectLink link)
  {
    foreach (var end in new[] { link.A, link.B })
    {
      if (_linksByObject.TryGetValue(end, out var links) && links.Remove(link.Id) && links.Count == 0) _linksByObject.Remove(end);
      TouchObject(end);
    }
    link.Removed = true;
  }

  /// <summary>Stamp the chunks of a live object: an opening's faces, a feature's box, an entity's footprint. Removed objects: nothing.</summary>
  private void TouchObject(LilMapObjectRef reference)
  {
    switch (ObjectLinkRules.GetLive(Map, reference))
    {
      case LilOpening opening: TouchFaces(Map.Spaces[opening.SpaceId - 1], opening.Rect); break;
      case LilFeature feature: Touch(Map.Spaces[feature.SpaceId - 1], feature.Box); break;
      case LilEntity entity: TouchEntity(entity); break;
    }
  }

  #endregion
}
