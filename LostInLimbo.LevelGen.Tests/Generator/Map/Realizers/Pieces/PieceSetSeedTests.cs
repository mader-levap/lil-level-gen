using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="PieceContext.SetSeedOf"/>: which pieces get a <see cref="LilPiece.SetSeed"/>, and which share it.</summary>
public sealed class PieceSetSeedTests
{
  /// <summary>Keys of entities: two kinds of mats with the same color set, a towel with another, and a box without any.</summary>
  private const string Mat = "test.mat", RoundMat = "test.mat.round", Towel = "test.towel", Box = "test.box";

  /// <summary>Materials with color sets, and the sets.</summary>
  private const string Terry = "test.terry", Linen = "test.linen", MatColors = "mats", TowelColors = "towels";

  /// <summary>Number of rooms, and of things of each kind in them.</summary>
  private const int Rooms = 24, Things = 3;

  /// <summary>The kinds of things in each room.</summary>
  private static readonly string[] Kinds = [Mat, RoundMat, Towel, Box];

  /// <summary>A catalog with the entities above.</summary>
  private static Catalog NewCatalog(EnVariantScope scope = EnVariantScope.Area)
  {
    var catalog = new Catalog();
    catalog.ColorSets[MatColors] = catalog.ColorSets[TowelColors] =
      [new ThmColor { Color = "#000001" }, new ThmColor { Color = "#000002" }, new ThmColor { Color = "#000003" }];
    catalog.ColorSetMaterials[Terry] = MatColors;
    catalog.ColorSetMaterials[Linen] = TowelColors;
    foreach (var (key, material) in new[] { (Mat, Terry), (RoundMat, Terry), (Towel, Linen), (Box, DebugMaterials.DoorFrame) })
      catalog.Assets[key] = catalog.Assets[DebugKeys.LampCeiling] with { MaterialSlots = DebugMaterials.Fixed(material), VariantScope = scope };
    return catalog;
  }

  /// <summary>Rooms in a row, each with things of every kind, realized.</summary>
  private static (ThemePlan Plan, ThmCatalog Catalog) Furnished(EnVariantScope scope)
  {
    var catalog = NewCatalog(scope).Create();
    var plan = new ThemePlan(catalog);
    var types = Kinds.Select(key => plan.Editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = key, Box = new(new(-0.2f, -0.2f, 0), new(0.2f, 0.2f, 0.1f)), Occupancy = EnOccupancy.Body,
    })).ToArray();
    for (var room = 0; room < Rooms; room++)
    {
      plan.Area(new LilBox(new LilPoint(0, room * Kinds.Length, 0), new LilPoint(Things, Kinds.Length, 2)));
      for (var kind = 0; kind < Kinds.Length; kind++)
        for (var thing = 0; thing < Things; thing++)
        {
          var cell = new LilPoint(thing, room * Kinds.Length + kind, 0);
          plan.Editor.AddEntity(new LilEntitySpec
          {
            Kind = EnEntityKind.Prop, Type = types[kind], SpaceId = 1, Position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, 0), Anchor = cell,
            Mount = EnMount.None, Rotation = Quaternion.Identity,
          });
        }
    }
    plan.RealizeAndCompare();
    return (plan, catalog);
  }

  /// <summary>Put one thing into the cell at the origin.</summary>
  /// <returns>Its id.</returns>
  private static int Put(ThemePlan plan, string key, int? look = null)
  {
    var type = plan.Editor.AddEntityType(new LilEntityTypeSpec { Key = key, Box = new(new(-0.2f, -0.2f, 0), new(0.2f, 0.2f, 0.1f)), Occupancy = EnOccupancy.Body });
    return plan.Editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = 1, Position = new Vector3(0.5f, 0.5f, 0), Anchor = new LilPoint(0, 0, 0), Mount = EnMount.None,
      Rotation = Quaternion.Identity, Variant = look,
    });
  }

  /// <summary>Color seeds of the things of a kind in a room.</summary>
  private static int[] SeedsOf(ThemePlan plan, int room, string kind) => Enumerable.Range(0, Things)
    .Select(thing => PieceOf(plan.Map, EnPieceSource.Entity, 1 + (room * Kinds.Length + Array.IndexOf(Kinds, kind)) * Things + thing).SetSeed).ToArray();

  [Fact]
  public void ThingsOfARoom_ShareTheirNumber_ThoseOfOtherRoomsNot()
  {
    // Act: Rooms with two kinds of mats, towels and boxes.
    var (plan, _) = Furnished(EnVariantScope.Area);

    // Assert: One number for all in a room, whatever their kind, and none without a color set.
    for (var room = 0; room < Rooms; room++)
    {
      var number = Assert.Single(new[] { Mat, RoundMat, Towel }.SelectMany(kind => SeedsOf(plan, room, kind)).Distinct());
      Assert.NotEqual(0, number);
      Assert.All(SeedsOf(plan, room, Box), seed => Assert.Equal(0, seed));
    }

    // Assert: Each room has its own.
    Assert.Equal(Rooms, Enumerable.Range(0, Rooms).Select(room => SeedsOf(plan, room, Mat)[0]).Distinct().Count());
  }

  [Fact]
  public void MatsOfARoom_HaveOneColor_ThatSaysNothingAboutItsTowels()
  {
    // Arrange: The same rooms.
    var (plan, catalog) = Furnished(EnVariantScope.Area);
    string ColorOf(string material, int seed) => MaterialColorSets.ColorOf(catalog.Assets, catalog.Assets.Materials[material], seed)!;

    // Act: The colors of mats and towels, room by room.
    var mats = Enumerable.Range(0, Rooms).Select(room => ColorOf(Terry, SeedsOf(plan, room, Mat)[0])).ToArray();
    var towels = Enumerable.Range(0, Rooms).Select(room => ColorOf(Linen, SeedsOf(plan, room, Towel)[0])).ToArray();

    // Assert: Not all rooms look the same, and the two sets agree in some rooms at most.
    Assert.True(mats.Distinct().Count() > 1, "All rooms have mats of one color.");
    Assert.NotEqual(mats, towels);
  }

  [Fact]
  public void ThingsThatDrawOneByOne_HaveNumbersOfTheirOwn()
  {
    // Act: The same rooms, with assets that draw for every piece.
    var (plan, _) = Furnished(EnVariantScope.Piece);

    // Assert: All differ, in a room and between rooms.
    var seeds = Enumerable.Range(0, Rooms).SelectMany(room => SeedsOf(plan, room, Mat)).ToArray();
    Assert.Equal(seeds.Length, seeds.Distinct().Count());
    Assert.DoesNotContain(0, seeds);
  }

  [Fact]
  public void PartialRedraw_KeepsTheNumbers()
  {
    // Arrange: Realized rooms.
    var (plan, _) = Furnished(EnVariantScope.Area);
    var before = Enumerable.Range(0, Rooms).Select(room => SeedsOf(plan, room, Mat)).ToArray();

    // Act: Change something beside a mat of the first room, so that only its surroundings are drawn again.
    plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).RealizeAndCompare();

    // Assert: All as before.
    Assert.Equal(before, Enumerable.Range(0, Rooms).Select(room => SeedsOf(plan, room, Mat)).ToArray());
  }

  [Fact]
  public void ThingWithoutARoom_HasNoNumber()
  {
    // Arrange: A mat in a room.
    var plan = new ThemePlan(NewCatalog().Create());
    var cell = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1));
    plan.Area(cell);
    var id = Put(plan, Mat);

    // Act: Take its cell from the room, and realize.
    plan.Editor.FillOwners(1, cell, 0);
    plan.RealizeAndCompare();

    // Assert: The first color is used.
    Assert.Equal(0, PieceOf(plan.Map, EnPieceSource.Entity, id).SetSeed);
  }

  [Theory]
  [InlineData(null, false)] // the base look has a material with one color
  [InlineData(1, true)] // this look replaces it by one with a color set
  [InlineData(2, false)] // this one replaces nothing
  public void LookDecides_WhetherAColorSetIsUsed(int? look, bool hasNumber)
  {
    // Arrange: A box that gets its color set from one of its looks.
    var catalog = NewCatalog().Change(Box, asset => asset with
    {
      Variants = [new ThmVariant { Materials = new Dictionary<string, string> { [asset.MaterialSlots[0].Slot] = Terry } }, new ThmVariant()],
    });
    var plan = new ThemePlan(catalog.Create());
    plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 2)));
    var id = Put(plan, Box, look ?? 0);

    // Act: Realize.
    plan.RealizeAndCompare();

    // Assert: A number only where a set is used.
    Assert.Equal(hasNumber, PieceOf(plan.Map, EnPieceSource.Entity, id).SetSeed != 0);
  }

  [Fact]
  public void ThingWithOnlyATextureSet_HasANumber()
  {
    // Arrange: A box without a color set that gets a label, and a catalog without any color sets.
    const string label = "test.label";
    var catalog = new Catalog();
    catalog.TextureSets[label] = new ThmTextureSet
    {
      Image = new ThmPixelSize(8, 8), Size = Vector2.One, Textures = [new ThmTexture { Rect = new ThmPixelRect(0, 0, 8, 8) }],
    };
    catalog.TextureSetMaterials[label] = label;
    catalog.Assets[Box] = catalog.Assets[DebugKeys.LampCeiling] with { MaterialSlots = DebugMaterials.Fixed(label) };
    var plan = new ThemePlan(catalog.Create());
    plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 2)));
    var id = Put(plan, Box);

    // Act: Realize.
    plan.RealizeAndCompare();

    // Assert: It can draw its label.
    Assert.NotEqual(0, PieceOf(plan.Map, EnPieceSource.Entity, id).SetSeed);
  }

  [Theory]
  [InlineData(Terry, true)]
  [InlineData(DebugMaterials.DoorFrame, false)]
  public void MovingPart_CountsAsItsEntity(string material, bool hasNumber)
  {
    // Arrange: A box without a color set, with a drawer.
    const string drawer = "test.box.drawer";
    var catalog = NewCatalog().Change(Box, asset => asset with { MovingParts = [new ThmMovingPart { Asset = drawer, Slide = Vector3.UnitY }] });
    catalog.Assets[drawer] = new ThmAsset { Kind = EnThmAssetKind.EntityPart, MaterialSlots = DebugMaterials.Fixed(material) };
    var plan = new ThemePlan(catalog.Create());
    plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 2)));

    // Act: Realize.
    var id = Put(plan, Box);
    plan.RealizeAndCompare();

    // Assert: The entity has a number for its drawer.
    Assert.Equal(hasNumber, PieceOf(plan.Map, EnPieceSource.Entity, id).SetSeed != 0);
  }

  [Theory]
  [InlineData(EnVariantScope.Area)]
  [InlineData(EnVariantScope.Piece)]
  public void PartsOfADoor_ShareItsNumber(EnVariantScope scope)
  {
    // Arrange: Doors with a lining and a leaf, all with the same color set. Only the door itself says who shares.
    var catalog = NewCatalog();
    foreach (var key in new[] { Catalog.WideDoor, Catalog.WideLining, Catalog.WideLeaf })
      catalog.Change(key, asset => asset with { MaterialSlots = DebugMaterials.Fixed(Terry) });
    catalog.Change(Catalog.WideDoor, door => door with { VariantScope = scope });
    var plan = new ThemePlan(catalog.Create());
    plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(8, 4, 2)));
    plan.Fill(EnDimension.Y, 0, 0, 0, 8, 2, plan.Wall);
    var doors = Enumerable.Range(0, 4).Select(index => plan.Open(new LilFaceRect(EnDimension.Y, 0, 2 * index, 0, 1, 2),
      change: spec => spec with { Asset = Catalog.WideDoor, Inset = new LilInset(0.1f, 0.1f, 0.1f, 0.2f) })).ToArray();

    // Act: Realize.
    plan.RealizeAndCompare();

    // Assert: One number per door, and one for all of them if the door says so.
    var seeds = doors.Select(id => Assert.Single(
      new[] { Catalog.WideDoor, Catalog.WideLining, Catalog.WideLeaf }.Select(key => PartOf(plan.Map, id, key).SetSeed).Distinct())).ToArray();
    Assert.DoesNotContain(0, seeds);
    Assert.Equal(scope == EnVariantScope.Piece ? doors.Length : 1, seeds.Distinct().Count());
  }

  [Theory]
  [InlineData(EnVariantScope.Area, 1)]
  [InlineData(EnVariantScope.Piece, 2)]
  public void Curtains_DrawLikeTheirAssetSays(EnVariantScope scope, int expected)
  {
    // Arrange: A window with the same curtain on both sides.
    var catalog = NewCatalog().Change(Catalog.RowCurtain, curtain => curtain with { Parts = null, VariantScope = scope, MaterialSlots = DebugMaterials.Fixed(Linen) });
    var plan = new ThemePlan(catalog.Create());
    plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(3, 3, 3)));
    plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
    var window = plan.Open(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), EnOpeningKind.Window, spec => spec with
    {
      Inset = new LilInset(0.05f, 0.05f, 0.05f, 0.05f), DressingFront = Catalog.RowCurtain, DressingBack = Catalog.RowCurtain,
    });

    // Act: Realize.
    plan.RealizeAndCompare();

    // Assert: One number for both, or one each; the window itself has none.
    var seeds = PiecesOfOpening(plan.Map, window).Where(piece => plan.KeyOf(piece) == Catalog.RowCurtain).Select(piece => piece.SetSeed).ToArray();
    Assert.Equal(2, seeds.Length);
    Assert.DoesNotContain(0, seeds);
    Assert.Equal(expected, seeds.Distinct().Count());
    Assert.Equal(0, ModelOf(plan.Map, window).SetSeed);
  }

  [Fact]
  public void Staircase_GetsANumberToo_ButPanelsNever()
  {
    // Arrange: Stairs with a color set.
    var catalog = NewCatalog().Change(DebugKeys.Stairs(EnFeatureShape.Straight), stairs => stairs with { MaterialSlots = DebugMaterials.Fixed(Terry) });
    var editor = TestMaps.Stairs.CreateEditor(TestMaps.Stairs.DefaultHeight);
    var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight,
      new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 5, TestMaps.Stairs.DefaultHeight + 1)), EnDir.N));

    // Act: Realize.
    Realize(editor, catalog.Create());

    // Assert: Only the stairs have one.
    Assert.NotEqual(0, PieceOf(editor.Map, EnPieceSource.Feature, id).SetSeed);
    Assert.All(editor.Map.Pieces.Where(piece => piece.Source.Kind != EnPieceSource.Feature), piece => Assert.Equal(0, piece.SetSeed));
  }
}
