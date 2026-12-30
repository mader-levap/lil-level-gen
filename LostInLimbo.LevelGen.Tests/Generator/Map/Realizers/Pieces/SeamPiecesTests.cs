using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="SeamPieces"/>: where the look of a surface changes, what hides that, and what the seam looks like.</summary>
public sealed class SeamPiecesTests
{
  #region Helpers

  /// <summary>Both sides of planes, with the axis across which the look changes.</summary>
  public static TheoryData<EnDimension, EnDimension, EnFaceSide> Surfaces
  {
    get
    {
      var data = new TheoryData<EnDimension, EnDimension, EnFaceSide>();
      foreach (var normal in Enum.GetValues<EnDimension>())
        foreach (var across in Enum.GetValues<EnDimension>().Where(axis => axis != normal))
          foreach (var side in Enum.GetValues<EnFaceSide>())
            data.Add(normal, across, side);
      return data;
    }
  }

  /// <summary>Both sides of a floor slab, and of a wall.</summary>
  private static readonly EnFaceSide[] Sides = [EnFaceSide.A, EnFaceSide.B];

  /// <summary>
  /// Rooms of two themes that meet at plane 0 of an axis, and two faces in line on plane 0 of another one, one in each room: with the
  /// edge between them at the origin.
  /// </summary>
  private static ThemePlan Pair(EnDimension normal, EnDimension across, Catalog? catalog = null, string? after = Catalog.Other, ushort? type = null)
  {
    var plan = new ThemePlan(catalog?.Create()).Split(across, Catalog.Main, after);
    return FillPair(plan, normal, across, type ?? (normal == EnDimension.Z ? plan.Slab : plan.Wall));
  }

  /// <summary>Put a boundary on the two faces beside the edge at the origin.</summary>
  private static ThemePlan FillPair(ThemePlan plan, EnDimension normal, EnDimension across, ushort type)
  {
    var isAlongU = across == normal.GetU();
    return plan.Fill(normal, 0, isAlongU ? -1 : 0, isAlongU ? 0 : -1, isAlongU ? 2 : 1, isAlongU ? 1 : 2, type);
  }

  /// <summary>Two floors that meet at the plane X = 0, between y = 0 and 1.</summary>
  private static ThemePlan Floors(Catalog? catalog = null) => Pair(EnDimension.Z, EnDimension.X, catalog);

  /// <summary>The way a seam's surface faces.</summary>
  private static (EnDimension Normal, EnFaceSide Side) SurfaceOf(LilPiece seam)
  {
    var facing = FacingOf(seam);
    var normal = MathF.Abs(facing.X) > 0.5f ? EnDimension.X : MathF.Abs(facing.Y) > 0.5f ? EnDimension.Y : EnDimension.Z;
    return (normal, Vector3.Dot(facing, Unit(normal)) > 0 ? EnFaceSide.B : EnFaceSide.A);
  }

  /// <summary>Assert which sides of the planes of one normal have a seam, one each.</summary>
  private static void AssertSides(ThemePlan plan, EnDimension normal, params EnFaceSide[] expected) =>
    Assert.Equal(expected, SeamsOf(plan.Map).Select(SurfaceOf).Where(at => at.Normal == normal).Select(at => at.Side).Order());

  #endregion

  #region Looks

  /// <summary>What a seam looks like, and which looks need one.</summary>
  public sealed class LookTests
  {
    [Theory]
    [MemberData(nameof(Surfaces), MemberType = typeof(SeamPiecesTests))]
    public void TwoThemes_MeetInASeam_WithEachSidesMaterialOnItsSide(EnDimension normal, EnDimension across, EnFaceSide side)
    {
      // Act: Realize two faces in line.
      var plan = Pair(normal, across).Realize();

      // Assert: One seam on each side of the plane; this side's lies on the surface at the edge, along it, never scaled.
      Assert.Equal(2, SeamsOf(plan.Map).Length);
      var seam = Assert.Single(SeamsOf(plan.Map), piece => SurfaceOf(piece) == (normal, side));
      var half = (normal == EnDimension.Z ? ThemePlan.SlabThickness : ThemePlan.WallThickness) / 2;
      Assert.True(Near(seam.Position, half * PanelFrame.SignOf(side) * Unit(normal)), $"At {seam.Position}.");
      var along = Vector3.Transform(Vector3.UnitX, seam.Rotation);
      Assert.True(Near(along, Vector3.One - Unit(normal) - Unit(across)), $"Runs along {along}.");
      Assert.Equal(Vector3.One, seam.Scale);

      // Assert: The stronger theme's asset for that surface.
      var key = normal != EnDimension.Z ? DebugKeys.WallSeam : side == EnFaceSide.B ? DebugKeys.FloorSeam : DebugKeys.CeilingSeam;
      Assert.Equal(key, plan.KeyOf(seam));

      // Assert: Material 0 is that of the face at the model's −Z side, 1 that of the one at +Z.
      string[] materials = normal != EnDimension.Z ? [DebugKeys.Wallpaper, Catalog.OtherWallpaper]
        : side == EnFaceSide.B ? [DebugKeys.WoodFloor, Catalog.OtherFloor] : [DebugKeys.Ceiling, Catalog.OtherCeiling];
      if (Vector3.Dot(Vector3.Transform(Vector3.UnitZ, seam.Rotation), Unit(across)) < 0) Array.Reverse(materials);
      Assert.Equal(materials, new[] { FinishKey(plan.Map, seam.Materials.M0), FinishKey(plan.Map, seam.Materials.M1) });
      Assert.Equal(0, seam.Materials.M2);
    }

    [Fact]
    public void LongerEdge_HasASeamPerCell()
    {
      // Arrange: Two floors that meet along four cells, across a chunk border.
      var plan = new ThemePlan().Split(EnDimension.X, Catalog.Main, Catalog.Other);
      plan.Fill(EnDimension.Z, 0, -2, -2, 4, 4, plan.Slab);

      // Act/Assert: One per cell and side.
      var seams = SeamsOf(plan.Realize().Map).Where(seam => SurfaceOf(seam).Side == EnFaceSide.B);
      Assert.Equal([-2f, -1f, 0f, 1f], seams.Select(seam => seam.Position.Y).Order());
    }

    [Fact]
    public void RoomsOfOneTheme_HaveNone_EvenWhenTheirLooksDiffer()
    {
      // Arrange: Eight rooms in a row, one cell each, whose panels have four looks per room.
      var catalog = new Catalog().AddLooks(EnVariantScope.Area, Catalog.Slab, Catalog.Half).Create();
      var plan = new ThemePlan(catalog);
      for (var x = 0; x < 8; x++) plan.Area(new LilBox(new LilPoint(x, 0, -1), new LilPoint(1, 1, 2)));
      plan.Fill(EnDimension.Z, 0, 0, 0, 8, 1, plan.Slab).Realize();
      Assert.True(plan.Map.Pieces.Select(piece => piece.Variant).Distinct().Count() > 1, "The rooms should look different.");

      // Act/Assert: The same material and panel everywhere.
      Assert.Empty(SeamsOf(plan.Map));
    }

    [Fact]
    public void ZoneWithItsOwnWallpaper_HasOneOnThatSideOnly()
    {
      // Arrange: A wall along a hall on side A; on side B a hall, then a bathroom with tiles.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(-4, -4, 0), new LilPoint(8, 4, 1)));
      plan.Area(new LilBox(new LilPoint(-4, 0, 0), new LilPoint(4, 4, 1)));
      plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 1)), subtheme: Catalog.Flat, zone: Catalog.Bath);
      plan.Fill(EnDimension.Y, 0, -1, 0, 2, 1, plan.Wall).Realize();

      // Assert: Only side B changes from paint to tiles.
      AssertSides(plan, EnDimension.Y, EnFaceSide.B);
    }

    [Fact]
    public void PaintedFace_IsFramed_OnThePaintedSide()
    {
      // Arrange: One room; a wall of 3 × 3 faces whose middle one is painted on side A.
      var plan = new ThemePlan().Split(EnDimension.Y, Catalog.Main, Catalog.Main);
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall).Fill(EnDimension.Y, 0, 1, 1, 1, 1, plan.Wall, finishA: plan.Editor.AddFinish("paint"));

      // Act: Realize.
      plan.Realize();

      // Assert: Four seams around it, on that side.
      AssertSides(plan, EnDimension.Y, EnFaceSide.A, EnFaceSide.A, EnFaceSide.A, EnFaceSide.A);
    }

    [Theory]
    [InlineData(Catalog.OtherSlab, null, null)]
    [InlineData(null, Catalog.OtherHalf, null)]
    [InlineData(null, null, Catalog.OtherFill)]
    public void PanelLooks_AreTheSame_OnlyWhenAllThreePanelsAre(string? twoSided, string? half, string? fill)
    {
      // Arrange: A look, and one that differs in a single panel.
      static PieceAsset Panel(string key) => new(1, key, null);
      PieceAsset a = Panel("a"), b = Panel("b"), c = Panel("c");
      var look = new PanelLook(a, b, c);
      var other = new PanelLook(twoSided is null ? a : Panel(twoSided), half is null ? b : Panel(half), fill is null ? c : Panel(fill));

      // Act/Assert: Equal to one of the same panels, not to the other.
      Assert.True(look.IsSameAs(new PanelLook(a, b, c)), "The same three panels.");
      Assert.False(look.IsSameAs(other), $"Differs in {twoSided ?? half ?? fill}.");
    }

    [Fact]
    public void OtherPanelOfTheSameMaterial_HasOne()
    {
      // Arrange: Two themes that differ only in their panels.
      var catalog = new Catalog();
      catalog.OtherDefaults = catalog.Defaults with { Panels = catalog.OtherDefaults.Panels };

      // Act/Assert: Seams on both sides.
      AssertSides(Floors(catalog).Realize(), EnDimension.Z, EnFaceSide.A, EnFaceSide.B);
    }

    [Theory]
    [InlineData(10, DebugKeys.FloorSeam)]
    [InlineData(-10, Catalog.OtherSeam)]
    public void Asset_ComesFromTheStrongerTheme(int lead, string expected)
    {
      // Arrange: The first theme's rank is 10; the other's is lower or higher.
      var plan = Floors(new Catalog { OtherRank = 10 - lead });

      // Act/Assert: Its seam on the floor.
      Assert.Equal(expected, plan.KeyOf(SeamsOf(plan.Realize().Map).Single(seam => SurfaceOf(seam).Side == EnFaceSide.B)));
    }

    [Fact]
    public void ChosenDominantSide_DoesntDecideIt()
    {
      // Arrange: Walls between rooms of the weaker theme on side B and the stronger on side A, beside walls with the stronger on both.
      // Every face names side B.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(-4, -4, 0), new LilPoint(8, 4, 1)));
      plan.Area(new LilBox(new LilPoint(-4, 0, 0), new LilPoint(4, 4, 1)));
      plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 1)), Catalog.Other);
      plan.Fill(EnDimension.Y, 0, -1, 0, 2, 1, plan.Wall, dominant: EnFaceSide.B).Realize();

      // Assert: On side B the two rooms meet, and the stronger one decides.
      var seam = Assert.Single(SeamsOf(plan.Map), piece => SurfaceOf(piece) == (EnDimension.Y, EnFaceSide.B));
      Assert.Equal(DebugKeys.WallSeam, plan.KeyOf(seam));
    }

    [Fact]
    public void StrongerThemeWithoutASeam_LeavesNone_EvenWhenTheOtherHasOne()
    {
      // Arrange: No floor seam in the stronger theme.
      var catalog = new Catalog();
      catalog.Defaults = catalog.Defaults with { Seams = catalog.Defaults.Seams! with { Floor = null } };

      // Act/Assert: Only the ceiling's.
      AssertSides(Floors(catalog).Realize(), EnDimension.Z, EnFaceSide.A);
    }

    [Theory]
    [InlineData("no.such.asset")]
    [InlineData(DebugKeys.Lock)]
    public void KeyThatIsNoSeam_IsMissing_AsAThinStrip(string key)
    {
      // Arrange: A floor seam that isn't one.
      var catalog = new Catalog();
      catalog.Defaults = catalog.Defaults with { Seams = catalog.Defaults.Seams! with { Floor = key, Ceiling = null } };

      // Act: Realize.
      var plan = Floors(catalog).Realize();

      // Assert: A stand-in along the edge.
      var piece = Assert.Single(plan.Map.Pieces, piece => plan.KeyOf(piece) == DebugKeys.Missing);
      Assert.Equal((EnPieceSource.Cells, new Vector3(1, PieceContext.MinDepth, PieceContext.MinDepth)), (piece.Source.Kind, piece.Scale));
    }
  }

  #endregion

  #region Catalog with kinds of floors

  /// <summary>Materials: two kinds of tiles, wood, and one that the catalog lacks.</summary>
  private const string Stone = "test.fin.stone", Marble = "test.fin.marble", Oak = "test.fin.oak", Unknown = "test.fin.unknown";

  /// <summary>Tag of tiles, and of wood.</summary>
  private const string Tile = "t.tile", Wood = "t.wood";

  /// <summary>Another subtheme and zone than those of the catalog.</summary>
  private const string House = "house", Kitchen = "kitchen";

  /// <summary>A catalog whose stronger theme lets surfaces with some tags meet without a seam; null for no list.</summary>
  private static Catalog With(params string[]? seamless)
  {
    var catalog = new Catalog { MoreMaterials = { [Stone] = ["o.test", Tile], [Marble] = [Tile, "c.old"], [Oak] = [Wood] } };
    catalog.MoreSubthemes[House] = new ThmSubtheme { Name = "House" };
    catalog.MoreZones[Kitchen] = new ThmZone { Name = "Kitchen" };
    catalog.Defaults = catalog.Defaults with { Seams = catalog.Defaults.Seams! with { Seamless = seamless } };
    return catalog;
  }

  #endregion

  #region Surfaces of the same kind

  /// <summary>Materials of the same kind that meet without a seam (<see cref="ThmSeamDefaults.Seamless"/>).</summary>
  public sealed class SeamlessTests
  {
    /// <summary>
    /// Two areas that meet at plane 0 of an axis, each with a face in line on plane 0 of another axis, painted on both sides. The edge
    /// between the faces is at the origin.
    /// </summary>
    private static ThemePlan Painted(Catalog catalog, string first, string second, EnDimension normal = EnDimension.Z, EnDimension across = EnDimension.X,
      string? theme = Catalog.Main, string? subtheme = Catalog.Flat, string? zone = Catalog.Bath)
    {
      var plan = new ThemePlan(catalog.Create());
      var size = new LilPoint(across == EnDimension.X ? 8 : 16, across == EnDimension.Y ? 8 : 16, across == EnDimension.Z ? 8 : 16);
      var low = new LilPoint(-8, -8, -8);
      plan.Area(new LilBox(low, size), Catalog.Main, Catalog.Flat, Catalog.Bath);
      plan.Area(new LilBox(low.Move(across, 8), size), theme, subtheme, zone);
      var isAlongU = across == normal.GetU();
      var type = normal == EnDimension.Z ? plan.Slab : plan.Wall;
      var (a, b) = (plan.Editor.AddFinish(first), plan.Editor.AddFinish(second));
      return plan.Fill(normal, 0, isAlongU ? -1 : 0, isAlongU ? 0 : -1, 1, 1, type, a, a).Fill(normal, 0, 0, 0, 1, 1, type, b, b);
    }

    [Theory]
    [MemberData(nameof(Surfaces), MemberType = typeof(SeamPiecesTests))]
    public void SameKindInOneZone_HasNone(EnDimension normal, EnDimension across, EnFaceSide side)
    {
      // Arrange: Two kinds of tiles in line, in two rooms of one zone.
      ThemePlan plan = Painted(With(Tile), Stone, Marble, normal, across), without = Painted(With(null), Stone, Marble, normal, across);

      // Act/Assert: None on floors, ceilings and walls, where there is one without the list.
      Assert.Contains((normal, side), SeamsOf(without.Realize().Map).Select(SurfaceOf));
      Assert.Empty(SeamsOf(plan.Realize().Map));
    }

    [Theory]
    [InlineData(Stone, Oak, new[] { Tile })]
    [InlineData(Stone, Oak, new[] { Tile, Wood })]
    [InlineData(Stone, Marble, new[] { Wood })]
    [InlineData(Stone, Marble, new string[0])]
    [InlineData(Stone, Unknown, new[] { Tile })]
    public void OtherKinds_OrKindsNotListed_HaveOne(string first, string second, string[] seamless)
    {
      // Act/Assert: On both sides, as without the list.
      AssertSides(Painted(With(seamless), first, second).Realize(), EnDimension.Z, EnFaceSide.A, EnFaceSide.B);
    }

    [Theory]
    [InlineData(Catalog.Main, Catalog.Flat, Kitchen)]
    [InlineData(Catalog.Main, Catalog.Flat, null)]
    [InlineData(Catalog.Main, House, Catalog.Bath)]
    [InlineData(Catalog.Other, null, null)]
    public void SameKindInDifferentZones_HasOne(string theme, string? subtheme, string? zone)
    {
      // Arrange: Tiles that go on in another zone, subtheme or theme, whose panels are the same.
      var catalog = With(Tile);
      catalog.OtherDefaults = catalog.Defaults;

      // Act/Assert: On both sides.
      AssertSides(Painted(catalog, Stone, Marble, theme: theme, subtheme: subtheme, zone: zone).Realize(), EnDimension.Z, EnFaceSide.A, EnFaceSide.B);
    }

    [Fact]
    public void OtherPanelOfTheSameKind_HasOne()
    {
      // Arrange: Two walls in line whose types have different panels.
      var catalog = With(Tile);
      var panels = catalog.Defaults.Panels!;
      catalog.Defaults = catalog.Defaults with
      {
        Panels = panels with
        {
          ByType = new Dictionary<string, ThmPanelSet> { ["wall.other"] = new() { TwoSided = Catalog.OtherWall, Half = Catalog.OtherHalf, Fill = Catalog.OtherFill } },
        },
      };
      var plan = Painted(catalog, Stone, Marble, EnDimension.Y);
      var type = plan.Editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall.other", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = ThemePlan.WallThickness,
      });
      var marble = plan.Editor.AddFinish(Marble);
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, type, marble, marble);

      // Act/Assert: It covers the step between them.
      AssertSides(plan.Realize(), EnDimension.Y, EnFaceSide.A, EnFaceSide.B);
    }

    [Fact]
    public void ZoneWithItsOwnList_ReplacesTheThemes()
    {
      // Arrange: A zone that wants a seam between all looks.
      var catalog = With(Tile);
      catalog.MoreZones[Kitchen] = new ThmZone { Name = "Kitchen", Defaults = new ThmDefaults { Seams = new ThmSeamDefaults { Seamless = [] } } };
      var plan = new ThemePlan(catalog.Create());
      plan.Area(new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 16, 16)), Catalog.Main, Catalog.Flat, Kitchen);
      ushort stone = plan.Editor.AddFinish(Stone), marble = plan.Editor.AddFinish(Marble);
      plan.Fill(EnDimension.Z, 0, -1, 0, 1, 1, plan.Slab, stone, stone).Fill(EnDimension.Z, 0, 0, 0, 1, 1, plan.Slab, marble, marble);

      // Act/Assert: It has them, though the theme's list names tiles.
      AssertSides(plan.Realize(), EnDimension.Z, EnFaceSide.A, EnFaceSide.B);
    }

    [Fact]
    public void Repainted_AddsAndTakesAway()
    {
      // Arrange: Two kinds of tiles.
      var plan = Painted(With(Tile), Stone, Marble);
      plan.RealizeAndCompare();
      Assert.Empty(SeamsOf(plan.Map));

      // Act/Assert: Wood instead of one of them: a seam on that side. Tiles again: none.
      ushort marble = plan.Editor.AddFinish(Marble), oak = plan.Editor.AddFinish(Oak);
      plan.Fill(EnDimension.Z, 0, 0, 0, 1, 1, plan.Slab, marble, oak);
      plan.RealizeAndCompare();
      AssertSides(plan, EnDimension.Z, EnFaceSide.B);
      plan.Fill(EnDimension.Z, 0, 0, 0, 1, 1, plan.Slab, marble, marble);
      plan.RealizeAndCompare();
      Assert.Empty(SeamsOf(plan.Map));
    }

    [Theory]
    [InlineData(Catalog.Bath, Marble, false)]
    [InlineData(Catalog.Bath, Oak, true)]
    [InlineData(Kitchen, Marble, true)]
    public void ThresholdThatContinuesTheFloors_FollowsTheSameRule(string zone, string second, bool hasSeam)
    {
      // Arrange: Two rooms with painted floors, a wall between them, and a door whose threshold continues the floors.
      var catalog = With(Tile).Change(Catalog.WideDoor, door => door with { Threshold = Catalog.FloorThreshold });
      var plan = new ThemePlan(catalog.Create());
      plan.Area(new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 8, 16)), Catalog.Main, Catalog.Flat, Catalog.Bath);
      plan.Area(new LilBox(new LilPoint(-8, 0, -8), new LilPoint(16, 8, 16)), Catalog.Main, Catalog.Flat, zone);
      plan.Fill(EnDimension.Z, 0, 0, -2, 2, 2, plan.Slab, finishB: plan.Editor.AddFinish(Stone)).Fill(EnDimension.Z, 0, 0, 0, 2, 2, plan.Slab, finishB: plan.Editor.AddFinish(second));
      plan.Fill(EnDimension.Y, 0, 0, 0, 2, 3, plan.Wall);
      plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), change: spec => spec with { Asset = Catalog.WideDoor, Front = EnFaceSide.B, Inset = new LilInset(0.6f, 0.25f, 0.6f, 0.05f) });

      // Act: Realize.
      plan.Realize();

      // Assert: Two columns with a seam on the threshold, or none.
      Assert.Contains(plan.Map.Pieces, piece => IsThreshold(plan.Map, piece));
      Assert.Equal(hasSeam ? 2 : 0, SeamsOf(plan.Map).Count(seam => SurfaceOf(seam) == (EnDimension.Z, EnFaceSide.B)));
    }
  }

  #endregion

  #region Places

  /// <summary>Which edges can have a seam.</summary>
  public sealed class PlaceTests
  {
    [Theory]
    [MemberData(nameof(Surfaces), MemberType = typeof(SeamPiecesTests))]
    public void BoundaryStandingOnTheEdge_HidesItOnItsSide(EnDimension normal, EnDimension across, EnFaceSide side)
    {
      // Arrange: A wall or slab on the edge, on one side of the plane.
      var plan = Pair(normal, across);
      var cell = new LilPoint(0, 0, 0).Move(normal, side == EnFaceSide.A ? -1 : 0);
      var (_, u, v) = FaceAddressing.FromPoint(across, cell);
      plan.Fill(across, 0, u, v, 1, 1, across == EnDimension.Z ? plan.Slab : plan.Wall);

      // Act/Assert: Only the other side has its seam.
      AssertSides(plan.Realize(), normal, side.Opposite());
    }

    [Fact]
    public void RailingOnTheEdge_HidesItToo()
    {
      // Arrange: A railing between two floors.
      var plan = Floors();
      plan.Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Railing);

      // Act/Assert: Only the ceilings' seam.
      AssertSides(plan.Realize(), EnDimension.Z, EnFaceSide.A);
    }

    [Fact]
    public void SurfacesAtDifferentHeights_HaveNone()
    {
      // Arrange: A thicker slab in the second room: a step on both sides.
      var plan = Floors();
      plan.Fill(EnDimension.Z, 0, 0, 0, 1, 1, plan.ThickSlab);

      // Act/Assert: The step divides them.
      Assert.Empty(SeamsOf(plan.Realize().Map));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void SolidCellOverAFace_BuriesTheEdgeOnItsSide(int x)
    {
      // Arrange: Solid ground above one of two floors.
      var plan = Floors();
      plan.Editor.SetCell(1, new LilPoint(x, 0, 0), LilCell.Solid());

      // Act/Assert: Only the ceilings' seam.
      AssertSides(plan.Realize(), EnDimension.Z, EnFaceSide.A);
    }

    [Fact]
    public void SeeThroughWalls_AndRailings_HaveNone()
    {
      // Arrange: Glass walls and railings running on into another theme.
      var glass = Pair(EnDimension.Y, EnDimension.X);
      FillPair(glass, EnDimension.Y, EnDimension.X, glass.Glass);
      var railing = Pair(EnDimension.Y, EnDimension.X);
      FillPair(railing, EnDimension.Y, EnDimension.X, railing.Railing);

      // Act/Assert: None.
      Assert.Empty(SeamsOf(glass.Realize().Map));
      Assert.Empty(SeamsOf(railing.Realize().Map));
    }

    [Fact]
    public void WallThatGoesOnAsGlass_HasNone()
    {
      // Arrange: A wall that turns into glass at the theme border.
      var plan = Pair(EnDimension.Y, EnDimension.X);
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Glass);

      // Act/Assert: None.
      Assert.Empty(SeamsOf(plan.Realize().Map));
    }

    [Fact]
    public void BareSolidGround_HasNone()
    {
      // Arrange: Bare solid cells of two themes side by side.
      var plan = new ThemePlan().Split(EnDimension.X, Catalog.Main, Catalog.Other);
      plan.Editor.FillCells(1, new LilBox(new LilPoint(-1, 0, -1), new LilPoint(2, 1, 1)), LilCell.Solid());

      // Act: Realize.
      plan.Realize();

      // Assert: Their surfaces are drawn, without a seam.
      Assert.Contains(plan.Map.Pieces, piece => plan.KeyOf(piece) == Catalog.Mass);
      Assert.Empty(SeamsOf(plan.Map));
    }

    [Fact]
    public void FloorEndingAtTheBorder_HasNone()
    {
      // Arrange: A floor in the first room only.
      var plan = new ThemePlan().Split(EnDimension.X, Catalog.Main, Catalog.Other);
      plan.Fill(EnDimension.Z, 0, -1, 0, 1, 1, plan.Slab);

      // Act/Assert: Nothing to meet.
      Assert.Empty(SeamsOf(plan.Realize().Map));
    }

    [Fact]
    public void FacadeOfTwoHouses_HasOne_FromTheStronger()
    {
      // Arrange: Two rooms of different themes beside each other, and free void before both.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(-4, 0, 0), new LilPoint(4, 4, 1)));
      plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 1)), Catalog.Other);
      plan.Fill(EnDimension.Y, 0, -1, 0, 2, 1, plan.Wall).Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Wall);

      // Act: Realize.
      plan.Realize();

      // Assert: Outside only, since the wall between the rooms stands on the edge inside.
      var seam = Assert.Single(SeamsOf(plan.Map));
      Assert.Equal(((EnDimension.Y, EnFaceSide.A), DebugKeys.WallSeam), (SurfaceOf(seam), plan.KeyOf(seam)));
      Assert.Equal([DebugKeys.Facade, Catalog.OtherFacade],
        new[] { seam.Materials.M0, seam.Materials.M1 }.Select(finish => FinishKey(plan.Map, finish)).Order());
    }
  }

  #endregion

  #region Openings

  /// <summary>Edges beside and below openings.</summary>
  public sealed class OpeningTests
  {
    /// <summary>A wall across a border of two themes at X = 0, 2 cells to each side and 1 high.</summary>
    private static ThemePlan Wall()
    {
      var plan = new ThemePlan().Split(EnDimension.X, Catalog.Main, Catalog.Other);
      return plan.Fill(EnDimension.Y, 0, -2, 0, 4, 1, plan.Wall);
    }

    /// <summary>A window in one cell of the wall with a clear area; its asset is picked for that size.</summary>
    private static void AddWindow(ThemePlan plan, int u, LilInset inset) =>
      plan.Open(new LilFaceRect(EnDimension.Y, 0, u, 0, 1, 1), EnOpeningKind.Window, spec => spec with { Asset = "no.such.asset", Inset = inset });

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void WallFillReachingTheEdge_CountsAsWall(int u)
    {
      // Arrange: A window beside the border, with 0.2 m of wall around it.
      var plan = Wall();
      AddWindow(plan, u, new LilInset(0.2f, 0.2f, 0.2f, 0.2f));

      // Act/Assert: The seam is there as without the window.
      AssertSides(plan.Realize(), EnDimension.Y, EnFaceSide.A, EnFaceSide.B);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-1, false)]
    public void FrameReachingTheEdge_LeavesNone(int u, bool isAtMinU)
    {
      // Arrange: A window beside the border whose frame ends right at it.
      var plan = Wall();
      AddWindow(plan, u, new LilInset(isAtMinU ? 0 : 0.2f, 0.2f, isAtMinU ? 0.2f : 0, 0.2f));

      // Act/Assert: No wall there.
      Assert.Empty(SeamsOf(plan.Realize().Map));
    }

    /// <summary>Borders along either direction in a wall, away from the origin on both sides of it, with a window before or after each.</summary>
    public static TheoryData<EnDimension, int, bool> Borders => new()
    {
      { EnDimension.X, 3, false }, { EnDimension.X, 3, true }, { EnDimension.X, -3, false }, { EnDimension.X, -3, true },
      { EnDimension.Z, 3, false }, { EnDimension.Z, 3, true }, { EnDimension.Z, -3, false }, { EnDimension.Z, -3, true },
    };

    [Theory]
    [MemberData(nameof(Borders))]
    public void WindowBesideABorderAnywhere_LeavesTheSeam_WhenThereIsWallBetween(EnDimension across, int border, bool isAfter)
    {
      foreach (var gap in new[] { 0.2f, 0f })
      {
        // Arrange: Two themes that meet at the border, a wall over it, and a window on one side: 0.2 m from it, or right at it.
        var isAlongX = across == EnDimension.X;
        var plan = new ThemePlan();
        plan.Area(isAlongX ? Box(border - 4, -2, -8, border - 1, 1, 7) : Box(-8, -2, border - 4, 7, 1, border - 1));
        plan.Area(isAlongX ? Box(border, -2, -8, border + 3, 1, 7) : Box(-8, -2, border, 7, 1, border + 3), Catalog.Other);
        var before = isAlongX ? new LilPoint(border - 1, 0, 1) : new LilPoint(1, 0, border - 1);
        plan.Fill(EnDimension.Y, 0, before.X, before.Z, isAlongX ? 2 : 1, isAlongX ? 1 : 2, plan.Wall);
        var cell = isAfter ? before.Move(across, 1) : before;
        var inset = isAfter
          ? new LilInset(isAlongX ? gap : 0.3f, isAlongX ? 0.3f : gap, 0.3f, 0.3f)
          : new LilInset(0.3f, 0.3f, isAlongX ? gap : 0.3f, isAlongX ? 0.3f : gap);
        plan.Open(new LilFaceRect(EnDimension.Y, 0, cell.X, cell.Z, 1, 1), EnOpeningKind.Window,
          spec => spec with { Asset = "no.such.asset", Inset = inset });

        // Act: Realize.
        var seams = SeamsOf(plan.Realize().Map).Count(seam => SurfaceOf(seam).Normal == EnDimension.Y);

        // Assert: One per side of the wall where wall fill reaches the border, none where the frame does.
        Assert.True(seams == (gap > 0 ? 2 : 0), $"Border {across} = {border}, window {(isAfter ? "after" : "before")} it, {gap} m away: {seams} seams.");
      }
    }

    [Fact]
    public void WallWithADoorStandingOnAWallsBorder_HidesTheSeamOnItsSide()
    {
      // Arrange: A wall over the border of two themes, and on the border another wall across it, on one side, with a door from its bottom up.
      var plan = Wall();
      plan.Fill(EnDimension.X, 0, 0, 0, 2, 3, plan.Wall);
      plan.Open(new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), change: spec => spec with { Asset = Catalog.WideDoor, Inset = new LilInset(0.1f, 0f, 0.1f, 0.1f) });

      // Act/Assert: Only the seam on the other side; a door's clear area leaves a floor open, not the wall beside it.
      AssertSides(plan.Realize(), EnDimension.Y, EnFaceSide.A);
    }

    [Fact]
    public void WindowsOnBothSidesOfTheEdge_HaveOneSeamPerSide()
    {
      // Arrange: A window on each side of the border, with wall between them.
      var plan = Wall();
      AddWindow(plan, -1, new LilInset(0.2f, 0.2f, 0.2f, 0.2f));
      AddWindow(plan, 0, new LilInset(0.2f, 0.2f, 0.2f, 0.2f));

      // Act/Assert: Once, not once per window.
      AssertSides(plan.Realize(), EnDimension.Y, EnFaceSide.A, EnFaceSide.B);
    }

    [Fact]
    public void OpeningOverTheBorder_HasNoneInside()
    {
      // Arrange: A window whose rect lies on both sides of the border.
      var plan = Wall();
      plan.Open(new LilFaceRect(EnDimension.Y, 0, -1, 0, 2, 1), EnOpeningKind.Window, spec => spec with { Inset = new LilInset(0.4f, 0.2f, 0.4f, 0.2f) });

      // Act/Assert: The edge lies inside it.
      Assert.Empty(SeamsOf(plan.Realize().Map));
    }

    [Fact]
    public void PlainHoleBesideTheEdge_LeavesNone_InItsWall()
    {
      // Arrange: A hole on one side of the border.
      var plan = Wall();
      plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 1), EnOpeningKind.Hole);

      // Act/Assert: No wall there.
      Assert.Empty(SeamsOf(plan.Realize().Map));
    }

    /// <summary>Two rooms with floors, a wall between them, and an opening of 1 × 2 in it.</summary>
    private static ThemePlan Passage(EnOpeningKind kind, float bottom)
    {
      var plan = new ThemePlan().Split(EnDimension.X, Catalog.Main, Catalog.Other);
      plan.Fill(EnDimension.Z, 0, -2, -2, 4, 4, plan.Slab).Fill(EnDimension.X, 0, -2, 0, 4, 3, plan.Wall);
      plan.Open(new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), kind,
        spec => kind == EnOpeningKind.Hole ? spec : spec with { Asset = Catalog.WideDoor, Inset = new LilInset(0.1f, bottom, 0.1f, 0.1f) });
      return plan.Realize();
    }

    [Fact]
    public void FloorUnderAPlainHole_HasItsSeam()
    {
      // Act/Assert: Just in the hole; the wall stands on the rest.
      var floor = SeamsOf(Passage(EnOpeningKind.Hole, 0).Map).Where(seam => SurfaceOf(seam) == (EnDimension.Z, EnFaceSide.B));
      Assert.Equal(0, Assert.Single(floor).Position.Y);
    }

    [Theory]
    [InlineData(ThemePlan.SlabThickness / 2, true)]
    [InlineData(ThemePlan.SlabThickness / 2 + 0.015f, false)]
    public void FloorUnderADoor_HasItsSeam_WhenNoThresholdIsThere(float bottom, bool hasSeam)
    {
      // Arrange/Act: A door that starts right on the floors, or a gap above them.
      var plan = Passage(EnOpeningKind.Doorway, bottom);

      // Assert: Either the seam or the threshold.
      Assert.Equal(hasSeam ? 1 : 0, SeamsOf(plan.Map).Count(seam => SurfaceOf(seam) == (EnDimension.Z, EnFaceSide.B)));
      Assert.Equal(hasSeam ? 0 : 1, plan.Map.Pieces.Count(piece => plan.KeyOf(piece) == DebugKeys.ThresholdSeam));
    }

    [Fact]
    public void CeilingsOverAHole_AreStillDividedByTheWall()
    {
      // Arrange: A hole under a ceiling that goes on over the wall: the wall ends at the hole's top.
      var plan = new ThemePlan().Split(EnDimension.X, Catalog.Main, Catalog.Other);
      plan.Fill(EnDimension.Z, 2, -1, 0, 2, 1, plan.Slab).Fill(EnDimension.X, 0, 0, 0, 1, 2, plan.Wall);
      plan.Open(new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1), EnOpeningKind.Hole);

      // Act/Assert: Only the floors above have a seam.
      AssertSides(plan.Realize(), EnDimension.Z, EnFaceSide.B);
    }
  }

  #endregion

  #region Doors without a threshold

  /// <summary>Seams under doors without a threshold, where the floors meet as if no door stood there.</summary>
  public sealed class NoThresholdTests
  {
    /// <summary>Lower edge of the door's clear area: the height of a gap above the floors, meters.</summary>
    private const float Bottom = ThemePlan.SlabThickness / 2 + 0.015f;

    /// <summary>A catalog whose theme names a threshold, but whose wide door has none.</summary>
    private static Catalog Without(Catalog? catalog = null) =>
      (catalog ?? new Catalog()).Change(Catalog.WideDoor, door => door with { Threshold = ThmSeamDefaults.NoThreshold });

    /// <summary>
    /// Floors at both sides of plane 0 of Y, 2 m wide, with a wall between them and a door of two cells in it. Type 0 is no floor.
    /// </summary>
    private static void AddDoorway(ThemePlan plan, ushort before, ushort after, ushort finishBefore = 0, ushort finishAfter = 0)
    {
      plan.Fill(EnDimension.Z, 0, 0, -2, 2, 2, before, finishB: finishBefore).Fill(EnDimension.Z, 0, 0, 0, 2, 2, after, finishB: finishAfter);
      plan.Fill(EnDimension.Y, 0, 0, 0, 2, 3, plan.Wall);
      plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2),
        change: spec => spec with { Asset = Catalog.WideDoor, Front = EnFaceSide.B, Inset = new LilInset(0.6f, Bottom, 0.6f, 0.05f) });
    }

    /// <summary>Rooms of two themes, whose floors differ in material only, with a door between them.</summary>
    private static ThemePlan BetweenThemes()
    {
      var catalog = Without();
      catalog.OtherDefaults = catalog.OtherDefaults with { Panels = catalog.Defaults.Panels };
      var plan = new ThemePlan(catalog.Create()).Split(EnDimension.Y, Catalog.Main, Catalog.Other);
      AddDoorway(plan, plan.Slab, plan.Slab);
      return plan;
    }

    /// <summary>The seams on top of floors.</summary>
    private static LilPiece[] TopSeams(ThemePlan plan) => SeamsOf(plan.Map).Where(seam => SurfaceOf(seam) == (EnDimension.Z, EnFaceSide.B)).ToArray();

    [Fact]
    public void DifferentFloors_HaveTheirSeam_OnTheFloor_InTheMiddleOfTheWall()
    {
      // Act: A door above two floors.
      var plan = BetweenThemes().Realize();

      // Assert: One per column, at the floors' top and not at the door's height.
      var seams = TopSeams(plan);
      Assert.Equal(2, seams.Length);
      Assert.All(seams, seam =>
      {
        Assert.Equal(DebugKeys.FloorSeam, plan.KeyOf(seam));
        Assert.Equal((0f, ThemePlan.SlabThickness / 2), (seam.Position.Y, seam.Position.Z));
      });

      // Assert: No threshold, and nothing that stands in for one.
      Assert.DoesNotContain(plan.Map.Pieces, piece => IsThreshold(plan.Map, piece) || plan.KeyOf(piece) == DebugKeys.Missing);
    }

    [Theory]
    [InlineData(Catalog.Bath, Marble, false)]
    [InlineData(Catalog.Bath, Stone, false)]
    [InlineData(Catalog.Bath, Oak, true)]
    [InlineData(Kitchen, Marble, true)]
    [InlineData(Kitchen, Stone, false)]
    public void PaintedFloors_FollowTheUsualRules(string zone, string second, bool hasSeam)
    {
      // Arrange: Tiles in a bathroom, and another floor behind the door.
      var plan = new ThemePlan(Without(With(Tile)).Create());
      plan.Area(new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 8, 16)), Catalog.Main, Catalog.Flat, Catalog.Bath);
      plan.Area(new LilBox(new LilPoint(-8, 0, -8), new LilPoint(16, 8, 16)), Catalog.Main, Catalog.Flat, zone);
      AddDoorway(plan, plan.Slab, plan.Slab, plan.Editor.AddFinish(Stone), plan.Editor.AddFinish(second));

      // Act/Assert: None for one floor or one kind of floor within a zone, as without a door.
      Assert.Equal(hasSeam ? 2 : 0, TopSeams(plan.Realize()).Length);
    }

    [Fact]
    public void UnevenFloors_OrAFloorOnOneSide_HaveNone()
    {
      // Arrange: Floors of different height, and a door to nowhere.
      ThemePlan Between(Func<ThemePlan, ushort> after)
      {
        var plan = new ThemePlan(Without().Create()).Split(EnDimension.Y, Catalog.Main, Catalog.Other);
        AddDoorway(plan, plan.Slab, after(plan));
        return plan;
      }

      // Act/Assert: As without a door: a step divides them already.
      Assert.Empty(TopSeams(Between(plan => plan.ThickSlab).Realize()));
      Assert.Empty(TopSeams(Between(_ => 0).Realize()));
    }

    [Fact]
    public void SeamsGo_WithTheDoor_AndFollowTheFloors()
    {
      // Arrange: A door between two floors, realized.
      var plan = BetweenThemes();
      plan.RealizeAndCompare();
      Assert.Equal(2, TopSeams(plan).Length);

      // Act/Assert: Paint one floor like the other: none. Take the paint off: back.
      plan.Fill(EnDimension.Z, 0, 0, 0, 2, 2, plan.Slab, finishB: plan.Editor.AddFinish(DebugKeys.WoodFloor));
      plan.RealizeAndCompare();
      Assert.Empty(TopSeams(plan));
      plan.Fill(EnDimension.Z, 0, 0, 0, 2, 2, plan.Slab);
      plan.RealizeAndCompare();
      Assert.Equal(2, TopSeams(plan).Length);

      // Act/Assert: Wall the door up: none.
      plan.Editor.RemoveOpening(1);
      plan.RealizeAndCompare();
      Assert.Empty(TopSeams(plan));
    }
  }

  #endregion

  #region Thresholds

  /// <summary>Seams across the thresholds of doors between two floors.</summary>
  public sealed class ThresholdTests
  {
    /// <summary>Lower edge of the doors' clear area, where their thresholds end, meters.</summary>
    private const float Top = 0.25f;

    /// <summary>A catalog whose wide door has a threshold that continues the floors.</summary>
    private static Catalog Continuing() => new Catalog().Change(Catalog.WideDoor, door => door with { Threshold = Catalog.FloorThreshold });

    /// <summary>
    /// Rooms of two themes at both sides of plane 0 of an axis, with a wall between them and a door of two cells in it whose frame lies
    /// over 0.5..1.5. The floors are slabs of the types given, 0 for none, on the plane of a level.
    /// </summary>
    private static ThemePlan Doorway(EnDimension axis, Catalog catalog, EnFaceSide front = EnFaceSide.B, string? after = Catalog.Other, bool isThickBefore = false,
      bool hasFloorAfter = true, float shift = 0f, int level = 0)
    {
      var plan = new ThemePlan(catalog.Create()).Split(axis, Catalog.Main, after);
      var isAlongU = axis == EnDimension.X;
      plan.Fill(EnDimension.Z, level, isAlongU ? -2 : 0, isAlongU ? 0 : -2, 2, 2, isThickBefore ? plan.ThickSlab : plan.Slab);
      if (hasFloorAfter) plan.Fill(EnDimension.Z, level, 0, 0, 2, 2, plan.Slab);
      plan.Fill(axis, 0, 0, level, 2, 3, plan.Wall);
      plan.Open(new LilFaceRect(axis, 0, 0, level, 2, 2),
        change: spec => spec with { Asset = Catalog.WideDoor, Front = front, Inset = new LilInset(0.6f + shift, Top, 0.6f - shift, 0.05f) });
      return plan;
    }

    /// <summary>The seams on top of floors and thresholds, in order.</summary>
    private static LilPiece[] TopSeams(ThemePlan plan) => SeamsOf(plan.Map).Where(seam => SurfaceOf(seam) == (EnDimension.Z, EnFaceSide.B))
      .OrderBy(seam => seam.Position.X).ThenBy(seam => seam.Position.Y).ToArray();

    [Theory]
    [InlineData(EnDimension.X, EnFaceSide.A)]
    [InlineData(EnDimension.X, EnFaceSide.B)]
    [InlineData(EnDimension.Y, EnFaceSide.A)]
    [InlineData(EnDimension.Y, EnFaceSide.B)]
    public void ThresholdThatContinuesTheFloors_HasTheirSeamAcross_WithEachFloorOnItsSide(EnDimension axis, EnFaceSide front)
    {
      // Act: A door between two themes, seen from either side.
      var plan = Doorway(axis, Continuing(), front).Realize();

      // Assert: One seam per column, in the middle of the wall, on top of the threshold, along the wall, never scaled.
      var seams = TopSeams(plan);
      Assert.Equal(2, seams.Length);
      var along = Vector3.One - Unit(axis) - Unit(EnDimension.Z);
      for (var column = 0; column < seams.Length; column++)
      {
        // Its pivot is at the lower or upper end of the edge, whichever way it runs.
        var middle = seams[column].Position + Vector3.Transform(Vector3.UnitX, seams[column].Rotation) / 2;
        Assert.True(Near(middle, Top * Vector3.UnitZ + (column + 0.5f) * along), $"Middle of seam {column} at {middle}.");
        Assert.Equal(Vector3.One, seams[column].Scale);

        // Assert: The stronger theme's floor seam; each floor's material on its side.
        Assert.Equal(DebugKeys.FloorSeam, plan.KeyOf(seams[column]));
        string[] materials = [DebugKeys.WoodFloor, Catalog.OtherFloor];
        if (Vector3.Dot(Vector3.Transform(Vector3.UnitZ, seams[column].Rotation), Unit(axis)) < 0) Array.Reverse(materials);
        Assert.Equal(materials, new[] { FinishKey(plan.Map, seams[column].Materials.M0), FinishKey(plan.Map, seams[column].Materials.M1) });
      }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-3)]
    public void SeamOnAThreshold_LiesOnItsTop_OnAnyStorey(int level)
    {
      // Act: The same door on another storey.
      var seams = TopSeams(Doorway(EnDimension.Y, Continuing(), level: level).Realize());

      // Assert: At the height of the threshold's top there.
      Assert.Equal(2, seams.Length);
      Assert.All(seams, seam => Assert.True(MathF.Abs(seam.Position.Z - (level + Top)) <= Tolerance, $"At {seam.Position}, expected {level + Top} up."));
    }

    [Fact]
    public void ThresholdOfItsOwnMaterial_HasNone()
    {
      // Act: The debug theme's threshold, brown whatever the floors are.
      var plan = Doorway(EnDimension.Y, new Catalog()).Realize();

      // Assert: It divides the floors itself.
      Assert.Single(plan.Map.Pieces, piece => IsThreshold(plan.Map, piece));
      Assert.Empty(TopSeams(plan));
    }

    [Fact]
    public void FloorsOfOneMaterial_OrOnOneSideOnly_HaveNone()
    {
      // Act/Assert: Nothing changes across the threshold.
      foreach (var plan in new[] { Doorway(EnDimension.Y, Continuing(), after: Catalog.Main), Doorway(EnDimension.Y, Continuing(), hasFloorAfter: false) })
      {
        plan.Realize();
        Assert.Single(plan.Map.Pieces, piece => IsThreshold(plan.Map, piece));
        Assert.Empty(TopSeams(plan));
      }
    }

    [Fact]
    public void BareSolidGround_HasNone()
    {
      // Arrange: Solid ground instead of the second floor.
      var plan = Doorway(EnDimension.Y, Continuing(), hasFloorAfter: false);
      plan.Editor.FillCells(1, new LilBox(new LilPoint(0, 0, -1), new LilPoint(2, 2, 1)), LilCell.Solid(plan.Editor.AddFinish("soil")));

      // Act/Assert: As where ground meets a floor without a door.
      Assert.Empty(TopSeams(plan.Realize()));
    }

    [Fact]
    public void UnevenFloors_HaveOne_BecauseTheThresholdIsLevel()
    {
      // Act: A thick floor beside a thin one.
      var plan = Doorway(EnDimension.Y, Continuing(), isThickBefore: true).Realize();

      // Assert: On its top.
      Assert.Equal([Top, Top], TopSeams(plan).Select(seam => seam.Position.Z));
    }

    [Fact]
    public void ColumnTheThresholdDoesntReach_HasNone()
    {
      // Act: A door of two cells whose frame lies in the second one.
      var plan = Doorway(EnDimension.Y, Continuing(), shift: 0.5f).Realize();

      // Assert: One seam, there.
      var seam = Assert.Single(TopSeams(plan));
      Assert.Equal(1.5f, (seam.Position + Vector3.Transform(Vector3.UnitX, seam.Rotation) / 2).X, 3);
    }

    [Theory]
    [InlineData(0, DebugKeys.FloorSeam)]
    [InlineData(20, Catalog.OtherSeam)]
    public void Asset_ComesFromTheStrongerTheme(int otherRank, string expected)
    {
      // Arrange: The first theme has rank 10.
      var catalog = Continuing();
      catalog.OtherRank = otherRank;

      // Act/Assert: As between floors without a door.
      var plan = Doorway(EnDimension.Y, catalog).Realize();
      Assert.Equal([expected, expected], TopSeams(plan).Select(plan.KeyOf));
    }

    [Fact]
    public void StrongerThemeWithoutAFloorSeam_LeavesNone()
    {
      // Arrange: The stronger theme names no floor seam.
      var catalog = Continuing();
      catalog.Defaults = catalog.Defaults with { Seams = catalog.Defaults.Seams! with { Floor = null } };

      // Act/Assert: None, though the other one has one.
      Assert.Empty(TopSeams(Doorway(EnDimension.Y, catalog).Realize()));
    }

    [Fact]
    public void SeamsGo_WithTheDoor_AndComeBack_WithTheFloorsMaterial()
    {
      // Arrange: A door, realized.
      var plan = Doorway(EnDimension.Y, Continuing());
      plan.Realize();
      Assert.Equal(2, TopSeams(plan).Length);

      // Act/Assert: Paint one floor like the other: none. Take the paint off: back.
      var wood = plan.Editor.AddFinish(DebugKeys.WoodFloor);
      plan.Fill(EnDimension.Z, 0, 0, 0, 2, 2, plan.Slab, finishB: wood);
      plan.RealizeAndCompare();
      Assert.Empty(TopSeams(plan));
      plan.Fill(EnDimension.Z, 0, 0, 0, 2, 2, plan.Slab);
      plan.RealizeAndCompare();
      Assert.Equal(2, TopSeams(plan).Length);

      // Act/Assert: Wall the door up: none.
      plan.Editor.RemoveOpening(1);
      plan.RealizeAndCompare();
      Assert.Empty(TopSeams(plan));
    }
  }

  #endregion

  #region Updates

  /// <summary>Changes that add and remove seams.</summary>
  public sealed class UpdateTests
  {
    [Theory]
    [MemberData(nameof(Surfaces), MemberType = typeof(SeamPiecesTests))]
    public void WallStandingOnAChunkBorder_TakesItsSeamAway_AndGivesItBack(EnDimension normal, EnDimension across, EnFaceSide side)
    {
      // Arrange: Two faces beside an edge where four chunks meet.
      var plan = Pair(normal, across).Realize();
      var (_, u, v) = FaceAddressing.FromPoint(across, new LilPoint(0, 0, 0).Move(normal, side == EnFaceSide.A ? -1 : 0));

      // Act/Assert: A boundary on the edge, then none again; each time as a full realization.
      plan.Fill(across, 0, u, v, 1, 1, across == EnDimension.Z ? plan.Slab : plan.Wall).RealizeAndCompare();
      AssertSides(plan, normal, side.Opposite());
      plan.Fill(across, 0, u, v, 1, 1, 0).RealizeAndCompare();
      AssertSides(plan, normal, Sides);
    }

    [Theory]
    [MemberData(nameof(Surfaces), MemberType = typeof(SeamPiecesTests))]
    public void OwnerChanged_InAnyCellAroundTheEdge_RedoesIt(EnDimension normal, EnDimension across, EnFaceSide side)
    {
      // Arrange: Two faces beside an edge where four chunks meet.
      var plan = Pair(normal, across).Realize();
      var cell = new LilPoint(0, 0, 0).Move(normal, side == EnFaceSide.A ? -1 : 0);

      // Act: The other room's cell on one side of the plane joins the first room.
      plan.Editor.SetOwner(1, cell, 1);
      plan.RealizeAndCompare();

      // Assert: No seam there any more.
      AssertSides(plan, normal, side.Opposite());
    }

    [Fact]
    public void DoorChangedByGroundInTheNextChunk_RedoesTheSeamUnderIt()
    {
      // Arrange: Two floors at a corner of chunks and a door between them that starts right on them.
      var plan = new ThemePlan().Split(EnDimension.X, Catalog.Main, Catalog.Other);
      plan.Fill(EnDimension.Z, 0, -1, 0, 2, 1, plan.Slab).Fill(EnDimension.X, 0, -1, 0, 2, 3, plan.Wall);
      plan.Open(new LilFaceRect(EnDimension.X, 0, -1, 0, 2, 2),
        change: spec => spec with { Asset = Catalog.WideDoor, Inset = new LilInset(0.6f, ThemePlan.SlabThickness / 2, 0.6f, 0.1f) });
      plan.Realize();
      var floor = (EnDimension.Z, EnFaceSide.B);
      Assert.Contains(SeamsOf(plan.Map), seam => SurfaceOf(seam) == floor);

      // Act: Solid ground in the door's other column, lower than the slabs, in a chunk the edge doesn't touch.
      plan.Editor.SetCell(1, new LilPoint(0, -1, -1), LilCell.Solid());
      plan.RealizeAndCompare();

      // Assert: Now a threshold reaches down there and covers the edge.
      Assert.DoesNotContain(SeamsOf(plan.Map), seam => SurfaceOf(seam) == floor);
    }

    [Fact]
    public void EdgeAtTheCoordinateLimit_HasOneOnItsInnerSideOnly()
    {
      // Arrange: Two walls on the first plane a map can have.
      var plan = new ThemePlan();
      const int low = CoordinateLimits.MinCell;
      plan.Area(new LilBox(new LilPoint(0, low, 0), new LilPoint(1, 1, 1)));
      plan.Area(new LilBox(new LilPoint(1, low, 0), new LilPoint(1, 1, 1)), Catalog.Other);
      plan.Fill(EnDimension.Y, low, 0, 0, 2, 1, plan.Wall);

      // Act/Assert: None beyond the limit; the source of the inner one holds only cells that can exist.
      plan.RealizeAndCompare();
      AssertSides(plan, EnDimension.Y, EnFaceSide.B);
      Assert.All(SeamsOf(plan.Map), seam => Assert.Equal(low, seam.Source.Box!.Value.Min.Y));
    }
  }

  #endregion
}
