using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Finds places for the fixtures of a room, all together: in a small room the first free place of one often leaves none for the next.
/// Pure and deterministic for the same random sequence.
/// </summary>
/// <remarks>
/// <para>
/// Things stand with their backs against walls, side by side in real meters: at the ends of a wall, at the borders and in the middle of
/// its cells, and right beside things already placed. What they keep clear takes whole cells. Everything stays in use: whoever comes
/// through a door can walk to every cell that is kept clear.
/// </para>
/// <para>
/// It tries combinations in this order: all fixtures before fewer, giving up the least important ones first; and within each, for every
/// fixture its first choice before the others, changing the last fixture first. Each combination gets a fixed number of tries, so the
/// work stays small even where nothing fits.
/// </para>
/// <para>Where the walls don't have room for everything, things may also stand back to back on lines in the room, if it is given any.</para>
/// </remarks>
internal sealed class FixtureLayout
{
  /// <summary>The room.</summary>
  private readonly LayoutRoom _room;

  /// <summary>Most places tried per combination.</summary>
  private readonly int _tries;

  /// <summary>Draws the order of places; null for a fixed order.</summary>
  private readonly SeededRandom? _random;

  /// <summary>Whether things stand only in the middle of cells, if they are no wider than one.</summary>
  private readonly bool _isRegular;

  /// <summary>Refuses places the map wouldn't take; null accepts all.</summary>
  private readonly Func<LayoutPlace, bool>? _accepts;

  /// <summary>The walls of the room, whole.</summary>
  private readonly IReadOnlyList<WallRun> _walls;

  /// <summary>The lines in the room, whole.</summary>
  private readonly IReadOnlyList<WallRun> _lines;

  /// <summary>What things stand at now: the walls, or the walls and the lines.</summary>
  private IReadOnlyList<WallRun> _runs;

  /// <summary>The places the room allows, as far as asked; null where it allows none.</summary>
  private readonly Dictionary<(LayoutItem Item, EnMount Wall, LilPoint First, float From), LayoutPlace?> _places = [];

  /// <summary>Whether <see cref="_accepts"/> takes a place, as far as asked: it costs much more than anything else here.</summary>
  private readonly Dictionary<LayoutPlace, bool> _accepted = [];

  /// <summary>Places tried for the current combination.</summary>
  private int _tried;

  /// <summary>Prepare the search.</summary>
  /// <param name="room">The room.</param>
  /// <param name="tries">Most places tried per combination; at least 1.</param>
  /// <param name="random">Draws among places that are as good; null for a fixed order.</param>
  /// <param name="accepts">Refuses places for other reasons, such as what stands in the room already; null accepts all.</param>
  /// <param name="lines">Lines things may stand at where the walls don't suffice; none when null.</param>
  /// <param name="isRegular">Whether things stand only in the middle of cells, if they are no wider than one, so they form even rows.</param>
  /// <exception cref="ArgumentNullException"><paramref name="room"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="tries"/> is less than 1.</exception>
  public FixtureLayout(LayoutRoom room, int tries, SeededRandom? random = null, Func<LayoutPlace, bool>? accepts = null,
    IReadOnlyList<FreeLine>? lines = null, bool isRegular = false)
  {
    _room = room ?? throw new ArgumentNullException(nameof(room));
    if (tries < 1) throw new ArgumentOutOfRangeException(nameof(tries), tries, "At least one try is needed.");
    (_tries, _random, _accepts, _isRegular) = (tries, random, accepts, isRegular);
    _runs = _walls = RunsOf(room, (cell, side) => room.WallDepth(cell, side) is not null, false);
    _lines = lines is { Count: > 0 } ? RunsOf(room, (cell, side) => IsAtLine(room, lines, cell, side), true) : [];
  }

  /// <summary>
  /// Find places for as many fixtures as possible.
  /// </summary>
  /// <param name="fixtures">The fixtures, the most important first; for each what it may be, the first choice first. May be empty for one.</param>
  /// <returns>One entry per fixture: its place, or null when it is left out.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="fixtures"/> is null.</exception>
  public IReadOnlyList<LayoutPlace?> Find(IReadOnlyList<IReadOnlyList<LayoutItem>> fixtures)
  {
    if (fixtures is null) throw new ArgumentNullException(nameof(fixtures));

    _runs = _walls;
    var atWalls = FindAtRuns(fixtures);
    if (_lines.Count == 0 || !atWalls.Contains(null)) return atWalls;
    _runs = [.. _walls, .. _lines];
    var anywhere = FindAtRuns(fixtures);
    return anywhere.Count(place => place is not null) > atWalls.Count(place => place is not null) ? anywhere : atWalls;
  }

  /// <summary>Find places for as many fixtures as possible at the walls and lines used now.</summary>
  private IReadOnlyList<LayoutPlace?> FindAtRuns(IReadOnlyList<IReadOnlyList<LayoutItem>> fixtures)
  {
    // What fits nowhere even alone can't be part of any combination.
    var choices = fixtures.Select(choice => Distinct(choice).Where(item => PlacesFor(item, []).Any(IsAccepted)).ToList()).ToList();
    foreach (var kept in Subsets(fixtures.Count))
    {
      if (kept.Any(index => choices[index].Count == 0)) continue;
      foreach (var items in Combinations(kept.Select(index => choices[index]).ToList()))
        if (PlaceAll(items) is { } places)
        {
          var result = new LayoutPlace?[fixtures.Count];
          for (var index = 0; index < kept.Count; index++) result[kept[index]] = places[index];
          return result;
        }
    }
    return new LayoutPlace?[fixtures.Count];
  }

  #region Combinations

  /// <summary>Drop choices that take the same space as an earlier one: they fit exactly where it does.</summary>
  private static IEnumerable<LayoutItem> Distinct(IReadOnlyList<LayoutItem> choice) =>
    choice.Where((item, index) => !choice.Take(index).Any(item.TakesSameSpace));

  /// <summary>Which fixtures to keep: more before fewer, and among as many those that keep the important ones. Never none.</summary>
  private static IEnumerable<IReadOnlyList<int>> Subsets(int count)
  {
    var all = Enumerable.Range(1, (1 << count) - 1).Select(mask =>
      (IReadOnlyList<int>)Enumerable.Range(0, count).Where(index => (mask >> index & 1) != 0).ToList());
    return all.OrderByDescending(kept => kept.Count).ThenBy(kept => kept.Sum(index => 1 << index));
  }

  /// <summary>One item of each choice, the first ones first, the last fixture changing first.</summary>
  private static IEnumerable<IReadOnlyList<LayoutItem>> Combinations(IReadOnlyList<IReadOnlyList<LayoutItem>> choices)
  {
    var picked = new int[choices.Count];
    while (true)
    {
      yield return picked.Select((pick, index) => choices[index][pick]).ToList();
      var changed = choices.Count - 1;
      while (changed >= 0 && ++picked[changed] == choices[changed].Count) picked[changed--] = 0;
      if (changed < 0) yield break;
    }
  }

  #endregion

  #region Search

  /// <summary>Place all items, the widest first, otherwise in any order; null when they don't fit together or the tries run out.</summary>
  private IReadOnlyList<LayoutPlace>? PlaceAll(IReadOnlyList<LayoutItem> items)
  {
    _tried = 0;
    // The order matters, since a place right beside another exists only after that one.
    foreach (var order in Orders(Enumerable.Range(0, items.Count).OrderByDescending(index => items[index].Width * items[index].Depth).ToList()))
    {
      var placed = new List<LayoutPlace>();
      if (Place(items, order, placed)) return Enumerable.Range(0, items.Count).Select(index => placed[order.ToList().IndexOf(index)]).ToList();
      if (_tried >= _tries) return null;
    }
    return null;
  }

  /// <summary>Place the next item and those after it.</summary>
  private bool Place(IReadOnlyList<LayoutItem> items, IReadOnlyList<int> order, List<LayoutPlace> placed)
  {
    if (placed.Count == order.Count) return true;
    foreach (var place in Ordered(items[order[placed.Count]], placed))
    {
      if (_tried >= _tries) return false;
      if (!placed.All(place.FitsBeside) || !IsAccepted(place)) continue;
      _tried++;
      placed.Add(place);
      if (IsUsable(placed) && Place(items, order, placed)) return true;
      placed.RemoveAt(placed.Count - 1);
    }
    return false;
  }

  /// <summary>All orders of some numbers, the given one first.</summary>
  private static IEnumerable<IReadOnlyList<int>> Orders(IReadOnlyList<int> numbers)
  {
    if (numbers.Count <= 1)
    {
      yield return numbers;
      yield break;
    }
    foreach (var first in numbers)
      foreach (var rest in Orders(numbers.Where(number => number != first).ToList()))
        yield return [first, .. rest];
  }

  /// <summary>Whether everything placed, and whatever has to stay in reach, can be walked to.</summary>
  private bool IsUsable(IReadOnlyList<LayoutPlace> placed)
  {
    var reach = _room.Reach(cell => placed.Any(place => LayoutRoom.Contains(place.Cells, cell)));
    return _room.KeepsAccess(reach) && placed.All(place => place.Front.All(reach.ContainsKey));
  }

  #endregion

  #region Places

  /// <summary>A stretch of wall without a gap or a corner.</summary>
  /// <param name="Wall">Side of its cells the wall is on.</param>
  /// <param name="First">Its first cell.</param>
  /// <param name="Length">Its length in cells.</param>
  /// <param name="From">Where the free wall begins, meters: behind the wall at that end, if there is one.</param>
  /// <param name="To">Where it ends, meters.</param>
  /// <param name="IsFree">Whether it is only a line, without a wall.</param>
  private readonly record struct WallRun(EnMount Wall, LilPoint First, int Length, float From, float To, bool IsFree);

  /// <summary>Whether a side of a cell lies on one of some lines, with floor beyond it and no wall.</summary>
  private static bool IsAtLine(LayoutRoom room, IReadOnlyList<FreeLine> lines, LilPoint cell, EnMount side) => room.WallDepth(cell, side) is null
    && lines.Contains(new FreeLine(DrawnFit.MountAxis(side), WallFrame.Plane(cell, side))) && room.IsFloor(LayoutRoom.Beside(cell, side));

  /// <summary>What things can stand at in a room, by side, then by first cell in the order of its floor.</summary>
  private static IReadOnlyList<WallRun> RunsOf(LayoutRoom room, Func<LilPoint, EnMount, bool> isThere, bool isFree)
  {
    var runs = new List<WallRun>();
    foreach (var wall in WallFrame.Walls)
    {
      var axis = WallFrame.Along(wall);
      var (back, ahead) = axis == EnDimension.X ? (EnMount.XMinus, EnMount.XPlus) : (EnMount.YMinus, EnMount.YPlus);
      foreach (var cell in room.Floor)
      {
        if (!isThere(cell, wall) || GoesOn(cell, back)) continue;
        var last = cell;
        while (GoesOn(last, ahead)) last = LayoutRoom.Beside(last, ahead);
        var (first, end) = (DrawnFit.Get(cell, axis), DrawnFit.Get(last, axis) + 1);
        runs.Add(new WallRun(wall, cell, end - first, first + (room.WallDepth(cell, back) ?? 0f), end - (room.WallDepth(last, ahead) ?? 0f), isFree));
      }

      bool GoesOn(LilPoint from, EnMount toward) => room.WallDepth(from, toward) is null && isThere(LayoutRoom.Beside(from, toward), wall);
    }
    return runs;
  }

  /// <summary>The places of an item beside what is placed, the best first, otherwise in random order.</summary>
  private IEnumerable<LayoutPlace> Ordered(LayoutItem item, IReadOnlyList<LayoutPlace> placed)
  {
    var places = PlacesFor(item, placed);
    _random?.Shuffle(places);
    return places.OrderBy(place => place.IsFree ? 1 : 0).ThenBy(place => item.PrefersCorner && !place.IsInCorner ? 1 : 0)
      .ThenBy(place => item.Rank?.Invoke(place) ?? 0);
  }

  /// <summary>Whether nothing outside the room's shape forbids a place.</summary>
  private bool IsAccepted(LayoutPlace place)
  {
    if (_accepts is null) return true;
    if (!_accepted.TryGetValue(place, out var isAccepted)) _accepted.Add(place, isAccepted = _accepts(place));
    return isAccepted;
  }

  /// <summary>The places of an item beside what is placed, wall by wall.</summary>
  private List<LayoutPlace> PlacesFor(LayoutItem item, IReadOnlyList<LayoutPlace> placed)
  {
    var places = new List<LayoutPlace>();
    foreach (var run in _runs)
    {
      var last = run.To - item.Width;
      var hasMiddlesOnly = _isRegular && item.Width <= 1;
      var starts = hasMiddlesOnly ? new List<float>() : [run.From, last];
      var begin = DrawnFit.Get(run.First, WallFrame.Along(run.Wall));
      for (var cell = begin; cell < begin + run.Length; cell++)
        starts.AddRange(hasMiddlesOnly ? [cell + (1 - item.Width) / 2] : [cell, cell + 1 - item.Width, cell + (1 - item.Width) / 2]);
      foreach (var other in hasMiddlesOnly ? [] : placed)
      {
        var (min, max) = WallFrame.Along(run.Wall) == EnDimension.X ? (other.Drawn.Min.X, other.Drawn.Max.X) : (other.Drawn.Min.Y, other.Drawn.Max.Y);
        starts.AddRange([max, min - item.Width]);
      }

      var used = new List<float>();
      foreach (var start in starts)
      {
        if (start < run.From - MapTolerances.PositionEpsilon || start > last + MapTolerances.PositionEpsilon) continue;
        if (used.Any(other => MathF.Abs(other - start) < MapTolerances.PositionEpsilon)) continue;
        used.Add(start);
        if (PlaceAt(item, run, start) is { } place) places.Add(place);
      }
    }
    return places;
  }

  /// <summary>One place, or null when the room forbids it.</summary>
  private LayoutPlace? PlaceAt(LayoutItem item, WallRun run, float start)
  {
    var key = (item, run.Wall, run.First, start);
    if (_places.TryGetValue(key, out var known)) return known;

    var isInCorner = start <= run.From + MapTolerances.PositionEpsilon || start >= run.To - item.Width - MapTolerances.PositionEpsilon;
    var place = new LayoutPlace(item, run.Wall, WallFrame.Plane(run.First, run.Wall), run.First.Z, start, 0f, isInCorner) { IsFree = run.IsFree };
    var depth = place.Cells.Max(cell => _room.WallDepth(cell, run.Wall) ?? 0f);
    if (depth > 0) place = new LayoutPlace(item, run.Wall, WallFrame.Plane(run.First, run.Wall), run.First.Z, start, depth, isInCorner);
    var fits = place.Cells.All(cell => _room.IsFloor(cell) && !_room.Entries.Contains(cell) && !_room.Kept.Contains(cell))
      && place.Front.All(cell => _room.IsFloor(cell) && !_room.Kept.Contains(cell) && !_room.Held.Contains(cell))
      && !IsWalledOff(place);
    _places.Add(key, fits ? place : null);
    return fits ? place : null;
  }

  /// <summary>Whether a wall runs through what an item covers and keeps clear.</summary>
  private bool IsWalledOff(LayoutPlace place)
  {
    var all = place.Cells.Concat(place.Front).ToList();
    foreach (var cell in all)
      foreach (var side in WallFrame.Walls)
        if (_room.WallDepth(cell, side) is not null && LayoutRoom.Contains(all, LayoutRoom.Beside(cell, side))) return true;
    return false;
  }

  #endregion
}
