using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// The floor of a room as <see cref="FixtureLayout"/> sees it: which cells there are, where the walls stand, and which cells must stay
/// free. It knows nothing of the map, so a room that doesn't exist yet can be laid out as well.
/// </summary>
internal sealed class LayoutRoom
{
  /// <summary>How far each wall reaches into the room, by cell and side; no entry where there is no wall.</summary>
  private readonly Dictionary<(LilPoint Cell, EnMount Side), float> _walls = [];

  /// <summary>The floor cells, for lookup.</summary>
  private readonly HashSet<LilPoint> _floor;

  /// <summary>Where the player comes from: all of these at once; null for the first free entry.</summary>
  private readonly IReadOnlyList<LilPoint>? _sources;

  /// <summary>The entries that have to stay in reach.</summary>
  private IReadOnlyList<LilPoint> _joined;

  /// <summary>Describe a room.</summary>
  /// <param name="floor">Its floor cells, in a fixed order.</param>
  /// <param name="wallDepth">How far the wall at a side of a cell reaches into the room, meters; null where there is none.</param>
  /// <param name="entries">The floor cells inside its doors; nothing may stand there. The first is where the player comes from.</param>
  /// <param name="sources">Entries that are joined outside the room, so the player may come from any of them; null when that isn't known.</param>
  public LayoutRoom(IReadOnlyList<LilPoint> floor, Func<LilPoint, EnMount, float?> wallDepth, IReadOnlyList<LilPoint> entries,
    IReadOnlyList<LilPoint>? sources = null)
  {
    _sources = sources;
    (Floor, Entries, _joined, _floor) = (floor, entries, entries, [.. floor]);
    foreach (var cell in floor)
      foreach (var side in WallFrame.Walls)
        if (wallDepth(cell, side) is { } depth) _walls.Add((cell, side), depth);
  }

  /// <summary>The floor cells.</summary>
  public IReadOnlyList<LilPoint> Floor { get; }

  /// <summary>The floor cells inside the doors.</summary>
  public IReadOnlyList<LilPoint> Entries { get; }

  /// <summary>Cells nobody can walk through: something stands there, or will.</summary>
  public HashSet<LilPoint> Held { get; } = [];

  /// <summary>Cells kept for something else: nothing may stand there or ask for them to be clear.</summary>
  public HashSet<LilPoint> Kept { get; } = [];

  /// <summary>Cells that lead through a large room: nothing at all may be kept or put there. Empty in an ordinary room.</summary>
  public HashSet<LilPoint> Lanes { get; } = [];

  /// <summary>Groups of cells of which one each has to stay in reach of the entries, such as those around a thing to be used.</summary>
  public List<IReadOnlyList<LilPoint>> Reachable { get; } = [];

  /// <summary>Whether a cell belongs to the floor.</summary>
  /// <param name="cell">Any cell.</param>
  /// <returns>True when it does.</returns>
  public bool IsFloor(LilPoint cell) => _floor.Contains(cell);

  /// <summary>How far the wall at a side of a cell reaches into the room, meters.</summary>
  /// <param name="cell">A floor cell.</param>
  /// <param name="side">The side.</param>
  /// <returns>The depth; null where there is no wall.</returns>
  public float? WallDepth(LilPoint cell, EnMount side) => _walls.TryGetValue((cell, side), out var depth) ? depth : null;

  /// <summary>
  /// The cells that can be reached from where the player comes from, or from the first free cell without entries, over floor nobody holds.
  /// </summary>
  /// <param name="alsoHeld">Further cells that are held; none when null.</param>
  /// <returns>Steps to each reached cell, 0 for the first.</returns>
  public Dictionary<LilPoint, int> Reach(Func<LilPoint, bool>? alsoHeld = null)
  {
    var steps = new Dictionary<LilPoint, int>();
    var open = new Queue<LilPoint>();
    foreach (var first in Firsts())
      if (steps.TryAdd(first, 0)) open.Enqueue(first);
    while (open.Count > 0)
    {
      var cell = open.Dequeue();
      foreach (var side in WallFrame.Walls)
      {
        var next = Beside(cell, side);
        if (!IsFree(next) || steps.ContainsKey(next) || _walls.ContainsKey((cell, side))) continue;
        steps.Add(next, steps[cell] + 1);
        open.Enqueue(next);
      }
    }
    return steps;

    bool IsFree(LilPoint cell) => _floor.Contains(cell) && !Held.Contains(cell) && alsoHeld?.Invoke(cell) != true;

    IEnumerable<LilPoint> Firsts() => _sources is not null ? _sources.Where(IsFree) : (Entries.Count > 0 ? Entries : Floor).Where(IsFree).Take(1);
  }

  /// <summary>
  /// Give up on what can't be reached even now, such as a door to a part of the room without a way there, so that it doesn't keep
  /// everything else from being placed.
  /// </summary>
  public void ForgetUnreachable()
  {
    var reach = Reach();
    _joined = _joined.Where(reach.ContainsKey).ToArray();
    Reachable.RemoveAll(group => !AnyIn(group, reach));
  }

  /// <summary>Whether all entries and one cell of every group in <see cref="Reachable"/> stay in reach.</summary>
  /// <param name="reach">What can be reached (<see cref="Reach"/>).</param>
  /// <returns>True when they do.</returns>
  public bool KeepsAccess(Dictionary<LilPoint, int> reach)
  {
    foreach (var entry in _joined)
      if (!reach.ContainsKey(entry)) return false;
    foreach (var group in Reachable)
      if (!AnyIn(group, reach)) return false;
    return true;
  }

  /// <summary>The cell beside another.</summary>
  /// <param name="cell">The cell.</param>
  /// <param name="side">A wall side of it.</param>
  /// <returns>The cell beyond that side.</returns>
  public static LilPoint Beside(LilPoint cell, EnMount side) => cell.Move(DrawnFit.MountAxis(side), DrawnFit.IsPositive(side) ? 1 : -1);

  /// <summary>Whether a short list holds a cell.</summary>
  /// <param name="cells">The list.</param>
  /// <param name="cell">The cell.</param>
  /// <returns>True when it does.</returns>
  public static bool Contains(IReadOnlyList<LilPoint> cells, LilPoint cell)
  {
    for (var index = 0; index < cells.Count; index++)
      if (cells[index] == cell) return true;
    return false;
  }

  /// <summary>Whether one of the cells was reached.</summary>
  private static bool AnyIn(IReadOnlyList<LilPoint> cells, Dictionary<LilPoint, int> reach)
  {
    foreach (var cell in cells)
      if (reach.ContainsKey(cell)) return true;
    return false;
  }
}
