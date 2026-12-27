using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="FixtureLayout"/> on rooms made of cells alone, with the sizes of real sanitary ware.</summary>
public sealed class FixtureLayoutTests
{
  /// <summary>Half of an outer and of an inner wall, meters.</summary>
  private const float Outer = 0.15f, Inner = 0.06f;

  /// <summary>Tries per combination.</summary>
  private const int Tries = 3000;

  /// <summary>Sanitary ware.</summary>
  private static readonly LayoutItem Toilet = Item("toilet", 0.4f, 0.7f), Sink = Item("sink", 0.6f, 0.45f), Basin = Item("basin", 0.36f, 0.3f),
    Tub = Item("tub", 1.7f, 0.75f), Shower = Item("shower", 0.8f, 0.8f);

  /// <summary>An item that keeps the cells in front of it clear, as the catalog's do.</summary>
  private static LayoutItem Item(string key, float width, float depth)
  {
    var (half, front) = (width / 2, 1 - depth / 2);
    return new LayoutItem(key, new(new Vector3(-half, -depth / 2, 0), new Vector3(half, depth / 2, 0.8f)),
      [new(new Vector3(-half, front + 0.15f, 0.15f), new Vector3(half, front + 0.85f, 0.85f))]);
  }

  /// <summary>A room of some cells: outer walls on the low sides, inner ones on the others.</summary>
  private static LayoutRoom Room(IReadOnlyList<LilPoint> floor, params LilPoint[] doors) => new(floor,
    (cell, side) => floor.Contains(LayoutRoom.Beside(cell, side)) ? null : side is EnMount.XMinus or EnMount.YMinus ? Outer : Inner, doors);

  /// <summary>The cells of a box room.</summary>
  private static LilPoint[] Box(int sizeX, int sizeY) => new LilBox(default, new LilPoint(sizeX, sizeY, 1)).Cells().ToArray();

  /// <summary>Lay out fixtures, each with its choices, and check that the result can be used.</summary>
  private static IReadOnlyList<LayoutPlace?> Find(LayoutRoom room, IReadOnlyList<IReadOnlyList<LayoutItem>> fixtures, long? seed = null, int tries = Tries,
    Func<LayoutPlace, bool>? accepts = null)
  {
    var places = new FixtureLayout(room, tries, seed is { } value ? new SeededRandom(value) : null, accepts).Find(fixtures);
    Assert.Equal(fixtures.Count, places.Count);
    var found = places.OfType<LayoutPlace>().ToList();
    var reach = room.Reach(cell => found.Any(place => place.Cells.Contains(cell)));
    foreach (var place in found)
    {
      Assert.All(place.Cells, cell => Assert.True(room.IsFloor(cell) && !room.Entries.Contains(cell) && !room.Kept.Contains(cell),
        $"{place.Item.Key} at {cell}."));
      Assert.All(place.Front, cell => Assert.True(reach.ContainsKey(cell) && !room.Kept.Contains(cell), $"{place.Item.Key} can't be used from {cell}."));
      Assert.True(found.All(other => other == place || place.FitsBeside(other)), $"{place.Item.Key} overlaps another.");
      foreach (var cell in place.Cells) CheckWalls(place, cell);
    }
    Assert.All(room.Entries, entry => Assert.True(reach.ContainsKey(entry), $"The door at {entry} is cut off."));
    return places;

    // Nothing is drawn into a wall beside or behind it.
    void CheckWalls(LayoutPlace place, LilPoint cell)
    {
      const float epsilon = 1e-3f;
      var (min, max) = place.Drawn;
      float Depth(EnMount side) => (room.WallDepth(cell, side) ?? -9) - epsilon;
      Assert.True(min.X >= cell.X + Depth(EnMount.XMinus) && min.Y >= cell.Y + Depth(EnMount.YMinus)
        && max.X <= cell.X + 1 - Depth(EnMount.XPlus) && max.Y <= cell.Y + 1 - Depth(EnMount.YPlus),
        $"{place.Item.Key} is drawn into a wall of {cell}.");
    }
  }

  /// <summary>Keys of the items placed, "-" for none.</summary>
  private static string Keys(IReadOnlyList<LayoutPlace?> places) => string.Join(" ", places.Select(place => place?.Item.Key ?? "-"));

  #region What fits

  [Fact]
  public void Find_InSmallRooms_FindsAllWhereverTheDoorIs()
  {
    // Arrange: The smallest rooms that hold each set.
    (int X, int Y, LayoutItem[] Items)[] cases =
    [
      (1, 2, [Toilet, Basin]), (2, 2, [Toilet, Basin, Shower]), (2, 3, [Toilet, Basin, Tub]), (3, 3, [Toilet, Sink, Tub]),
    ];
    foreach (var (x, y, items) in cases)
      foreach (var (sizeX, sizeY) in new[] { (x, y), (y, x) })
        foreach (var door in Box(sizeX, sizeY).Where(cell => cell.X == 0 || cell.Y == 0 || cell.X == sizeX - 1 || cell.Y == sizeY - 1))
          for (var seed = -1; seed < 8; seed++)
          {
            // Act: Lay them out, in a fixed order and in random ones.
            var places = Find(Room(Box(sizeX, sizeY), door), items.Select(item => new[] { item }).ToArray(), seed < 0 ? null : seed);

            // Assert: Everything has a place.
            Assert.True(places.All(place => place is not null), $"{sizeX} x {sizeY}, door {door}, seed {seed}: {Keys(places)}.");
          }
  }

  [Fact]
  public void Find_WhenTheFirstChoiceDoesNotFit_TakesAnother()
  {
    // Act: A sink or a basin, in a room for the wide one and in one without.
    var (large, small) = (Find(Room(Box(3, 3), new LilPoint(0, 0, 0)), [[Toilet], [Sink, Basin]]),
      Find(Room(Box(1, 2), new LilPoint(0, 0, 0)), [[Toilet], [Sink, Basin]]));

    // Assert: The first choice wherever it fits.
    Assert.Equal(("toilet sink", "toilet basin"), (Keys(large), Keys(small)));
  }

  [Fact]
  public void Find_WhenNotAllFit_LeavesOutTheLeastImportant()
  {
    // Act: Too much for one free cell; the same in another order; then one that fits nowhere, though it comes first.
    var room = Room(Box(1, 2), new LilPoint(0, 0, 0));
    var (first, second, third) = (Find(room, [[Toilet], [Sink], [Basin]]), Find(room, [[Sink], [Toilet], [Shower]]), Find(room, [[Tub], [Toilet], [Basin]]));

    // Assert: As many as possible stay, and among as many the first ones.
    Assert.Equal(("toilet - basin", "sink - -", "- toilet basin"), (Keys(first), Keys(second), Keys(third)));
  }

  [Fact]
  public void Find_WithoutRoomOrChoice_LeavesAllOut()
  {
    // Act: Only the door's cell; no floor; nothing to choose from; nothing at all.
    var one = Find(Room(Box(1, 1), new LilPoint(0, 0, 0)), [[Toilet], [Basin]]);
    var none = new FixtureLayout(Room([]), Tries).Find([[Toilet]]);
    var empty = Find(Room(Box(3, 3)), [[], [Toilet]]);

    // Assert: No places, but one entry each.
    Assert.Equal(("- -", "-", "- toilet"), (Keys(one), Keys(none), Keys(empty)));
    Assert.Empty(new FixtureLayout(Room(Box(2, 2)), Tries).Find([]));
  }

  [Fact]
  public void Find_InOddShapes_StaysOnTheFloor()
  {
    // Arrange: An L, a U, and a room with a pillar in its middle.
    LilPoint[][] shapes =
    [
      [.. Box(4, 4).Where(cell => cell.X < 2 || cell.Y < 2)],
      [.. Box(3, 4).Where(cell => cell.X != 1 || cell.Y == 0)], [.. Box(5, 5).Where(cell => cell != new LilPoint(2, 2, 0))],
    ];
    foreach (var floor in shapes)
      for (var seed = 0; seed < 20; seed++)
      {
        // Act: Lay out a WC; Find checks each place against the floor.
        var places = Find(Room(floor, floor[0]), [[Toilet], [Basin]], seed);

        // Assert: Both fit.
        Assert.DoesNotContain(null, places);
      }
  }

  [Fact]
  public void Find_WithAWallThroughTheRoom_PutsNothingAcross()
  {
    // Arrange: 2 x 3 cells with a free-standing wall between X = 0 and X = 1 on the two far rows.
    var floor = Box(2, 3);
    var room = new LayoutRoom(floor, DepthAt, [new LilPoint(0, 0, 0)]);
    float? DepthAt(LilPoint cell, EnMount side) =>
      !floor.Contains(LayoutRoom.Beside(cell, side)) || (cell.Y > 0 && side == (cell.X == 0 ? EnMount.XPlus : EnMount.XMinus)) ? Inner : null;

    for (var seed = 0; seed < 20; seed++)
    {
      // Act: Along the outer walls the tub would fit, but what it keeps clear lies beyond the wall.
      var places = Find(room, [[Tub], [Shower]], seed);

      // Assert: No tub, and what the shower covers and keeps clear is on one side.
      Assert.Equal("- shower", Keys(places));
      var cells = places[1]!.Cells.Concat(places[1]!.Front).Where(cell => cell.Y > 0).ToList();
      Assert.True(cells.Select(cell => cell.X).Distinct().Count() <= 1, $"Seed {seed}: {string.Join(", ", cells)}.");
    }
  }

  [Fact]
  public void Find_WhereTheWallsDoNotSuffice_UsesLines()
  {
    // Arrange: A room without any walls, and one where the walls have room for all; a line through the middle of each.
    var floor = Box(4, 4);
    var open = new LayoutRoom(floor, (_, _) => null, [new LilPoint(0, 0, 0)]);
    FreeLine[] lines = [new(EnDimension.Y, 2)];
    for (var seed = 0; seed < 20; seed++)
    {
      // Act: Lay out a WC in both.
      var free = new FixtureLayout(open, Tries, new SeededRandom(seed), lines: lines).Find([[Toilet], [Basin]]);
      var walled = new FixtureLayout(Room(floor, new LilPoint(0, 0, 0)), Tries, new SeededRandom(seed), lines: lines).Find([[Toilet], [Basin]]);

      // Assert: Backs on the line, or on the walls.
      Assert.All(free, place => Assert.True(place is { IsFree: true, Wall: EnMount.YMinus or EnMount.YPlus }
        && place.Cells.All(cell => cell.Y == (place.Wall == EnMount.YMinus ? 2 : 1)), $"Seed {seed}."));
      Assert.All(walled, place => Assert.True(place is { IsFree: false }, $"Seed {seed}."));
    }

    // Assert: Without a line there is no place at all.
    Assert.Equal("- -", Keys(new FixtureLayout(open, Tries).Find([[Toilet], [Basin]])));
  }

  [Fact]
  public void Find_WithLines_StillUsesTheWallsFirst()
  {
    // Arrange: A room with a wall behind one cell only, which has space for one thing.
    var room = new LayoutRoom(Box(4, 4), (cell, side) => cell == new LilPoint(3, 0, 0) && side == EnMount.YMinus ? 0.1f : null, [new LilPoint(0, 0, 0)]);
    for (var seed = 0; seed < 20; seed++)
    {
      // Act/Assert: Two things; one of them stands there.
      var places = new FixtureLayout(room, Tries, new SeededRandom(seed), lines: [new(EnDimension.Y, 2)]).Find([[Shower], [Sink]]);
      Assert.Equal(1, places.Count(place => place is { IsFree: false }));
    }
  }

  [Fact]
  public void Find_InEvenRows_UsesTheMiddleOfCells()
  {
    // Act: Things narrower than a cell, and one that is wider.
    var room = Room(Box(4, 4), new LilPoint(0, 0, 0));
    var places = new FixtureLayout(room, Tries, isRegular: true).Find([[Toilet], [Basin], [Tub]]);

    // Assert: The narrow ones in the middle, the wide one has a place all the same.
    Assert.DoesNotContain(null, places);
    foreach (var place in places.Take(2))
    {
      var middle = WallFrame.Along(place!.Wall) == EnDimension.X ? place.Position.X : place.Position.Y;
      Assert.Equal(0.5f, middle - MathF.Floor(middle), 1e-4f);
    }
  }

  #endregion

  #region Limits and wishes

  [Fact]
  public void Find_RespectsKeptAndHeldCells()
  {
    for (var seed = 0; seed < 30; seed++)
    {
      // Arrange: A kept cell, a held one, and a cell that has to stay in reach.
      var room = Room(Box(3, 3), new LilPoint(0, 0, 0));
      room.Kept.Add(new LilPoint(2, 0, 0));
      room.Held.Add(new LilPoint(2, 0, 0));
      room.Reachable.Add([new LilPoint(2, 2, 0)]);

      // Act: Find checks the kept cell.
      var places = Find(room, [[Toilet], [Basin]], seed);

      // Assert: The way to that cell is open.
      Assert.True(room.KeepsAccess(room.Reach(cell => places.Any(place => place?.Cells.Contains(cell) == true))), $"Seed {seed}: the cell is cut off.");
    }
  }

  [Fact]
  public void Find_GivesUpAfterItsTries()
  {
    // Act: With a single try only one thing can be placed at a time; one more combination each has its own.
    var places = Find(Room(Box(3, 3), new LilPoint(0, 0, 0)), [[Toilet], [Basin], [Shower]], tries: 1);

    // Assert: Fewer things rather than none.
    Assert.Equal("toilet - -", Keys(places));
  }

  [Fact]
  public void Find_AsksForPlacesOnlyWhenNeeded_AndOnce()
  {
    // Arrange: Refuse everything on one wall.
    var asked = new List<LayoutPlace>();
    bool Accepts(LayoutPlace place)
    {
      asked.Add(place);
      return place.Wall != EnMount.XMinus;
    }

    for (var seed = 0; seed < 20; seed++)
    {
      // Act: Lay out a WC.
      asked.Clear();
      var places = Find(Room(Box(3, 3), new LilPoint(0, 0, 0)), [[Toilet], [Basin]], seed, accepts: Accepts);

      // Assert: Both elsewhere; no place asked for twice.
      Assert.All(places, place => Assert.True(place is not null && place.Wall != EnMount.XMinus, $"Seed {seed}."));
      Assert.Equal(asked.Count, asked.Distinct().Count());
    }

    // Assert: Refusing all leaves all out.
    Assert.Equal("- -", Keys(Find(Room(Box(3, 3)), [[Toilet], [Basin]], accepts: _ => false)));
  }

  [Fact]
  public void Find_PrefersCornersAndRanks()
  {
    var walls = new HashSet<EnMount>();
    for (var seed = 0; seed < 40; seed++)
    {
      // Act: One thing that likes corners, one that likes a wall, one that likes nothing.
      var room = Room(Box(5, 5), new LilPoint(2, 0, 0));
      var corner = Find(room, [[Shower with { PrefersCorner = true }]], seed)[0]!;
      var ranked = Find(room, [[Toilet with { Rank = place => place.Wall == EnMount.YPlus ? 0 : 1 }]], seed)[0]!;
      walls.Add(Find(room, [[Toilet]], seed)[0]!.Wall);

      // Assert: Each has its wish.
      Assert.True(corner.IsInCorner, $"Seed {seed}: the shower stands at {corner.Drawn}.");
      Assert.Equal(EnMount.YPlus, ranked.Wall);
    }

    // Assert: Without a wish any wall will do.
    Assert.Equal(4, walls.Count);
  }

  [Fact]
  public void Find_WithTheSameSeed_FindsTheSame()
  {
    // Act: Twice with a seed, and twice without.
    LayoutItem[][] items = [[Toilet], [Sink, Basin], [Tub, Shower]];
    string Text(long? seed) => string.Join("; ", Find(Room(Box(3, 4), new LilPoint(1, 0, 0)), items, seed)
      .Select(place => $"{place?.Item.Key} {place?.Position} {place?.Wall}"));

    // Assert: Equal; seeds differ.
    Assert.Equal((Text(3), Text(null)), (Text(3), Text(null)));
    Assert.True(Enumerable.Range(0, 10).Select(seed => Text(seed)).Distinct().Count() > 5, "Seeds hardly matter.");
  }

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: No room, no tries, no fixtures.
    Assert.Throws<ArgumentNullException>(() => new FixtureLayout(null!, Tries));
    Assert.Throws<ArgumentOutOfRangeException>(() => new FixtureLayout(Room(Box(2, 2)), 0));
    Assert.Throws<ArgumentNullException>(() => new FixtureLayout(Room(Box(2, 2)), Tries).Find(null!));
  }

  #endregion
}
