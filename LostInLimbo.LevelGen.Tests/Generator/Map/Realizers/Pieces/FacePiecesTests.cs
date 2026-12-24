using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="FacePieces"/>: panels, half panels and bare surfaces of solid cells.</summary>
public sealed class FacePiecesTests
{
  /// <summary>Assert that the halves of a face show a key and material to each side, lying on the wall's surfaces and facing away from it.</summary>
  private static void AssertHalves(ThemePlan plan, EnDimension axis, float thickness, (string Key, string Material) a, (string Key, string Material) b)
  {
    var panels = plan.Panels(axis, 0, 0, 0);
    Assert.True(panels.Length == 2, $"{axis}: {panels.Length} panels.");
    foreach (var (sign, expected) in new[] { (-1, a), (1, b) })
    {
      var panel = Assert.Single(panels, piece => Near(FacingOf(piece), sign * Unit(axis)));
      Assert.Equal(expected, (plan.KeyOf(panel), FinishKey(plan.Map, panel.Materials.M0)));
      Assert.True(panel.Scale == Vector3.One, $"{axis}: half panels keep their size, got {panel.Scale}.");
      var (_, span) = SpanOf(panel);
      Assert.True(Near(span, new PlaneSpan(0, 1, 0, 1)), $"{axis}: covers {span}.");
      Assert.True(MathF.Abs(PanelFrame.FromWorld(axis, panel.Position).N - sign * thickness / 2) <= Tolerance, $"{axis}: lies at {panel.Position}.");
    }
  }

  #region Panels

  /// <summary>Faces with a boundary.</summary>
  public sealed class PanelTests
  {
    [Fact]
    public void OneTheme_GivesOnePiecePerFace_AtItsCorner_AsDeepAsTheBoundary_AndNoneInOpenings()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      Realize(editor);
      var map = editor.Map;
      var faces = map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces && !IsRimStrip(map, piece)).ToList();

      // Assert: 21 faces less 3 in openings; each piece sits at its face's minimum corner, by its boundary's kind and thickness.
      Assert.True(faces.Count == 18, $"{faces.Count} panels.");
      foreach (var piece in faces)
      {
        var rect = piece.Source.Rect!.Value; // Faces sources always carry a rect.
        var corner = FaceAddressing.ToPoint(rect.Axis, rect.Plane, rect.MinU, rect.MinV);
        var isSlab = rect.Axis == EnDimension.Z;
        Assert.True(rect.SizeU == 1 && rect.SizeV == 1, $"Rect {rect} is not 1 × 1.");
        Assert.True(KeyOf(map, piece) == (isSlab ? Catalog.Slab : Catalog.Wall), $"Rect {rect}: key {KeyOf(map, piece)}.");
        Assert.True(Near(piece.Position, new Vector3(corner.X, corner.Y, corner.Z)) && piece.Rotation == PanelFrame.Rotation(rect.Axis),
          $"Rect {rect}: {piece.Position}, rotation {piece.Rotation}.");
        Assert.True(Near(piece.Scale, new Vector3(1, isSlab ? SlabThickness : WallThickness, 1)), $"Rect {rect}: scale {piece.Scale}.");
      }

      // Assert: No panel under the doorway or the window.
      var cut = new[] { new LilFaceRect(EnDimension.X, 0, 1, 0, 1, 1), new LilFaceRect(EnDimension.X, 0, 1, 1, 1, 1),
        new LilFaceRect(EnDimension.Y, 0, 2, 1, 1, 1) };
      Assert.True(!faces.Any(piece => cut.Contains(piece.Source.Rect!.Value)), "A face cut by an opening got a piece.");
    }

    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    [InlineData(EnDimension.Z)]
    public void OneThemeOnBothSides_IsOnePiece_ThatShowsEachSidesMaterial(EnDimension axis)
    {
      // Arrange: One theme, a face painted differently on its two sides.
      var plan = new ThemePlan().Split(axis, Catalog.Main, Catalog.Main);
      var (red, blue) = (plan.Editor.AddFinish("red"), plan.Editor.AddFinish("blue"));
      plan.Fill(axis, 0, 0, 0, 1, 1, axis == EnDimension.Z ? plan.Slab : plan.Wall, red, blue);

      // Act: Realize.
      var panel = plan.Realize().Panel(axis, 0, 0, 0);

      // Assert: Side A's finish toward the negative direction, side B's toward the positive one.
      Assert.Equal(axis == EnDimension.Z ? Catalog.Slab : Catalog.Wall, plan.KeyOf(panel));
      Assert.Equal(("red", "blue"), (plan.MaterialToward(panel, -Unit(axis)), plan.MaterialToward(panel, Unit(axis))));
    }

    [Theory]
    [InlineData(EnDimension.X, Catalog.OtherWallpaper, DebugKeys.Wallpaper)]
    [InlineData(EnDimension.Y, Catalog.OtherWallpaper, DebugKeys.Wallpaper)]
    [InlineData(EnDimension.Z, Catalog.OtherCeiling, DebugKeys.WoodFloor)]
    public void TwoThemes_GiveEachSideItsOwnHalfPanel_OnItsSurface(EnDimension axis, string materialA, string materialB)
    {
      // Arrange: Two enclosed themes that meet at a thick wall or slab.
      var plan = new ThemePlan().Split(axis, Catalog.Other, Catalog.Main);
      plan.Fill(axis, 0, 0, 0, 1, 1, axis == EnDimension.Z ? plan.ThickSlab : plan.ThickWall);

      // Act: Realize.
      plan.Realize();

      // Assert: Each side shows its own theme.
      AssertHalves(plan, axis, axis == EnDimension.Z ? ThemePlan.ThickSlabThickness : ThemePlan.ThickWallThickness, (Catalog.OtherHalf, materialA),
        (Catalog.Half, materialB));
    }

    [Theory]
    [InlineData(null, DebugKeys.Facade)]
    [InlineData(Catalog.Yard, DebugKeys.Facade)]
    public void Facade_BelongsToItsBuilding_WhateverLiesOutside(string? outside, string expected)
    {
      // Arrange: A building, with free void or an open theme with its own facade outside.
      var plan = new ThemePlan().Split(EnDimension.X, outside, Catalog.Main);
      plan.Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Wall);

      // Act: Realize.
      var panel = plan.Realize().Panel(EnDimension.X, 0, 0, 0);

      // Assert: One piece of the building, its facade outside.
      Assert.Equal(Catalog.Wall, plan.KeyOf(panel));
      Assert.Equal((expected, DebugKeys.Wallpaper), (plan.MaterialToward(panel, -Vector3.UnitX), plan.MaterialToward(panel, Vector3.UnitX)));
    }

    [Fact]
    public void SlabTop_IsARoofUnderFreeVoid_AndAFloorUnderAnOwnedOpenCell()
    {
      // Arrange: A flat with free void above one cell of its roof and an open balcony above the next.
      var plan = new ThemePlan();
      var flat = plan.Area(new LilBox(new LilPoint(0, 0, -2), new LilPoint(4, 4, 2)), subtheme: Catalog.Flat);
      plan.Area(LilBox.FromCell(new LilPoint(1, 0, 0)), theme: null, zone: Catalog.Balcony, parent: flat);
      plan.Fill(EnDimension.Z, 0, 0, 0, 2, 1, plan.Slab);

      // Act: Realize.
      plan.Realize();

      // Assert: Both are ceilings below.
      var (roof, floor) = (plan.Panel(EnDimension.Z, 0, 0, 0), plan.Panel(EnDimension.Z, 0, 1, 0));
      Assert.Equal((DebugKeys.Ceiling, DebugKeys.Roof), (plan.MaterialToward(roof, -Vector3.UnitZ), plan.MaterialToward(roof, Vector3.UnitZ)));
      Assert.Equal((DebugKeys.Ceiling, DebugKeys.WoodFloor), (plan.MaterialToward(floor, -Vector3.UnitZ), plan.MaterialToward(floor, Vector3.UnitZ)));
    }

    [Fact]
    public void SlabBottom_OverAnOpenTheme_BelongsToTheFloorAboveIt()
    {
      // Arrange: A building on stilts over a yard.
      var plan = new ThemePlan().Split(EnDimension.Z, Catalog.Yard, Catalog.Main);
      plan.Fill(EnDimension.Z, 0, 0, 0, 1, 1, plan.Slab);

      // Act: Realize.
      var panel = plan.Realize().Panel(EnDimension.Z, 0, 0, 0);

      // Assert: Its underside, not the yard's.
      Assert.Equal((Catalog.Slab, DebugKeys.Fundament), (plan.KeyOf(panel), plan.MaterialToward(panel, -Vector3.UnitZ)));
    }

    [Fact]
    public void ZoneWithItsOwnWallpaper_ShowsItOnItsSideOnly()
    {
      // Arrange: A bathroom beside another room of a flat.
      var plan = new ThemePlan();
      var flat = plan.Area(new LilBox(new LilPoint(-4, 0, 0), new LilPoint(4, 4, 4)), subtheme: Catalog.Flat);
      plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 4)), theme: null, zone: Catalog.Bath, parent: flat);
      plan.Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Wall);

      // Act: Realize.
      var panel = plan.Realize().Panel(EnDimension.X, 0, 0, 0);

      // Assert: The panel is the theme's on both sides, the material isn't.
      Assert.Equal((DebugKeys.Wallpaper, Catalog.Tiles), (plan.MaterialToward(panel, -Vector3.UnitX), plan.MaterialToward(panel, Vector3.UnitX)));
    }

    [Theory]
    [InlineData(null, Catalog.OtherWall, Catalog.OtherFacade)]
    [InlineData(EnFaceSide.A, Catalog.Wall, DebugKeys.Facade)]
    public void ChosenDominantSide_DecidesOutsideSurfaces(EnFaceSide? chosen, string key, string facade)
    {
      // Arrange: A wall between two open places: a balcony, and a yard, whose theme has the higher rank.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(-4, 0, 0), new LilPoint(4, 4, 4)), zone: Catalog.Balcony);
      plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 4)), Catalog.Yard);
      plan.Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Wall, dominant: chosen);

      // Act: Realize.
      var panel = plan.Realize().Panel(EnDimension.X, 0, 0, 0);

      // Assert: Both sides are outside, so the dominant one gives the panel and the facade.
      Assert.Equal((key, facade, facade), (plan.KeyOf(panel), plan.MaterialToward(panel, -Vector3.UnitX), plan.MaterialToward(panel, Vector3.UnitX)));
    }

    [Theory]
    [InlineData(ThemePlan.WallThickness, false)]
    [InlineData(ThemePlan.ThickWallThickness, true)]
    public void ReliefHalfPanel_KeepsItsDepth_InEveryWall(float thickness, bool isThick)
    {
      // Arrange: Walls that only have a half panel standing 5 cm out of the wall.
      var plan = new ThemePlan(new Catalog().ChangeWalls(walls => walls with { TwoSided = null, Half = Catalog.ReliefHalf }).Create())
        .Split(EnDimension.Y, Catalog.Main, Catalog.Main);
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, isThick ? plan.ThickWall : plan.Wall);

      // Act/Assert: One on each surface, never scaled.
      AssertHalves(plan.Realize(), EnDimension.Y, thickness, (Catalog.ReliefHalf, DebugKeys.Wallpaper), (Catalog.ReliefHalf, DebugKeys.Wallpaper));
    }

    [Fact]
    public void FaceBetweenTwoSolidCells_HasNoPiece_AndOneBesideASolidCellShowsOnlyItsOpenSide()
    {
      // Arrange: A wall with solid cells on both sides, and one between themes with a solid cell on side A.
      var plan = new ThemePlan().Split(EnDimension.X, Catalog.Other, Catalog.Main);
      plan.Fill(EnDimension.X, 0, 0, 0, 2, 1, plan.Wall);
      plan.Editor.FillCells(1, new LilBox(new LilPoint(-1, 0, 0), new LilPoint(1, 2, 1)), LilCell.Solid(0));
      plan.Editor.SetCell(1, new LilPoint(0, 0, 0), LilCell.Solid(0));

      // Act: Realize.
      plan.Realize();

      // Assert: Nothing between the solid cells; the other takes the open side's look on both sides, so it stays one piece.
      Assert.Empty(plan.Panels(EnDimension.X, 0, 0, 0));
      var panel = plan.Panel(EnDimension.X, 0, 1, 0);
      Assert.Equal((Catalog.Wall, DebugKeys.Wallpaper), (plan.KeyOf(panel), plan.MaterialToward(panel, Vector3.UnitX)));
    }
  }

  #endregion

  #region See-through and missing

  /// <summary>Glass walls, and faces without a theme or panel.</summary>
  public sealed class SpecialPanelTests
  {
    [Fact]
    public void GlassWall_BetweenTwoThemes_IsOnePieceOfTheDominantOne()
    {
      // Arrange: A see-through wall between two enclosed themes.
      var plan = new ThemePlan().Split(EnDimension.X, Catalog.Other, Catalog.Main);
      plan.Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Glass);

      // Act: Realize.
      var panel = plan.Realize().Panel(EnDimension.X, 0, 0, 0);

      // Assert: The dominant theme's two-sided panel and materials on both sides.
      Assert.Equal((Catalog.Wall, DebugKeys.Wallpaper, DebugKeys.Wallpaper),
        (plan.KeyOf(panel), plan.MaterialToward(panel, -Vector3.UnitX), plan.MaterialToward(panel, Vector3.UnitX)));
    }

    [Fact]
    public void GlassWall_WithoutATwoSidedPanel_IsMissing()
    {
      // Arrange: A theme whose walls have only half panels.
      var plan = new ThemePlan(new Catalog().ChangeWalls(walls => walls with { TwoSided = null }).Create()).Split(EnDimension.X, Catalog.Main, Catalog.Main);
      plan.Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Glass);

      // Act/Assert: Half panels can't show it, so a stand-in fills the wall.
      var panel = plan.Realize().Panel(EnDimension.X, 0, 0, 0);
      Assert.Equal(DebugKeys.Missing, plan.KeyOf(panel));
      Assert.True(Near(panel.Scale, new Vector3(1, ThemePlan.WallThickness, 1)) && Near(panel.Position, Vector3.Zero), $"{panel}.");
    }

    [Fact]
    public void WallWithoutAThemeOnEitherSide_IsMissing_AndHidesNothing()
    {
      // Arrange: Two walls in line, one in free void and one of a reserved area without a theme; a themed one after them.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(1, 0, 0), new LilPoint(1, 1, 1)), theme: null, role: EnAreaRole.Reserved);
      plan.Area(new LilBox(new LilPoint(2, 0, 0), new LilPoint(1, 1, 1)));
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 1, plan.Wall);

      // Act: Realize; the themeless area stays so, as it isn't a plan's only one.
      Internal.Generator.Map.Realizers.MapRealizer.Realize(plan.Editor, Catalog.Shared);

      // Assert: Stand-ins as large as the wall blocks.
      foreach (var x in new[] { 0, 1 })
      {
        var missing = plan.Panel(EnDimension.Y, 0, x, 0);
        Assert.Equal(DebugKeys.Missing, plan.KeyOf(missing));
        Assert.True(Near(missing.Position, new Vector3(x, 0, 0)) && Near(missing.Scale, new Vector3(1, ThemePlan.WallThickness, 1)), $"{missing}.");
      }

      // Assert: The themed wall shows its end beside one of them: strips on all four rims, two each.
      Assert.Equal(Catalog.Wall, plan.KeyOf(plan.Panel(EnDimension.Y, 0, 2, 0)));
      Assert.Equal(8, RimStripsOf(plan.Map).Length);
    }

    [Fact]
    public void AreaWithoutATheme_CountsAsFreeVoid()
    {
      // Arrange: A building beside an area without a theme, once a reserved one.
      foreach (var role in new[] { EnAreaRole.Normal, EnAreaRole.Reserved })
      {
        var plan = new ThemePlan();
        plan.Area(new LilBox(new LilPoint(0, 0, -2), new LilPoint(1, 1, 2)));
        plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), theme: null, role: role);
        plan.Fill(EnDimension.Z, 0, 0, 0, 1, 1, plan.Slab);

        // Act: Realize.
        Internal.Generator.Map.Realizers.MapRealizer.Realize(plan.Editor, Catalog.Shared);

        // Assert: Its top is a roof.
        Assert.Equal(DebugKeys.Roof, plan.MaterialToward(plan.Panel(EnDimension.Z, 0, 0, 0), Vector3.UnitZ));
      }
    }

    [Fact]
    public void ThemeWithoutPanels_IsMissingOnEachSide()
    {
      // Arrange: A theme that names no panels.
      var catalog = new Catalog();
      catalog.Defaults = catalog.Defaults with { Panels = null };
      var plan = new ThemePlan(catalog.Create()).Split(EnDimension.X, Catalog.Main, Catalog.Main);
      plan.Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Wall);

      // Act: Realize.
      var panels = plan.Realize().Panels(EnDimension.X, 0, 0, 0);

      // Assert: A flat stand-in on each surface.
      Assert.True(panels.Length == 2 && panels.All(panel => plan.KeyOf(panel) == DebugKeys.Missing
        && Near(panel.Scale, new Vector3(1, PieceContext.MinDepth, 1))), string.Join("; ", panels.Select(panel => panel.ToString())));
    }
  }

  #endregion

  #region Looks

  /// <summary>Two-sided panels whose sides would be drawn with different looks.</summary>
  public sealed class LookTests
  {
    /// <summary>A plan of two rooms whose walls look different, found by trying world seeds.</summary>
    private static ThemePlan RoomsOfDifferentLooks(Catalog catalog)
    {
      var probe = new Catalog().AddLooks(EnVariantScope.Area, Catalog.Wall).Create();
      for (var seed = 1; ; seed++)
      {
        // The looks two rooms draw for the panel don't depend on the walls, so ask with one wall in each.
        var lone = new ThemePlan(probe, seed).Split(EnDimension.X, Catalog.Main, Catalog.Main);
        lone.Fill(EnDimension.Y, 0, -4, 0, 1, 1, lone.Wall).Fill(EnDimension.Y, 0, 4, 0, 1, 1, lone.Wall).Realize();
        if (lone.Panel(EnDimension.Y, 0, -4, 0).Variant == lone.Panel(EnDimension.Y, 0, 4, 0).Variant) continue;
        var plan = new ThemePlan(catalog.Create(), seed).Split(EnDimension.X, Catalog.Main, Catalog.Main);
        return plan.Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Wall);
      }
    }

    [Fact]
    public void RoomsWithDifferentLooks_GetHalfPanels()
    {
      // Arrange/Act: Two rooms that draw different looks for the same panel.
      var plan = RoomsOfDifferentLooks(new Catalog().AddLooks(EnVariantScope.Area, Catalog.Wall)).Realize();

      // Assert: Each side is drawn by itself.
      AssertHalves(plan, EnDimension.X, ThemePlan.WallThickness, (Catalog.Half, DebugKeys.Wallpaper), (Catalog.Half, DebugKeys.Wallpaper));
    }

    [Fact]
    public void RoomsWithDifferentLooks_WithoutHalfPanels_StayOnePieceInTheDominantSidesLook()
    {
      // Arrange: The same without half panels.
      var plan = RoomsOfDifferentLooks(new Catalog().AddLooks(EnVariantScope.Area, Catalog.Wall).ChangeWalls(walls => walls with { Half = null }));
      plan.Fill(EnDimension.Y, 0, -4, 0, 1, 1, plan.Wall);

      // Act: Realize.
      plan.Realize();

      // Assert: Side A is dominant between equal paths, so it has the look of its room's other walls.
      Assert.Equal(plan.Panel(EnDimension.Y, 0, -4, 0).Variant, plan.Panel(EnDimension.X, 0, 0, 0).Variant);
    }

    [Fact]
    public void LooksPerPiece_NeverSplitAPanel()
    {
      // Arrange: Panels that draw their looks one by one.
      var plan = RoomsOfDifferentLooks(new Catalog().AddLooks(EnVariantScope.Piece, Catalog.Wall));

      // Act/Assert: One piece.
      Assert.Equal(Catalog.Wall, plan.KeyOf(plan.Realize().Panel(EnDimension.X, 0, 0, 0)));
    }
  }

  #endregion

  #region Solid cells

  /// <summary>Surfaces of solid cells.</summary>
  public sealed class MassTests
  {
    [Fact]
    public void BareSolidCell_ShowsAPanelTowardEveryOpenCell_InItsMaterial()
    {
      // Arrange: Two solid cells beside each other, the first with a material of its own.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(-4, -4, -4), new LilPoint(8, 8, 8)));
      var rock = plan.Editor.AddFinish("rock");
      plan.Editor.SetCell(1, new LilPoint(0, 0, 0), LilCell.Solid(rock));
      plan.Editor.SetCell(1, new LilPoint(1, 0, 0), LilCell.Solid());

      // Act: Realize.
      plan.Realize();

      // Assert: Five sides each, none between them; on the grid planes, facing out.
      Assert.True(plan.Map.Pieces.Count == 10, $"{plan.Map.Pieces.Count} pieces.");
      Assert.Empty(plan.Panels(EnDimension.X, 1, 0, 0));
      foreach (var piece in plan.Map.Pieces)
      {
        var cell = Vector3.Dot(piece.Position, Vector3.UnitX);
        var (side, span) = SpanOf(piece);
        var rect = piece.Source.Rect!.Value;
        var solid = rect.GetCells(side.Opposite()).Min;
        Assert.Equal(Catalog.Mass, plan.KeyOf(piece));
        Assert.True(solid is { Y: 0, Z: 0, X: 0 or 1 }, $"{piece} faces the solid cell {solid}; pivot X {cell}.");
        Assert.Equal(solid.X == 0 ? "rock" : DebugKeys.MassFinish, FinishKey(plan.Map, piece.Materials.M0));
        Assert.True(piece.Scale == Vector3.One && Near(span, PlaneSpan.Of(rect))
          && MathF.Abs(PanelFrame.FromWorld(rect.Axis, piece.Position).N - rect.Plane) <= Tolerance, $"{piece}.");
        Assert.Equal(EnPieceSides.None, piece.HiddenSides);
      }
    }

    [Fact]
    public void FinishOfTheFace_ComesBeforeTheCellsMaterial()
    {
      // Arrange: A solid cell with a material; one of its bare faces is painted.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(-4, -4, -4), new LilPoint(8, 8, 8)));
      var (rock, paint) = (plan.Editor.AddFinish("rock"), plan.Editor.AddFinish("paint"));
      plan.Editor.SetCell(1, new LilPoint(0, 0, 0), LilCell.Solid(rock));
      plan.Editor.SetFace(1, new LilFaceRef(new LilPoint(1, 0, 0), EnDimension.X), new LilFace(0, rock, paint, 0));

      // Act: Realize.
      plan.Realize();

      // Assert: The finish of the open side.
      Assert.Equal("paint", FinishKey(plan.Map, plan.Panel(EnDimension.X, 1, 0, 0).Materials.M0));
    }

    [Fact]
    public void CladSolidCell_ShowsTheWallThereInstead()
    {
      // Arrange: A solid cell with a wall on its +X side.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(-4, -4, -4), new LilPoint(8, 8, 8)));
      plan.Editor.SetCell(1, new LilPoint(0, 0, 0), LilCell.Solid());
      plan.Fill(EnDimension.X, 1, 0, 0, 1, 1, plan.Wall);

      // Act: Realize.
      plan.Realize();

      // Assert: The wall's panel; five bare sides.
      Assert.Equal(Catalog.Wall, plan.KeyOf(plan.Panel(EnDimension.X, 1, 0, 0)));
      Assert.True(plan.Map.Pieces.Count(piece => plan.KeyOf(piece) == Catalog.Mass) == 5, "Five bare sides.");
    }

    [Fact]
    public void SolidGround_IsDrawnByItsArea_OtherwiseByTheOneInFrontOfIt_AndNotInFreeVoid()
    {
      // Arrange: Solid cells: of one theme beside another, of free void beside a theme, and of free void alone.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), Catalog.Other);
      plan.Area(new LilBox(new LilPoint(1, 0, 0), new LilPoint(1, 1, 1)));
      plan.Editor.SetCell(1, new LilPoint(0, 0, 0), LilCell.Solid());
      plan.Editor.SetCell(1, new LilPoint(2, 0, 0), LilCell.Solid());
      plan.Editor.SetCell(1, new LilPoint(6, 0, 0), LilCell.Solid());

      // Act: Realize.
      plan.Realize();

      // Assert: The first in its own material, the second in that of the area in front, only there; the third not at all.
      Assert.Equal(Catalog.OtherMass, FinishKey(plan.Map, plan.Panel(EnDimension.X, 1, 0, 0).Materials.M0));
      Assert.Equal(DebugKeys.MassFinish, FinishKey(plan.Map, plan.Panel(EnDimension.X, 2, 0, 0).Materials.M0));
      Assert.Empty(plan.Panels(EnDimension.X, 3, 0, 0));
      Assert.DoesNotContain(plan.Map.Pieces, piece => piece.Position.X > 5);
    }

    [Fact]
    public void ThemeWithoutAMassPanel_IsMissing()
    {
      // Arrange: A theme that names no panel for solid cells.
      var catalog = new Catalog();
      catalog.Defaults = catalog.Defaults with { Mass = null };
      var plan = new ThemePlan(catalog.Create());
      plan.Area(new LilBox(new LilPoint(-4, -4, -4), new LilPoint(8, 8, 8)));
      plan.Editor.SetCell(1, new LilPoint(0, 0, 0), LilCell.Solid());

      // Act/Assert: Six flat stand-ins.
      plan.Realize();
      Assert.True(plan.Map.Pieces.Count == 6 && plan.Map.Pieces.All(piece => plan.KeyOf(piece) == DebugKeys.Missing), $"{plan.Map.Pieces.Count} pieces.");
    }

    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    [InlineData(EnDimension.Z)]
    public void SolidCellAtAChunkBorder_ShowsItsSurfaceInAChunkWithoutData_AndLosesItAgain(EnDimension axis)
    {
      // Arrange: The last cell of chunk (0, 0, 0) along an axis, realized while nothing is there.
      var plan = new ThemePlan();
      var cell = axis switch { EnDimension.X => new LilPoint(15, 2, 1), EnDimension.Y => new LilPoint(2, 15, 1), _ => new LilPoint(2, 2, 3) };
      plan.Area(LilBox.FromCell(cell));
      plan.Realize();
      var beyond = LilFaceRect.FromFace(new LilFaceRef(cell.Move(axis, 1), axis));

      // Act/Assert: Fill it: the side in the next chunk, which holds no data, is drawn too.
      plan.Editor.SetCell(1, cell, LilCell.Solid());
      plan.RealizeAndCompare();
      Assert.Single(PanelsOf(plan.Map, beyond));

      // Act/Assert: Empty it again: nothing is left.
      plan.Editor.SetCell(1, cell, default);
      plan.RealizeAndCompare();
      Assert.Empty(plan.Map.Pieces);
    }
  }

  #endregion

  #region After edits

  /// <summary>Faces whose look changes with a cell in another chunk.</summary>
  public sealed class UpdateTests
  {
    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    [InlineData(EnDimension.Z)]
    public void OwnerBeforeAChunkBorder_Changed_RedoesTheFaceOnTheBorder(EnDimension axis)
    {
      // Arrange: A wall or slab on a chunk border, whose side A lies in the chunk before it; realized.
      var plan = new ThemePlan();
      var (cell, before) = axis switch
      {
        EnDimension.X => (new LilPoint(16, 2, 1), new LilPoint(15, 2, 1)),
        EnDimension.Y => (new LilPoint(2, 16, 1), new LilPoint(2, 15, 1)),
        _ => (new LilPoint(2, 2, 4), new LilPoint(2, 2, 3)),
      };
      plan.Area(LilBox.FromCell(cell));
      var other = plan.Area(LilBox.FromCell(new LilPoint(0, 0, 0)), Catalog.Other);
      plan.Editor.SetFace(1, new LilFaceRef(cell, axis), new LilFace(axis == EnDimension.Z ? plan.Slab : plan.Wall, 0, 0, 0));
      plan.Realize();
      var rect = LilFaceRect.FromFace(new LilFaceRef(cell, axis));
      Assert.Single(PanelsOf(plan.Map, rect));

      // Act: Give the cell before it to another theme.
      plan.Editor.FillOwners(1, LilBox.FromCell(before), other);

      // Assert: Two halves now, as in a full realization.
      plan.RealizeAndCompare();
      Assert.Equal(2, PanelsOf(plan.Map, rect).Length);
    }
  }

  #endregion
}
