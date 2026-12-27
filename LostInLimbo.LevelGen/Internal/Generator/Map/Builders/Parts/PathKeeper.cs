using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;

/// <summary>What <see cref="PathKeeper.Join"/> did.</summary>
/// <param name="ReservationIds">Ids of the path reservations it added, in the order added.</param>
/// <param name="Unjoined">Targets it could not join (not walkable, no route, or a reservation of the route refused), in the given order.</param>
internal sealed record PathResult(IReadOnlyList<int> ReservationIds, IReadOnlyList<LilPoint> Unjoined);

/// <summary>
/// Keeps walking paths clear in one area: joins target cells (doors, a climb's foot, points of interest) by shortest
/// routes over walkable cells and reserves each straight run with one <see cref="EnEntityKind.Reserve"/> entity, so
/// furniture placed later avoids them. The routing rule every builder shares; reservations are only the mechanism.
/// Deterministic: no random draws, fixed tie-breaks.
/// </summary>
/// <remarks>
/// <para>
/// A cell is walkable when the area owns it, it is empty (neither solid nor a feature), it has a floor (its −Z face
/// blocks movement, or the cell below is solid; a hole is no floor), no non-reservation entity holds its volume, and no
/// entity's or feature's drawn box spills into its path box (its column inset by <see cref="Inset"/>) beyond what a path
/// reservation there would allow, so routes go around spills.
/// A path's column is the cell plus the area's empty cells above it, reached through faces that don't block movement,
/// up to <see cref="ClearanceHeight"/> cells high. Routes move to the four horizontal neighbors on the same level,
/// through faces that don't block movement.
/// </para>
/// <para>
/// The first walkable target is the root. Each further target, in order, joins the network built so far (a target
/// already on it adds nothing) by the route from it to the nearest network cell: fewest cells, then fewest turns; ties
/// by heading (−X, +X, −Y, +Y), then by cell (Z, Y, X). Its cells join the network, so the paths form a tree. A route
/// is cut into straight runs (sharing their corner cells, and breaking where the column height changes); each run is a
/// reservation whose box fills its columns inset by <see cref="Inset"/>, so it claims the cells' volumes and no faces
/// (a rug on the path and a painting beside it stay allowed). Its type is <c>{prefix}reserve.path.len{L}.z{H}</c>
/// (length L, height H, in cells): one type per run size, since a type has one box. A route is added only when all its
/// runs fit.
/// </para>
/// </remarks>
internal static class PathKeeper
{
  /// <summary>Most height of a path's column, cells.</summary>
  public const int ClearanceHeight = 2;

  /// <summary>Inset of a path reservation's box from its cells on every side, meters (more than the wall contact distance).</summary>
  public const float Inset = 0.15f;

  /// <summary>Type key of path reservations, before their size.</summary>
  public const string KeyPrefix = "reserve.path";

  /// <summary>Headings in tie-break order: −X, +X, −Y, +Y.</summary>
  private static readonly EnDir[] Headings = [EnDir.W, EnDir.E, EnDir.S, EnDir.N];

  /// <summary>The wall-face slot of each heading, in <see cref="Headings"/> order.</summary>
  private static readonly EnMount[] HeadingFaces = [EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus];

  /// <summary>Heading index of "no heading yet" (the search's start).</summary>
  private const int NoHeading = -1;

  /// <summary>
  /// Join target cells of an area by reserved paths.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="areaId">Id of a live area; the paths stay in the cells it owns.</param>
  /// <param name="targets">Cells to join; the first walkable one is the root, unless there are paths already.</param>
  /// <param name="typeKeyPrefix">Prefix of the reservation type keys (a builder's key namespace; may be empty).</param>
  /// <param name="extendsExisting">
  /// Whether paths of the same prefix that the area already has belong to the network, so targets are joined to them.
  /// </param>
  /// <param name="avoided">Cells no path may enter, such as those kept for something else; none when null.</param>
  /// <param name="cancellationToken">Checked once per target.</param>
  /// <returns>The reservations added and the targets left unjoined.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="areaId"/> names no live area.</exception>
  /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
  public static PathResult Join(LevelMapEditor editor, int areaId, IReadOnlyList<LilPoint> targets, string typeKeyPrefix,
    bool extendsExisting = false, IReadOnlyCollection<LilPoint>? avoided = null, CancellationToken cancellationToken = default)
  {
    if (editor is null) throw new ArgumentNullException(nameof(editor));
    if (targets is null) throw new ArgumentNullException(nameof(targets));
    if (typeKeyPrefix is null) throw new ArgumentNullException(nameof(typeKeyPrefix));
    var map = editor.Map;
    if (areaId < 1 || areaId > map.Areas.Count || map.Areas[areaId - 1].Removed)
      throw new ArgumentException(Invariant($"No live area {areaId}."), nameof(areaId));

    var walker = new Walker(editor, map.Areas[areaId - 1], avoided ?? []);
    var network = extendsExisting ? ExistingPaths(map, map.Areas[areaId - 1], typeKeyPrefix) : [];
    var added = new List<int>();
    var unjoined = new List<LilPoint>();
    foreach (var target in targets)
    {
      cancellationToken.ThrowIfCancellationRequested();
      if (!walker.IsWalkable(target))
      {
        unjoined.Add(target);
        continue;
      }
      if (network.Count == 0)
      {
        network.Add(target);
        continue;
      }
      if (network.Contains(target)) continue; // already on a path: joined, nothing to add
      if (FindRoute(walker, target, network) is not { } route || !TryReserve(editor, walker, route, typeKeyPrefix, added))
      {
        unjoined.Add(target);
        continue;
      }
      network.UnionWith(route);
    }
    return new PathResult(added, unjoined);
  }

  /// <summary>The floor cells of the paths an area has.</summary>
  private static HashSet<LilPoint> ExistingPaths(LilMap map, LilMapArea area, string typeKeyPrefix)
  {
    var cells = new HashSet<LilPoint>();
    var space = map.Spaces[area.SpaceId - 1];
    foreach (var entity in map.Entities)
    {
      if (entity.Removed || entity.Kind != EnEntityKind.Reserve || entity.SpaceId != area.SpaceId || space.GetOwner(entity.Anchor) != area.Id) continue;
      var type = map.EntityTypes[entity.Type];
      if (!map.Strings[type.Key].StartsWith(typeKeyPrefix + KeyPrefix + ".", StringComparison.Ordinal)) continue;
      var box = EntityFootprint.Cells(entity, type);
      foreach (var cell in new LilBox(box.Min, new LilPoint(box.Size.X, box.Size.Y, 1)).Cells()) cells.Add(cell);
    }
    return cells;
  }

  #region Route

  /// <summary>One search state: a cell and the heading it was entered with.</summary>
  private readonly record struct State(LilPoint Cell, int Heading);

  /// <summary>
  /// The cheapest route from a target to the nearest network cell (Dijkstra over cell and heading; cost: cells, then
  /// turns), target first, join cell last; null when the network can't be reached.
  /// </summary>
  private static List<LilPoint>? FindRoute(Walker walker, LilPoint target, HashSet<LilPoint> network)
  {
    var start = new State(target, NoHeading);
    var best = new Dictionary<State, (int Cells, int Turns)> { [start] = (1, 0) };
    var previous = new Dictionary<State, State>();
    var open = new SortedSet<(int Cells, int Turns, int Heading, int Z, int Y, int X)> { Key(start, (1, 0)) };
    while (open.Count > 0)
    {
      var entry = open.Min;
      open.Remove(entry);
      var state = new State(new LilPoint(entry.X, entry.Y, entry.Z), entry.Heading);
      if (best[state] != (entry.Cells, entry.Turns)) continue; // a stale entry
      if (network.Contains(state.Cell)) return Unwind(state, previous);

      for (var heading = 0; heading < Headings.Length; heading++)
      {
        if (walker.Step(state.Cell, heading) is not { } next) continue;
        var cost = (entry.Cells + 1, entry.Turns + (state.Heading != NoHeading && state.Heading != heading ? 1 : 0));
        var nextState = new State(next, heading);
        if (best.TryGetValue(nextState, out var known) && Compare(known, cost) <= 0) continue;
        if (best.TryGetValue(nextState, out known)) open.Remove(Key(nextState, known));
        best[nextState] = cost;
        previous[nextState] = state;
        open.Add(Key(nextState, cost));
      }
    }
    return null;
  }

  /// <summary>The priority of a state: its cost, then heading, then cell (Z, Y, X).</summary>
  private static (int, int, int, int, int, int) Key(State state, (int Cells, int Turns) cost) =>
    (cost.Cells, cost.Turns, state.Heading, state.Cell.Z, state.Cell.Y, state.Cell.X);

  /// <summary>Compare costs: cells first, then turns.</summary>
  private static int Compare((int Cells, int Turns) a, (int Cells, int Turns) b) =>
    a.Cells != b.Cells ? a.Cells.CompareTo(b.Cells) : a.Turns.CompareTo(b.Turns);

  /// <summary>The cells from the start to a state, in order.</summary>
  private static List<LilPoint> Unwind(State end, Dictionary<State, State> previous)
  {
    var cells = new List<LilPoint> { end.Cell };
    var state = end;
    while (previous.TryGetValue(state, out var before))
    {
      cells.Add(before.Cell);
      state = before;
    }
    cells.Reverse();
    return cells;
  }

  #endregion

  #region Reservations

  /// <summary>One straight run of a route: its first and last cell and its column height (cells).</summary>
  private readonly record struct Run(LilPoint First, LilPoint Last, int Height);

  /// <summary>
  /// Cut a route into runs, check them all, then add one reservation per run; false (nothing added) when any is
  /// refused.
  /// </summary>
  private static bool TryReserve(LevelMapEditor editor, Walker walker, List<LilPoint> route, string typeKeyPrefix, List<int> added)
  {
    var specs = new List<LilEntitySpec>();
    foreach (var run in Runs(walker, route))
    {
      var spec = RunSpec(editor, walker.SpaceId, run, typeKeyPrefix);
      if (editor.FindEntityConflicts(spec).Count > 0) return false;
      specs.Add(spec);
    }
    foreach (var spec in specs) added.Add(editor.AddEntity(spec));
    return true;
  }

  /// <summary>
  /// The straight runs of a route (at least two cells): a turn ends a run at the corner cell, which starts the next;
  /// a change of column height ends a run before the cell that changes.
  /// </summary>
  private static List<Run> Runs(Walker walker, List<LilPoint> route)
  {
    var runs = new List<Run>();
    var first = 0;
    var height = walker.Height(route[0]);
    for (var index = 1; index < route.Count; index++)
    {
      var cellHeight = walker.Height(route[index]);
      if (cellHeight != height)
      {
        runs.Add(new Run(route[first], route[index - 1], height));
        (first, height) = (index, cellHeight);
        continue;
      }
      var turns = index + 1 < route.Count && Direction(route[index - 1], route[index]) != Direction(route[index], route[index + 1]);
      if (turns)
      {
        runs.Add(new Run(route[first], route[index], height));
        first = index;
      }
    }
    runs.Add(new Run(route[first], route[^1], height));
    return runs;
  }

  /// <summary>The unit step from one cell to the next.</summary>
  private static (int X, int Y) Direction(LilPoint from, LilPoint to) => (to.X - from.X, to.Y - from.Y);

  /// <summary>
  /// The reservation of a run: its size's type (added on first use), pivot at the run's center on its floor plane,
  /// anchored in the cell holding the center, its box's local +Y along the run.
  /// </summary>
  private static LilEntitySpec RunSpec(LevelMapEditor editor, int spaceId, Run run, string typeKeyPrefix)
  {
    var min = new LilPoint(Math.Min(run.First.X, run.Last.X), Math.Min(run.First.Y, run.Last.Y), run.First.Z);
    var max = new LilPoint(Math.Max(run.First.X, run.Last.X), Math.Max(run.First.Y, run.Last.Y), run.First.Z);
    var alongX = max.X > min.X;
    var length = (alongX ? max.X - min.X : max.Y - min.Y) + 1;
    var center = new Vector3((min.X + max.X + 1) / 2f, (min.Y + max.Y + 1) / 2f, min.Z);
    var halfLength = length / 2f - Inset;
    const float halfWidth = 0.5f - Inset;
    var type = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = TypeKey(typeKeyPrefix, length, run.Height),
      BoxMin = new Vector3(-halfWidth, -halfLength, Inset),
      BoxMax = new Vector3(halfWidth, halfLength, run.Height - Inset),
      Occupancy = EnOccupancy.Body,
    });
    return new LilEntitySpec
    {
      Kind = EnEntityKind.Reserve, Type = type, SpaceId = spaceId, Position = center, Mount = EnMount.None,
      Anchor = new LilPoint((int)MathF.Floor(center.X), (int)MathF.Floor(center.Y), min.Z),
      Rotation = MapRules.YawToward(alongX ? EnDir.E : EnDir.N),
    };
  }

  /// <summary>Type key of a path run: <c>{prefix}reserve.path.len{L}.z{H}</c>.</summary>
  /// <param name="typeKeyPrefix">A builder's key prefix.</param>
  /// <param name="length">Run length, cells.</param>
  /// <param name="height">Column height, cells.</param>
  /// <returns>The key.</returns>
  public static string TypeKey(string typeKeyPrefix, int length, int height) =>
    string.Format(CultureInfo.InvariantCulture, "{0}{1}.len{2}.z{3}", typeKeyPrefix, KeyPrefix, length, height);

  #endregion

  #region Walkable cells

  /// <summary>Reads walkable cells, column heights and steps of one area.</summary>
  private sealed class Walker
  {
    /// <summary>Map editor (for the occupancy index).</summary>
    private readonly LevelMapEditor _editor;

    /// <summary>The map.</summary>
    private readonly LilMap _map;

    /// <summary>The area's space.</summary>
    private readonly LilSpace _space;

    /// <summary>Id of the area.</summary>
    private readonly int _areaId;

    /// <summary>Cells that don't count as walkable.</summary>
    private readonly IReadOnlyCollection<LilPoint> _avoided;

    /// <summary>Whether a spill reaches each cell's path box, as far as asked (order never read).</summary>
    private readonly Dictionary<LilPoint, bool> _drawnInto = [];

    /// <summary>Wrap an area.</summary>
    public Walker(LevelMapEditor editor, LilMapArea area, IReadOnlyCollection<LilPoint> avoided)
    {
      _avoided = avoided;
      _editor = editor;
      _map = editor.Map;
      _space = _map.Spaces[area.SpaceId - 1];
      _areaId = area.Id;
      SpaceId = area.SpaceId;
    }

    /// <summary>Id of the area's space.</summary>
    public int SpaceId { get; }

    /// <summary>Whether a cell is the area's and empty (neither solid nor a feature).</summary>
    private bool IsOpen(LilPoint cell) =>
      LilBox.FromCell(cell).IsWithinLimits && _space.GetOwner(cell) == _areaId && _space.GetCell(cell).Fill == EnCellFill.Empty;

    /// <summary>Whether a face blocks movement.</summary>
    private bool Blocks(LilFaceRef face) => LevelMapQueries.BlocksMovement(_map, SpaceId, face);

    /// <summary>
    /// Whether a cell is walkable: not to be avoided, open, with a floor, its volume not held by a non-reservation entity, and no drawn box
    /// spilling into its path box.
    /// </summary>
    public bool IsWalkable(LilPoint cell)
    {
      if (!IsOpen(cell) || _avoided.Contains(cell)) return false;
      var below = new LilPoint(cell.X, cell.Y, cell.Z - 1);
      var hasFloor = Blocks(new LilFaceRef(cell, EnDimension.Z)) || _space.GetCell(below).Fill == EnCellFill.Solid;
      return hasFloor && !_editor.IsVolumeHeld(SpaceId, cell) && !IsDrawnInto(cell);
    }

    /// <summary>
    /// Whether an entity's or feature's drawn box spills into the cell's path box: its column of <see cref="Height"/>
    /// cells inset by <see cref="Inset"/> on every side, as <see cref="RunSpec"/> boxes it. Cached per cell.
    /// </summary>
    private bool IsDrawnInto(LilPoint cell)
    {
      if (_drawnInto.TryGetValue(cell, out var known)) return known;
      var height = Height(cell);
      var column = new LilBox(cell, new LilPoint(1, 1, height));
      var corner = new Vector3(cell.X, cell.Y, cell.Z);
      var min = corner + new Vector3(Inset);
      var max = corner + new Vector3(1 - Inset, 1 - Inset, height - Inset);
      var drawnInto = _editor.IsDrawnInto(SpaceId, column, min, max);
      _drawnInto.Add(cell, drawnInto);
      return drawnInto;
    }

    /// <summary>
    /// Height of a cell's column, cells: the cell plus open cells above it, reached without crossing a blocking face,
    /// up to <see cref="ClearanceHeight"/>.
    /// </summary>
    public int Height(LilPoint cell)
    {
      var height = 1;
      while (height < ClearanceHeight)
      {
        var above = new LilPoint(cell.X, cell.Y, cell.Z + height);
        if (!IsOpen(above) || Blocks(new LilFaceRef(above, EnDimension.Z))) break;
        height++;
      }
      return height;
    }

    /// <summary>The walkable neighbor one heading away, through a face that doesn't block movement; null otherwise.</summary>
    public LilPoint? Step(LilPoint cell, int heading)
    {
      var (dx, dy) = Headings[heading].GetOffset();
      var next = new LilPoint(cell.X + dx, cell.Y + dy, cell.Z);
      if (!IsWalkable(next)) return null;
      var (face, _) = FaceAddressing.FaceOf(cell, HeadingFaces[heading]);
      return Blocks(face) ? null : next;
    }
  }

  #endregion
}
