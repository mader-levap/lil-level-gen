using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="AreaLooks"/>: which pieces of a map share a look.</summary>
public sealed class AreaLooksTests
{
  /// <summary>Number of rooms of <see cref="Building"/>, and their length in cells.</summary>
  private const int Rooms = 8, RoomLength = 3;

  /// <summary>Degeneration at which everything has decayed.</summary>
  private const float Full = 100f;

  /// <summary>A catalog whose half panels have several looks, and that has no two-sided panels for walls.</summary>
  private static Catalog Looks(EnVariantScope scope) =>
    new Catalog().AddLooks(scope, Catalog.Half).ChangeWalls(walls => walls with { TwoSided = null });

  /// <summary>A row of rooms along X in one building, with free void before their wall on plane Y = 0.</summary>
  private static ThemePlan Building(Catalog catalog, string? subtheme = null, float? degeneration = null, float? roomDegeneration = null)
  {
    var plan = new ThemePlan(catalog.Create());
    var root = plan.Area(new LilBox(new LilPoint(0, 4, 0), new LilPoint(Rooms * RoomLength, 1, 2)), degeneration: degeneration);
    // The subtheme is set by a flat between the building and its rooms.
    var flat = subtheme is null ? root : plan.Area(new LilBox(new LilPoint(0, 5, 0), new LilPoint(1, 1, 1)), theme: null, subtheme: subtheme, parent: root);
    for (var room = 0; room < Rooms; room++)
      plan.Area(new LilBox(new LilPoint(room * RoomLength, 0, 0), new LilPoint(RoomLength, 4, 2)), theme: null, parent: flat, degeneration: roomDegeneration);
    return plan.Fill(EnDimension.Y, 0, 0, 0, Rooms * RoomLength, 2, plan.Wall);
  }

  /// <summary>Looks of the panels on one side of the wall, room by room.</summary>
  private static int[][] LooksOf(ThemePlan plan, EnFaceSide side) => Enumerable.Range(0, Rooms).Select(room =>
    (from u in Enumerable.Range(room * RoomLength, RoomLength)
      from v in new[] { 0, 1 }
      select Assert.Single(plan.Panels(EnDimension.Y, 0, u, v), panel => SpanOf(panel).Side == side).Variant).ToArray()).ToArray();

  [Theory]
  [InlineData(null)]
  [InlineData(Catalog.Flat)]
  public void RoomsLookDifferentInside_AndTheirFacadeTheSame(string? subtheme)
  {
    // Act: A building, with and without a subtheme for a part of it.
    var plan = Building(Looks(EnVariantScope.Area), subtheme).Realize();
    var (inside, outside) = (LooksOf(plan, EnFaceSide.B), LooksOf(plan, EnFaceSide.A));

    // Assert: One look per room; not the same in all.
    Assert.All(inside, room => Assert.Single(room.Distinct()));
    Assert.True(inside.Select(room => room[0]).Distinct().Count() > 1, "All rooms look the same.");

    // Assert: One look for the whole facade.
    Assert.Single(outside.SelectMany(room => room).Distinct());
  }

  [Fact]
  public void LooksPerPiece_VaryInsideARoom_AndStayWhenOthersAreRedone()
  {
    // Arrange: Panels that draw their looks one by one, realized.
    var plan = Building(Looks(EnVariantScope.Piece)).Realize();
    var before = LooksOf(plan, EnFaceSide.B);
    Assert.True(before[0].Distinct().Count() > 1, "The panels of a room all look the same.");

    // Act: Take one panel out, realize, put it back, realize.
    plan.Fill(EnDimension.Y, 0, 1, 0, 1, 1, 0).RealizeAndCompare();
    plan.Fill(EnDimension.Y, 0, 1, 0, 1, 1, plan.Wall).RealizeAndCompare();

    // Assert: All as before, the new one too.
    Assert.Equal(before, LooksOf(plan, EnFaceSide.B));
  }

  [Fact]
  public void PristineRoomInADecayedBuilding_LooksNew_WithAWornFacade()
  {
    // Arrange: Half panels with a rare worn look that degeneration makes almost certain.
    var catalog = Looks(EnVariantScope.Area);
    catalog.Change(Catalog.Half, half => half with { Variants = [new ThmVariant { Weight = 0.01f, Tags = ["w.worn"] }] });
    catalog.Degeneration = new ThmDegeneration
    {
      FullDegeneration = Full, Context = new ThmContext { Prefer = new Dictionary<string, float> { ["w.worn"] = 1_000_000f } },
    };

    // Act: Rooms kept pristine in a decayed building, and rooms as decayed as it.
    var pristine = Building(catalog, degeneration: Full, roomDegeneration: 0).Realize();
    var decayed = Building(catalog, degeneration: Full).Realize();

    // Assert: Only the rooms differ. The lowest weight there is still gives a pristine room the worn look in one of 100 cases.
    var worn = LooksOf(pristine, EnFaceSide.B).Count(room => room[0] == 1);
    Assert.True(worn < Rooms / 2, $"{worn} of {Rooms} pristine rooms look worn.");
    Assert.All(LooksOf(decayed, EnFaceSide.B), room => Assert.Equal(1, room[0]));
    Assert.All(LooksOf(pristine, EnFaceSide.A), room => Assert.Equal(1, room[0]));
  }

  [Fact]
  public void DoorsPartsHaveItsLook_UnlessDegenerationMakesThemDiffer()
  {
    // Arrange: Doors that draw their looks one by one, with a lining and a leaf that have the same looks.
    var catalog = Looks(EnVariantScope.Area).AddLooks(EnVariantScope.Piece, Catalog.WideDoor, Catalog.WideLining, Catalog.WideLeaf);
    catalog.Degeneration = catalog.Degeneration with { FullDegeneration = Full, ComponentMismatch = 1f };
    (int Door, int Lining, int Leaf)[] Doors(float degeneration)
    {
      var plan = Building(catalog, degeneration: degeneration);
      var ids = Enumerable.Range(0, Rooms).SelectMany(room => new[] { 0, 2 }.Select(at => plan.Open(
        new LilFaceRect(EnDimension.Y, 0, room * RoomLength + at, 0, 1, 2),
        change: spec => spec with { Asset = Catalog.WideDoor, Inset = new LilInset(0.1f, 0.1f, 0.1f, 0.2f) }))).ToArray();
      plan.RealizeAndCompare();
      return ids.Select(id => (PartOf(plan.Map, id, Catalog.WideDoor).Variant, PartOf(plan.Map, id, Catalog.WideLining).Variant,
        PartOf(plan.Map, id, Catalog.WideLeaf).Variant)).ToArray();
    }

    // Act: Pristine and decayed.
    var (pristine, decayed) = (Doors(0), Doors(Full));

    // Assert: Doors differ from each other, but match their parts while pristine.
    Assert.True(pristine.Select(door => door.Door).Distinct().Count() > 1, "All doors look the same.");
    Assert.All(pristine, door => Assert.True(door.Lining == door.Door && door.Leaf == door.Door, $"{door} should match."));

    // Assert: Decayed, some linings and leaves differ, not always together.
    Assert.Contains(decayed, door => door.Lining != door.Door);
    Assert.Contains(decayed, door => door.Leaf != door.Door && door.Leaf != door.Lining);
  }

  [Theory]
  [InlineData(EnAlternativeScope.Opening, 0f)]
  [InlineData(EnAlternativeScope.Unit, 0f)]
  [InlineData(EnAlternativeScope.Unit, Full)]
  public void AlternativesOfALeaf_DifferByDoor_OrAreSharedByAFlat(EnAlternativeScope scope, float degeneration)
  {
    // Arrange: Doors in all rooms of a flat, whose leaf has an alternative.
    const string other = "tests.wide.leaf.other";
    var catalog = Looks(EnVariantScope.Area);
    catalog.Assets[other] = catalog.Assets[Catalog.WideLeaf];
    catalog.Change(Catalog.WideDoor, door => door with
    {
      Components = [.. door.Components.Select(part => part.Moves ? part with { Alternatives = [new ThmAlternative { Asset = other }], AlternativeScope = scope } : part)],
    });
    catalog.Degeneration = catalog.Degeneration with { FullDegeneration = Full, ComponentMismatch = 1f };
    var plan = Building(catalog, Catalog.Flat, degeneration);
    var ids = Enumerable.Range(0, Rooms).SelectMany(room => new[] { 0, 2 }.Select(at => plan.Open(
      new LilFaceRect(EnDimension.Y, 0, room * RoomLength + at, 0, 1, 2),
      change: spec => spec with { Asset = Catalog.WideDoor, Inset = new LilInset(0.1f, 0.1f, 0.1f, 0.2f) }))).ToArray();

    // Act: Realize.
    plan.RealizeAndCompare();

    // Assert: Every door has one leaf, at the same place whichever it is.
    var leaves = ids.Select(id => Assert.Single(PiecesOfOpening(plan.Map, id), piece => plan.KeyOf(piece) is other or Catalog.WideLeaf)).ToArray();
    Assert.Single(leaves.Select(leaf => (leaf.Position.Y, leaf.Position.Z, leaf.Rotation, leaf.Scale)).Distinct());

    // Assert: One for the whole flat only when it shares them and nothing has decayed.
    Assert.Equal(scope == EnAlternativeScope.Unit && degeneration == 0 ? 1 : 2, leaves.Select(plan.KeyOf).Distinct().Count());
  }

  [Fact]
  public void PartsOfARow_HaveTheLookOfTheRowsAsset_OrTheBaseLookWithoutIt()
  {
    // Arrange: A row of three windows in each room; the asset, two parts and a twin have looks, the right part has none.
    foreach (var isMirrored in new[] { false, true })
    {
      var catalog = new Catalog().AddLooks(EnVariantScope.Area, Catalog.RowWindow, Catalog.RowLeft, Catalog.RowMiddle, Catalog.RowLeftTwin, Catalog.RowMiddleTwin);
      var plan = Building(catalog);
      var looks = new HashSet<int>();
      for (var room = 0; room < Rooms; room++)
      {
        var ids = Enumerable.Range(0, RoomLength).Select(at => plan.Open(new LilFaceRect(EnDimension.Y, 0, room * RoomLength + at, 1, 1, 1),
          EnOpeningKind.Window, spec => spec with
          {
            Asset = Catalog.RowWindow, Mirrored = isMirrored, Front = EnFaceSide.B, Inset = new LilInset(0.05f, 0.05f, 0.05f, 0.05f),
          })).ToArray();
        plan.Join(ids[0], ids[1]);
        plan.Join(ids[1], ids[2]);
      }

      // Act: Realize.
      plan.RealizeAndCompare();

      // Assert: The parts with looks share the row's; the one without has the base look.
      for (var room = 0; room < Rooms; room++)
      {
        var models = Enumerable.Range(1 + room * RoomLength, RoomLength).Select(id => ModelOf(plan.Map, id)).ToDictionary(plan.KeyOf, piece => piece.Variant);
        var (left, middle, right) = isMirrored
          ? (Catalog.RowLeftTwin, Catalog.RowMiddleTwin, Catalog.RowRightTwin)
          : (Catalog.RowLeft, Catalog.RowMiddle, Catalog.RowRight);
        Assert.True(models[left] == models[middle], $"Room {room}: looks {models[left]} and {models[middle]}.");
        Assert.Equal(0, models[right]);
        looks.Add(models[left]);
      }
      Assert.True(looks.Count > 1, "All rows look the same.");
    }
  }

  [Fact]
  public void Map_BuiltInAnotherOrder_LooksTheSame()
  {
    // Arrange: A building with looks per area and per piece, realized at once and wall by wall from the far end.
    var catalog = Looks(EnVariantScope.Piece).AddLooks(EnVariantScope.Area, Catalog.Fill);
    var whole = Building(catalog).Realize();
    var gradual = Building(catalog).Fill(EnDimension.Y, 0, 0, 0, Rooms * RoomLength, 2, 0);
    for (var u = Rooms * RoomLength - 1; u >= 0; u--) gradual.Fill(EnDimension.Y, 0, u, 0, 1, 2, gradual.Wall).Realize();

    // Act/Assert: The same looks.
    foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B }) Assert.Equal(LooksOf(whole, side), LooksOf(gradual, side));
  }
}
