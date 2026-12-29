using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Areas: creation, state transitions, default fill of children, and removal.</summary>
public sealed partial class LevelMapEditor
{
  #region Add areas

  /// <summary>
  /// Add an area to the tree. It starts <see cref="EnAreaState.Planned"/>; a <see cref="EnAreaState.Planned"/>
  /// parent becomes <see cref="EnAreaState.Expanded"/>.
  /// </summary>
  /// <remarks>
  /// The editor sets <c>Id = Count + 1</c>, <c>Depth</c> (parent's + 1, roots 0), appends the id to the
  /// parent's <see cref="LilMapArea.ChildIds"/>, and derives the seed from the position, never from the id:
  /// a root from the world seed and its index among roots (removed roots included), a child from its
  /// parent's seed and its index in the parent's <see cref="LilMapArea.ChildIds"/> (removed children
  /// included). Strings are interned; tags are stored sorted by string id, graph node and POI ids by
  /// <see cref="Guid.CompareTo(Guid)"/>.
  /// </remarks>
  /// <param name="spec">The area.</param>
  /// <returns>Its id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The space or a non-zero parent is unknown or removed, the role is undefined, a list is
  /// <see langword="null"/>, a tag is <see langword="null"/>, empty, repeated or not an area tag
  /// (<see cref="TagNamespaces.IsAreaTag"/>), a graph node or POI id is empty or repeated, a reserved area gets POIs, the
  /// theme, subtheme, zone or builder has broken Unicode (an unpaired surrogate or U+FFFE), the degeneration is negative
  /// or not finite, or the wear is not from 0 to 1.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// The parent is <see cref="EnAreaState.Finalized"/> or <see cref="EnAreaState.Building"/> (reset it first).
  /// </exception>
  public int AddArea(LilAreaSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    GetLiveSpace(spec.SpaceId, nameof(spec));
    var parent = spec.ParentId == 0 ? null : GetLiveArea(spec.ParentId, nameof(spec));
    if (parent is { State: EnAreaState.Finalized or EnAreaState.Building })
      throw new InvalidOperationException(Invariant($"Area {parent.Id} is {parent.State}; reset it before adding children."));
    CheckDefined(spec.Role, "Area role", nameof(spec));
    CheckTags(spec.Tags, nameof(spec));
    var nodeIds = SortedIds(spec.GraphNodeIds, "Graph node id", nameof(spec));
    var poiIds = SortedIds(spec.PoiIds, "POI id", nameof(spec));
    if (spec.Role == EnAreaRole.Reserved && poiIds.Count > 0)
      throw new ArgumentException("A reserved area is never played in, so it can't hold POIs.", nameof(spec));
    CheckText(spec.Theme, "Theme", nameof(spec));
    CheckText(spec.Subtheme, "Subtheme", nameof(spec));
    CheckText(spec.Zone, "Zone", nameof(spec));
    CheckText(spec.Builder, "Builder", nameof(spec));
    if (spec.Degeneration is { } degeneration && !MapRules.IsValidDegeneration(degeneration))
      throw new ArgumentException(Invariant($"Degeneration {degeneration} must be finite and at least 0."), nameof(spec));
    if (spec.Wear is { } wear && !MapRules.IsValidWear(wear))
      throw new ArgumentException(Invariant($"Wear {wear} must be from 0 to 1."), nameof(spec));

    // Everything is checked; from here on the call only writes.
    var tags = new List<int>(spec.Tags.Count);
    foreach (var tag in spec.Tags) tags.Add(Intern(tag));
    tags.Sort();

    var id = Map.Areas.Count + 1;
    var area = new LilMapArea
    {
      Id = id,
      ParentId = spec.ParentId,
      Depth = parent is null ? 0 : parent.Depth + 1,
      Priority = spec.Priority,
      SpaceId = spec.SpaceId,
      Role = spec.Role,
      Theme = InternOptional(spec.Theme),
      Subtheme = InternOptional(spec.Subtheme),
      Zone = InternOptional(spec.Zone),
      Builder = InternOptional(spec.Builder),
      Seed = parent is null
        ? SeedDerivation.Derive(WorldSeed, SeedChannels.Map, CountRoots())
        : SeedDerivation.Derive(parent.Seed, parent.ChildIds.Count),
      Tags = tags,
      GraphNodeIds = nodeIds,
      PoiIds = poiIds,
      State = EnAreaState.Planned,
      Degeneration = spec.Degeneration,
      Wear = spec.Wear,
    };
    Map.Areas.Add(area);

    if (parent is not null)
    {
      parent.ChildIds.Add(id);
      if (parent.State == EnAreaState.Planned) parent.State = EnAreaState.Expanded;
    }

    return id;
  }

  /// <summary>
  /// Store the outer walls of an area: those of a building, or of an area started without one. Only the builder that writes
  /// the walls knows them, so it calls this in the same step. They can't be changed afterwards, not even after
  /// <see cref="ResetArea"/>, which leaves the walls standing too.
  /// </summary>
  /// <param name="id">Id of a live area without facades.</param>
  /// <param name="facades">The walls (see <see cref="LilFacade"/>); copied. An empty list changes nothing.</param>
  /// <exception cref="ArgumentNullException"><paramref name="facades"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// <paramref name="id"/> names no live area; a facade or its bays are <see langword="null"/>; a facade is no wall, lies outside
  /// the coordinate limits or has an undefined front; bays aren't 2 or 3 cells wide or don't add up to the wall's length; two
  /// facades overlap.
  /// </exception>
  /// <exception cref="InvalidOperationException">The area has facades already.</exception>
  public void SetFacades(int id, IReadOnlyList<LilFacade> facades)
  {
    var area = GetLiveArea(id, nameof(id));
    if (facades is null) throw new ArgumentNullException(nameof(facades));
    if (area.Facades.Count > 0) throw new InvalidOperationException(Invariant($"Area {id} already has facades; they are set only once."));
    foreach (var facade in facades)
    {
      if (facade is null) throw new ArgumentException("Facades must not be null.", nameof(facades));
      if (facade.Bays is null) throw new ArgumentException("The bay list of a facade must not be null.", nameof(facades));
    }
    if (MapRules.FindFacadeProblem(facades) is { } problem) throw new ArgumentException(problem, nameof(facades));

    foreach (var facade in facades) area.Facades.Add(facade with { Bays = [.. facade.Bays] });
  }

  /// <summary>
  /// Record one more finished stage of a leaf its builder works on over several steps:
  /// <see cref="EnAreaState.Planned"/> → <see cref="EnAreaState.Building"/> at stage 1, or a building area's
  /// <see cref="LilMapArea.Stage"/> + 1. The generator calls the builder on a building area again.
  /// </summary>
  /// <param name="id">Id of a live area.</param>
  /// <returns>The new stage.</returns>
  /// <exception cref="ArgumentException"><paramref name="id"/> names no live area.</exception>
  /// <exception cref="InvalidOperationException">
  /// The area is not <see cref="EnAreaState.Planned"/> or <see cref="EnAreaState.Building"/>, or it has live children.
  /// </exception>
  public int AdvanceArea(int id)
  {
    var area = GetLiveArea(id, nameof(id));
    if (area.State is not (EnAreaState.Planned or EnAreaState.Building))
      throw new InvalidOperationException(Invariant($"Area {id} is {area.State}; only a planned or building area can advance."));
    if (HasLiveChildren(area))
      throw new InvalidOperationException(Invariant($"Area {id} has live children; only a leaf can advance."));
    area.State = EnAreaState.Building;
    area.Stage++;
    return area.Stage;
  }

  /// <summary>
  /// Mark a leaf as done: <see cref="EnAreaState.Planned"/> or <see cref="EnAreaState.Building"/> →
  /// <see cref="EnAreaState.Finalized"/>, stage 0.
  /// </summary>
  /// <param name="id">Id of a live area.</param>
  /// <exception cref="ArgumentException"><paramref name="id"/> names no live area.</exception>
  /// <exception cref="InvalidOperationException">
  /// The area is not <see cref="EnAreaState.Planned"/> or <see cref="EnAreaState.Building"/>, or it has live children.
  /// </exception>
  public void FinalizeArea(int id)
  {
    var area = GetLiveArea(id, nameof(id));
    if (area.State is not (EnAreaState.Planned or EnAreaState.Building))
      throw new InvalidOperationException(Invariant($"Area {id} is {area.State}; only a planned or building area can be finalized."));
    if (HasLiveChildren(area))
      throw new InvalidOperationException(Invariant($"Area {id} has live children; only a leaf can be finalized."));
    area.State = EnAreaState.Finalized;
    area.Stage = 0;
  }

  /// <summary>
  /// Return an area without live children to <see cref="EnAreaState.Planned"/> at stage 0, for re-expansion (its
  /// old children removed first), for subdividing a finalized leaf or for rebuilding a building one. Its facades stay, as
  /// its walls do.
  /// </summary>
  /// <param name="id">Id of a live area.</param>
  /// <exception cref="ArgumentException"><paramref name="id"/> names no live area.</exception>
  /// <exception cref="InvalidOperationException">The area has live children.</exception>
  public void ResetArea(int id)
  {
    var area = GetLiveArea(id, nameof(id));
    if (HasLiveChildren(area))
      throw new InvalidOperationException(Invariant($"Area {id} has live children; remove them before resetting it."));
    area.State = EnAreaState.Planned;
    area.Stage = 0;
  }

  /// <summary>
  /// Hand a parent's cells to its children by the default fill rule: each child claims boxes, a child
  /// overrides its parent, and where claims overlap the higher <see cref="LilMapArea.Priority"/> wins, ties
  /// going to the lower id.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Every claimed cell goes to the winning claim, whoever owned it before: free void (growth), the parent,
  /// or any other area, whose bounds shrink accordingly. Avoiding other areas' cells is up to the builders
  /// and morphers making the claims. Cells the parent owned that no claim covers become free (owner 0); to
  /// keep a gap owned, give it to a <see cref="EnAreaRole.Reserved"/> child.
  /// </para>
  /// <para>
  /// Every change goes through the same bookkeeping as <see cref="SetOwner"/>, so bounds stay tight. The
  /// result does not depend on the order of <paramref name="claims"/>.
  /// </para>
  /// </remarks>
  /// <param name="parentId">Id of a live area; its cells lie in its own space.</param>
  /// <param name="claims">Boxes claimed by live leaf children of the parent in the parent's space.</param>
  /// <exception cref="ArgumentNullException"><paramref name="claims"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The parent is unknown or removed, its space is removed, or a claim names an area that is unknown,
  /// removed, not a child of the parent or in another space, or has a box that is invalid or outside the limits.
  /// </exception>
  /// <exception cref="InvalidOperationException">A claiming child has live children (only leaves own cells).</exception>
  public void FillChildren(int parentId, IReadOnlyList<LilOwnerClaim> claims)
  {
    var parent = GetLiveArea(parentId, nameof(parentId));
    if (claims is null) throw new ArgumentNullException(nameof(claims));
    var space = GetLiveSpace(parent.SpaceId, nameof(parentId));
    foreach (var claim in claims)
    {
      var child = GetLiveArea(claim.AreaId, nameof(claims));
      if (child.ParentId != parentId)
        throw new ArgumentException(Invariant($"Area {child.Id} is not a child of area {parentId}."), nameof(claims));
      if (child.SpaceId != parent.SpaceId)
        throw new ArgumentException(Invariant($"Area {child.Id} lies in space {child.SpaceId}, not in its parent's space {parent.SpaceId}."), nameof(claims));
      CheckLeaf(child);
      CheckBox(claim.Box, nameof(claims));
    }

    // Claims in winner order (priority, then id; a total order, so claim order never matters): a cell goes to the
    // first claim holding it. Cells are written chunk part by chunk part over the union of the parent's bounds (its
    // own cells go free) and the claims.
    var ordered = new List<LilOwnerClaim>(claims);
    ordered.Sort((left, right) =>
    {
      var (a, b) = (Map.Areas[left.AreaId - 1], Map.Areas[right.AreaId - 1]);
      return a.Priority != b.Priority ? b.Priority.CompareTo(a.Priority) : a.Id.CompareTo(b.Id);
    });
    LilBox? region = parent.Bounds;
    foreach (var claim in ordered) region = region is { } box ? Union(box, claim.Box) : claim.Box;
    if (region is not { } union) return;
    var decider = new ChildClaims(ordered, parentId);
    _bounds.BeginBatch();
    try
    {
      foreach (var (key, part) in ChunkAddressing.ChunkParts(union))
      {
        // Without claims there, only the parent's own cells change, and a missing owner chunk holds none.
        if (!decider.AnyIntersects(part) && !space.Owners.TryGet(key, out _)) continue;
        WriteOwnersInPart(space, key, part, ref decider);
      }
    }
    finally
    {
      _bounds.EndBatch();
    }
  }

  /// <summary>The smallest box holding two boxes.</summary>
  private static LilBox Union(LilBox left, LilBox right)
  {
    var (min, max) = (left.Min, left.Max);
    var (otherMin, otherMax) = (right.Min, right.Max);
    var low = new LilPoint(Math.Min(min.X, otherMin.X), Math.Min(min.Y, otherMin.Y), Math.Min(min.Z, otherMin.Z));
    var high = new LilPoint(Math.Max(max.X, otherMax.X), Math.Max(max.Y, otherMax.Y), Math.Max(max.Z, otherMax.Z));
    return new LilBox(low, new LilPoint(high.X - low.X, high.Y - low.Y, high.Z - low.Z));
  }

  /// <summary>
  /// The owners of <see cref="FillChildren"/>: the first claim (in winner order) holding a cell; else free (0) for the
  /// parent's own cells; else unchanged.
  /// </summary>
  private readonly struct ChildClaims(List<LilOwnerClaim> ordered, int parentId) : IOwnerDecider
  {
    /// <inheritdoc/>
    public int Decide(LilPoint cell, int current)
    {
      foreach (var claim in ordered)
        if (claim.Box.Contains(cell)) return claim.AreaId;
      return current == parentId ? 0 : current;
    }

    /// <summary>Whether any claim overlaps a box.</summary>
    public bool AnyIntersects(LilBox box)
    {
      foreach (var claim in ordered)
        if (claim.Box.Intersects(box)) return true;
      return false;
    }
  }

  /// <summary>Number of root areas, removed ones included: the index of the next root.</summary>
  private int CountRoots()
  {
    var roots = 0;
    foreach (var area in Map.Areas)
    {
      if (area.ParentId == 0) roots++;
    }
    return roots;
  }

  /// <summary>Reject a null tag list, null or empty tags, tags that aren't area tags (<see cref="TagNamespaces.IsAreaTag"/>) and repeated tags.</summary>
  private static void CheckTags(IReadOnlyList<string>? tags, string paramName)
  {
    if (tags is null) throw new ArgumentException("The tag list must not be null.", paramName);
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (var tag in tags)
    {
      if (string.IsNullOrEmpty(tag)) throw new ArgumentException("Tags must not be null or empty.", paramName);
      if (!TagNamespaces.IsAreaTag(tag))
        throw new ArgumentException(
          $"Tag \"{tag}\" is not an area tag: areas carry function (f.), modifier (m.) and structural (s.) tags, e.g. \"f.kitchen\".", paramName);
      if (!seen.Add(tag)) throw new ArgumentException($"Tag \"{tag}\" is repeated.", paramName);
    }
  }

  /// <summary>Copy ids of graph objects sorted, rejecting a null list, empty ids and repeats.</summary>
  /// <param name="ids">The ids.</param>
  /// <param name="what">What one of them is, starting a sentence, e.g. "POI id".</param>
  /// <param name="paramName">Parameter name for exceptions.</param>
  private static List<Guid> SortedIds(IReadOnlyList<Guid>? ids, string what, string paramName)
  {
    if (ids is null) throw new ArgumentException($"{what} list must not be null.", paramName);
    var sorted = new List<Guid>(ids);
    sorted.Sort();
    for (var index = 0; index < sorted.Count; index++)
    {
      if (sorted[index] == Guid.Empty) throw new ArgumentException($"{what} must not be empty.", paramName);
      if (index > 0 && sorted[index] == sorted[index - 1])
        throw new ArgumentException($"{what} {sorted[index]} is repeated.", paramName);
    }
    return sorted;
  }

  #endregion

  #region Del areas

  /// <summary>
  /// Remove an area and its whole subtree. Every cell owned by an area of the subtree becomes owner 0
  /// (through the same bookkeeping as <see cref="SetOwner"/>, so the remaining ancestors' and the spaces'
  /// bounds shrink, and the removed areas end with <c>Bounds == null</c>); then the areas are flagged,
  /// deepest first.
  /// </summary>
  /// <remarks>
  /// The parent keeps the ids in <c>ChildIds</c>, so siblings' seeds and the indices of children added later
  /// are unchanged, and its state is left alone (re-expansion calls <see cref="ResetArea"/> afterward).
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
        throw new InvalidOperationException(
          Invariant($"Passage {passage.Id} connects areas {passage.AreaA} and {passage.AreaB}, inside the subtree of area {id}; remove it first."));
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
    _bounds.BeginBatch();
    try
    {
      foreach (var (spaceId, set) in cells)
      {
        var space = Map.Spaces[spaceId - 1];
        foreach (var cell in set) WriteOwnerTracked(space, cell, 0);
      }
    }
    finally
    {
      _bounds.EndBatch();
    }

    subtree.Sort((left, right) => left.Depth != right.Depth ? right.Depth.CompareTo(left.Depth) : left.Id.CompareTo(right.Id));
    foreach (var area in subtree)
    {
      area.Removed = true;
      area.Bounds = null;
    }
  }

  /// <summary>An area and its live descendants, parents before children.</summary>
  private List<LilMapArea> CollectLiveSubtree(LilMapArea root)
  {
    var subtree = new List<LilMapArea> { root };
    for (var index = 0; index < subtree.Count; index++)
      subtree.AddRange(Map.Areas.LiveByIds(subtree[index].ChildIds));
    return subtree;
  }

  #endregion
}
