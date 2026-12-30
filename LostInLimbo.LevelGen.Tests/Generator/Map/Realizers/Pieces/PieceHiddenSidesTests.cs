using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>
/// Tests of <see cref="PieceHiddenSides"/> and <see cref="PieceBoxes"/>: which sides of panels and fillers are marked as hidden, and
/// which rims get strips, on hand-made maps and after edits.
/// </summary>
public sealed class PieceHiddenSidesTests
{
  #region Helpers

  /// <summary>The four thin sides of a panel, along its local axes.</summary>
  private const EnPieceSides Rims = EnPieceSides.MinX | EnPieceSides.MaxX | EnPieceSides.MinZ | EnPieceSides.MaxZ;

  /// <summary>A map of one space whose cells around the origin all belong to one area, with walls set by hand.</summary>
  private sealed class Plan
  {
    /// <summary>Boundary types: opaque walls and slabs of two thicknesses, and a glass wall as thick as the thin one.</summary>
    public readonly ushort Wall, ThickWall, Slab, ThickSlab, Glass;

    /// <summary>The catalog.</summary>
    public ThmCatalog Catalog { get; }

    /// <summary>Create without faces.</summary>
    /// <param name="catalog">The catalog; null for the test catalog.</param>
    /// <param name="theme">Key of the area's theme; null for none.</param>
    /// <param name="seed">Seed of the map, from which that of the area follows.</param>
    public Plan(ThmCatalog? catalog = null, string? theme = null, long seed = 1)
    {
      Editor = new LevelMapEditor(new LilMap(), seed);
      Catalog = catalog ?? TestCatalogs.Realizer.Shared;
      Editor.AddSpace();
      var area = Editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"], Theme = theme });
      Editor.FillOwners(1, new LilBox(new LilPoint(-20, -20, -8), new LilPoint(80, 40, 28)), area);
      const EnBoundaryFlags opaque = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
      ushort Type(string key, EnBoundaryKind kind, float thickness, EnBoundaryFlags flags) =>
        Editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = key, Kind = kind, Flags = flags, Thickness = thickness });
      Wall = Type("wall", EnBoundaryKind.Wall, 0.2f, opaque);
      ThickWall = Type("wall.thick", EnBoundaryKind.Wall, 0.5f, opaque);
      Slab = Type("slab", EnBoundaryKind.Slab, 0.2f, opaque);
      ThickSlab = Type("slab.thick", EnBoundaryKind.Slab, 0.4f, opaque);
      Glass = Type("glass", EnBoundaryKind.Wall, 0.2f, EnBoundaryFlags.BlocksMovement);
    }

    /// <summary>Editor of the map.</summary>
    public LevelMapEditor Editor { get; }

    /// <summary>The map.</summary>
    public LilMap Map => Editor.Map;

    /// <summary>Put a boundary on a rect of faces.</summary>
    public Plan Fill(EnDimension axis, int plane, int minU, int minV, int sizeU, int sizeV, ushort type)
    {
      Editor.FillFaces(1, new LilFaceRect(axis, plane, minU, minV, sizeU, sizeV), new LilFace(type, 0, 0, 0));
      return this;
    }

    /// <summary>Cut a window, door or hole; returns its id. Seen from its front its model isn't turned round.</summary>
    public int Cut(LilFaceRect rect, LilInset inset, EnOpeningKind kind = EnOpeningKind.Window, string? asset = null) => Editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = 1, Rect = rect, Kind = kind, Inset = inset, PassableFrom = EnOpeningPass.Both, Asset = asset, Front = PanelFrame.FrontOf(rect.Axis, false),
    });

    /// <summary>Make a cell solid.</summary>
    public Plan Solid(int x, int y, int z)
    {
      Editor.SetCell(1, new LilPoint(x, y, z), LilCell.Solid());
      return this;
    }

    /// <summary>Realize.</summary>
    public Plan Realize()
    {
      RealizerMaps.Realize(Editor, Catalog);
      return this;
    }

    /// <summary>Whether a piece is wall fill beside an opening's frame.</summary>
    public bool IsWallFill(LilPiece piece) => piece.Source.Kind == EnPieceSource.Opening && KeyOf(Map, piece) == TestCatalogs.Realizer.Fill && !IsRimStrip(Map, piece);

    /// <summary>
    /// The hidden sides of a piece along its local axes; of a panel, whose rims are always marked, only those without strips. Checks
    /// that a visible rim has one strip per half.
    /// </summary>
    public EnPieceSides HiddenOf(LilPiece piece)
    {
      if (RectOf(Map, piece) is not { } rect) return piece.HiddenSides;
      Assert.True((piece.HiddenSides & Rims) == Rims, $"The rims of {piece} should be marked, since strips show them.");
      PanelFrame.TryRead(piece.Rotation, out var normal, out var isTurned);
      var (panelSide, span) = SpanOf(piece);
      EnFaceSide? side = IsWallFill(piece) ? panelSide : null;
      var hidden = piece.HiddenSides;
      foreach (var strips in Map.Pieces.Where(strip => strip.Source == piece.Source && IsRimStrip(Map, strip) && LiesOn(strip, rect, span, side))
        .GroupBy(FacingOf))
      {
        var facing = (EnPieceSides)(1 << Enumerable.Range(0, 6).First(bit => Vector3.Dot(strips.Key, (bit % 2 == 0 ? -1 : 1) * Unit((EnDimension)(bit / 2))) > 0.9f));
        Assert.True(strips.Count() == (IsWallFill(piece) ? 1 : 2), $"{strips.Count()} strips on side {facing} of {piece}.");
        hidden &= ~PanelFrame.ToLocal(facing, normal, isTurned);
      }
      return hidden;
    }

    /// <summary>Whether a strip lies on the edge of a panel's rectangle, on the panel's own side when it shows only one.</summary>
    private static bool LiesOn(LilPiece strip, LilFaceRect rect, PlaneSpan span, EnFaceSide? side)
    {
      var middle = strip.Position + Vector3.Transform(new Vector3(strip.Scale.X, 0, strip.Scale.Z) / 2, strip.Rotation);
      var (n, u, v) = PanelFrame.FromWorld(rect.Axis, middle);
      if (side is { } own && (n > rect.Plane) != (own == EnFaceSide.B)) return false;
      return u >= span.MinU - Tolerance && u <= span.MaxU + Tolerance && v >= span.MinV - Tolerance && v <= span.MaxV + Tolerance;
    }

    /// <summary>The panel at in-plane coordinates of a plane.</summary>
    public LilPiece Panel(EnDimension axis, int plane, int u, int v) =>
      Assert.Single(PanelsOf(Map, new LilFaceRect(axis, plane, u, v, 1, 1)));

    /// <summary>The panels.</summary>
    public IEnumerable<LilPiece> Panels => Map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces && !IsRimStrip(Map, piece));

    /// <summary>The notch fillers.</summary>
    public IEnumerable<LilPiece> Fillers => Map.Pieces.Where(IsNotchFiller);
  }

  /// <summary>Assert the hidden sides of a piece, see <see cref="Plan.HiddenOf"/>.</summary>
  private static void AssertHidden(Plan plan, EnPieceSides expected, LilPiece piece, string what)
  {
    var hidden = plan.HiddenOf(piece);
    Assert.True(hidden == expected, $"{what}: hidden {hidden}, expected {expected}.");
  }

  /// <summary>Key of the window <see cref="WithWindow"/> adds, and of its lining.</summary>
  private const string Special = "test.window.special", SpecialLining = "test.window.special.lining";

  /// <summary>A catalog with a window of a size and frame in the middle of the wall, whose lining closes some edges through the wall.</summary>
  private static ThmCatalog WithWindow(float width, float height, LilInset frame, EnOpeningEdges closes)
  {
    var catalog = new TestCatalogs.Realizer();
    catalog.Assets[SpecialLining] = catalog.Assets[TestCatalogs.Realizer.WideLining];
    catalog.Assets[Special] = catalog.Assets[TestCatalogs.Realizer.RowRightTwin] with
    {
      Clear = new ThmClear(width, height), Frame = frame,
      Components = closes == EnOpeningEdges.None ? [] : [new ThmOpeningComponent { Asset = SpecialLining, Place = EnOpeningPlace.Through, Closes = closes }],
    };
    return catalog.Create();
  }

  /// <summary>Number of hidden sides.</summary>
  private static int Count(EnPieceSides sides) => BitOperations.PopCount((uint)sides);

  #endregion

  /// <summary>Hidden sides after one full realization.</summary>
  public sealed class HandMadeMapTests
  {
    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    [InlineData(EnDimension.Z)]
    public void PanelsInLine_HideTheRimsBetweenThem_AlongLocalAxes(EnDimension axis)
    {
      // Arrange/Act: 2 × 2 panels on one plane, realized.
      var plan = new Plan();
      plan.Fill(axis, 0, 0, 0, 2, 2, axis == EnDimension.Z ? plan.Slab : plan.Wall).Realize();

      // Assert: Local X runs along U and local Z along V on every axis; free ends and large sides stay.
      AssertHidden(plan, EnPieceSides.MaxX | EnPieceSides.MaxZ, plan.Panel(axis, 0, 0, 0), "(0, 0)");
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxZ, plan.Panel(axis, 0, 1, 0), "(1, 0)");
      AssertHidden(plan, EnPieceSides.MaxX | EnPieceSides.MinZ, plan.Panel(axis, 0, 0, 1), "(0, 1)");
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MinZ, plan.Panel(axis, 0, 1, 1), "(1, 1)");
    }

    [Theory]
    [InlineData(EnDimension.X, EnPieceSides.MaxY, EnPieceSides.MinY)]
    [InlineData(EnDimension.Y, EnPieceSides.MinY, EnPieceSides.MaxY)]
    [InlineData(EnDimension.Z, EnPieceSides.MaxY, EnPieceSides.MinY)]
    public void PanelAgainstSolidCells_HidesItsLargeSideThere(EnDimension axis, EnPieceSides sideA, EnPieceSides sideB)
    {
      // Arrange: One panel on plane 1; a solid cell before it (side A), behind it (side B), or both.
      void AssertSides(EnPieceSides expected, bool before, bool behind, string what)
      {
        var plan = new Plan();
        plan.Fill(axis, 1, 0, 0, 1, 1, axis == EnDimension.Z ? plan.Slab : plan.Wall);
        if (before) plan.Editor.SetCell(1, FaceAddressing.ToPoint(axis, 0, 0, 0), LilCell.Solid());
        if (behind) plan.Editor.SetCell(1, FaceAddressing.ToPoint(axis, 1, 0, 0), LilCell.Solid());
        AssertHidden(plan, expected, plan.Realize().Panel(axis, 1, 0, 0), what);
      }

      // Act/Assert: The local side that faces the solid cell; the rims lie on the cells' planes and stay.
      AssertSides(sideA, true, false, "Solid before");
      AssertSides(sideB, false, true, "Solid behind");

      // Act/Assert: A panel between solid cells isn't drawn at all.
      var buried = new Plan();
      buried.Fill(axis, 1, 0, 0, 1, 1, axis == EnDimension.Z ? buried.Slab : buried.Wall);
      foreach (var layer in new[] { 0, 1 }) buried.Editor.SetCell(1, FaceAddressing.ToPoint(axis, layer, 0, 0), LilCell.Solid());
      Assert.Empty(PanelsOf(buried.Realize().Map, new LilFaceRect(axis, 1, 0, 0, 1, 1)));
    }

    [Fact]
    public void LoneWall_HidesNothing()
    {
      // Arrange/Act: One panel.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).Realize();

      // Assert: Everything shows.
      AssertHidden(plan, EnPieceSides.None, plan.Panel(EnDimension.Y, 0, 0, 0), "Lone wall");
    }

    [Fact]
    public void PanelsOfDifferentThickness_OnlyTheThickerOnesRimStays()
    {
      // Arrange: A thin and a thick wall in line.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).Fill(EnDimension.Y, 0, 1, 0, 1, 1, plan.ThickWall);

      // Act: Realize.
      plan.Realize();

      // Assert: The thin one's end lies within the thick one, not the other way round.
      AssertHidden(plan, EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 0, 0, 0), "Thin wall");
      AssertHidden(plan, EnPieceSides.None, plan.Panel(EnDimension.Y, 0, 1, 0), "Thick wall");
    }

    [Fact]
    public void GlassWall_HidesNothingBesideIt_ButItsOwnRimIsHidden()
    {
      // Arrange: An opaque and a see-through wall in line, equally thick.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).Fill(EnDimension.Y, 0, 1, 0, 1, 1, plan.Glass);

      // Act: Realize.
      plan.Realize();

      // Assert: The wall's end shows through the glass.
      AssertHidden(plan, EnPieceSides.None, plan.Panel(EnDimension.Y, 0, 0, 0), "Opaque wall");
      AssertHidden(plan, EnPieceSides.MinX, plan.Panel(EnDimension.Y, 0, 1, 0), "Glass wall");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosedHouseWithPartitions_ShowsNoRim_AndFillersOnlyTheirOuterSides(bool isThick)
    {
      // Arrange: A closed 4 × 4 × 2 house: L corners of walls and slabs all around; inside two walls that cross at
      // (2, 2), T joints where they meet the outer walls, floor and roof.
      var plan = new Plan();
      var (wall, slab) = isThick ? (plan.ThickWall, plan.ThickSlab) : (plan.Wall, plan.Slab);
      foreach (var plane in new[] { 0, 4 }) plan.Fill(EnDimension.X, plane, 0, 0, 4, 2, wall).Fill(EnDimension.Y, plane, 0, 0, 4, 2, wall);
      plan.Fill(EnDimension.Z, 0, 0, 0, 4, 4, slab).Fill(EnDimension.Z, 2, 0, 0, 4, 4, slab);
      plan.Fill(EnDimension.X, 2, 0, 0, 4, 2, plan.Wall).Fill(EnDimension.Y, 2, 0, 0, 4, 2, plan.Wall);

      // Act: Realize.
      plan.Realize();

      // Assert: Panels show exactly their two large sides.
      foreach (var panel in plan.Panels) AssertHidden(plan, Rims, panel, $"Panel {panel.Source.Rect}");

      // Assert: Fillers close the outer edges: two sides show along an edge, three at one of the 8 corners.
      var visible = plan.Fillers.Select(filler => 6 - Count(filler.HiddenSides)).ToArray();
      Assert.True(visible.Length > 8, $"{visible.Length} fillers.");
      Assert.True(visible.All(count => count is 2 or 3), $"Visible sides per filler: {string.Join(", ", visible)}.");
      Assert.True(visible.Count(count => count == 3) == 8, $"{visible.Count(count => count == 3)} fillers show three sides.");

      // Assert: They face away from the house, whose middle is (2, 2, 1).
      foreach (var filler in plan.Fillers)
      {
        var middle = filler.Position + filler.Scale / 2 - new Vector3(2, 2, 1);
        foreach (var (side, outward) in new[]
          {
            (EnPieceSides.MinX, -middle.X), (EnPieceSides.MaxX, middle.X), (EnPieceSides.MinY, -middle.Y), (EnPieceSides.MaxY, middle.Y),
            (EnPieceSides.MinZ, -middle.Z), (EnPieceSides.MaxZ, middle.Z),
          })
          Assert.True((filler.HiddenSides & side) != 0 || outward > 0, $"Filler at {filler.Position}, size {filler.Scale}, shows {side} toward the inside.");
      }
    }

    [Fact]
    public void HoleInAWall_LeavesItsFourSidesOpen()
    {
      // Arrange: A 3 × 3 wall with a hole in the middle.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), default, EnOpeningKind.Hole);

      // Act: Realize.
      plan.Realize();

      // Assert: Each neighbor shows its rim toward the hole and its free outer one.
      AssertHidden(plan, EnPieceSides.MinZ | EnPieceSides.MaxZ, plan.Panel(EnDimension.Y, 0, 0, 1), "Left");
      AssertHidden(plan, EnPieceSides.MinZ | EnPieceSides.MaxZ, plan.Panel(EnDimension.Y, 0, 2, 1), "Right");
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 0, 1, 0), "Below");
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 0, 1, 2), "Above");
    }

    [Fact]
    public void RoofReachingPastItsWall_ShowsItsEdge_NotTheWallsTop()
    {
      // Arrange: A wall on plane y = 2 with a roof on it that ends one cell past it.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 2, 0, 0, 3, 1, plan.Wall).Fill(EnDimension.Z, 1, 0, 0, 3, 3, plan.Slab);

      // Act: Realize.
      plan.Realize();

      // Assert: The roof's outermost blocks show the rim at y = 3; the wall's top is under the roof.
      AssertHidden(plan, Rims & ~EnPieceSides.MaxZ, plan.Panel(EnDimension.Z, 1, 1, 2), "Roof's edge");
      AssertHidden(plan, Rims, plan.Panel(EnDimension.Z, 1, 1, 1), "Roof beside the wall");
      AssertHidden(plan, Rims & ~EnPieceSides.MinZ, plan.Panel(EnDimension.Y, 2, 1, 0), "Wall");
    }

    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    public void WallAroundAWindow_HidesItsRimsOnlyWhereItsLiningClosesThem(EnDimension axis)
    {
      // Arrange: A 3 × 3 wall with a window in the middle that has a jamb at minimum U and a sill, nothing else, both lined.
      var frame = new LilInset(0.1f, 0.05f, 0, 0);
      var plan = new Plan(WithWindow(0.9f, 0.95f, frame, EnOpeningEdges.MinU | EnOpeningEdges.MinV));
      plan.Fill(axis, 0, 0, 0, 3, 3, plan.Wall);
      plan.Cut(new LilFaceRect(axis, 0, 1, 1, 1, 1), frame, asset: Special);

      // Act: Realize.
      plan.Realize();

      // Assert: Hidden toward jamb and sill; open toward the clear area on the two other sides.
      AssertHidden(plan, EnPieceSides.MinZ | EnPieceSides.MaxZ | EnPieceSides.MaxX, plan.Panel(axis, 0, 0, 1), "At the jamb");
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxX | EnPieceSides.MaxZ, plan.Panel(axis, 0, 1, 0), "At the sill");
      AssertHidden(plan, EnPieceSides.MinZ | EnPieceSides.MaxZ, plan.Panel(axis, 0, 2, 1), "At the open side");
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(axis, 0, 1, 2), "At the open top");
    }

    [Theory]
    [InlineData(EnFaceSide.A, false)]
    [InlineData(EnFaceSide.B, true)]
    public void EdgesALiningCloses_SwapWhenTheOpeningIsTurned(EnFaceSide front, bool isAtMinU)
    {
      // Arrange: A lining on the model's −X side only, in a window seen from either side of a wall on plane Y.
      var plan = new Plan(WithWindow(0.8f, 0.8f, new LilInset(0.1f, 0.1f, 0.1f, 0.1f), EnOpeningEdges.MinU));
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      plan.Editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), Kind = EnOpeningKind.Window, Inset = new LilInset(0.1f, 0.1f, 0.1f, 0.1f),
        Asset = Special, Front = front,
      });

      // Act: Realize.
      plan.Realize();

      // Assert: Seen from the front, the closed edge is the left one.
      var closed = (plan.HiddenOf(plan.Panel(EnDimension.Y, 0, 0, 1)) & EnPieceSides.MaxX) != 0;
      var other = (plan.HiddenOf(plan.Panel(EnDimension.Y, 0, 2, 1)) & EnPieceSides.MinX) != 0;
      Assert.Equal((isAtMinU, !isAtMinU), (closed, other));
    }

    [Fact]
    public void ThinFrame_LeavesTheRimsVisible_LiningHidesThem_AndALeafHidesNothing()
    {
      // Arrange: A wall 3 wide with a door in the middle whose frame is thinner than the wall: with lining and leaf, and without.
      Plan Build(string asset, LilInset inset)
      {
        var plan = new Plan();
        plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
        plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 0, 1, 2), inset, EnOpeningKind.Doorway, asset);
        return plan.Realize();
      }
      var (lined, thin) = (
        Build(TestCatalogs.Realizer.WideDoor, new LilInset(0.1f, 0.2f, 0.1f, 0.1f)),
        Build(TestCatalogs.Realizer.LeftDoor, new LilInset(TestCatalogs.Realizer.NarrowJamb, 0.1f, 1 - TestCatalogs.Realizer.NarrowJamb - TestCatalogs.Realizer.LeftDoorWidth, 0.1f)));

      // Act/Assert: Only the lined one covers the wall beside it, up to its lintel.
      Assert.True((lined.HiddenOf(lined.Panel(EnDimension.Y, 0, 0, 1)) & EnPieceSides.MaxX) != 0, "The lining covers the rim beside it.");
      Assert.True((thin.HiddenOf(thin.Panel(EnDimension.Y, 0, 0, 1)) & EnPieceSides.MaxX) == 0, "A thin frame doesn't.");

      // Act/Assert: Nor does a leaf that would fill the clear area, seen in a wall right over the clear area.
      var leafOnly = new TestCatalogs.Realizer().Change(TestCatalogs.Realizer.WideDoor,
        door => door with { Frame = default(LilInset), Clear = new ThmClear(1, 2), Components = [door.Components.Single(component => component.Moves)] });
      var plan = new Plan(leafOnly.Create());
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 0, 1, 2), default, EnOpeningKind.Doorway, TestCatalogs.Realizer.WideDoor);
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxX, plan.Realize().Panel(EnDimension.Y, 0, 1, 2), "Above the leaf");
    }

    [Fact]
    public void AlternativeOfAFace_CoversAsDeepAsTheOneDrawn()
    {
      // Arrange: A door whose back face is deep enough to cover the wall beside it, or hardly there. One of them is drawn by seed.
      const string thin = "tests.face.thin", deep = "tests.face.deep";
      var catalog = new TestCatalogs.Realizer();
      catalog.Assets[thin] = catalog.Assets[TestCatalogs.Realizer.WideLeaf] with { Depth = 0.01f };
      catalog.Assets[deep] = catalog.Assets[TestCatalogs.Realizer.WideLeaf] with { Depth = ThemePlan.WallThickness };
      catalog.Change(TestCatalogs.Realizer.WideDoor, door => door with
      {
        Place = EnOpeningPlace.Front, Depth = 0.01f,
        Components = [new ThmOpeningComponent { Asset = thin, Place = EnOpeningPlace.Back, Alternatives = [new ThmAlternative { Asset = deep }] }],
      });
      var drawn = new HashSet<bool>();
      for (var seed = 1; seed <= 20; seed++)
      {
        var plan = new Plan(catalog.Create(), TestCatalogs.Realizer.Main, seed);
        plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
        var id = plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 0, 1, 2), new LilInset(0.1f, 0.2f, 0.1f, 0.1f), EnOpeningKind.Doorway, TestCatalogs.Realizer.WideDoor);

        // Act: Realize.
        plan.Realize();

        // Assert: The rim beside it is hidden just when the deep one stands there.
        var isDeep = plan.Map.Pieces.Any(piece => piece.Source.Id == id && plan.Map.Strings[piece.AssetKey] == deep);
        Assert.Equal(isDeep, (plan.HiddenOf(plan.Panel(EnDimension.Y, 0, 0, 1)) & EnPieceSides.MaxX) != 0);
        drawn.Add(isDeep);
      }
      Assert.Equal(2, drawn.Count);
    }

    [Fact]
    public void JambCutOffByTheClearArea_DoesntHideTheWholeRimAbove()
    {
      // Arrange: A window with lined jambs but no lintel: the wall above touches the jambs' tops and the clear area.
      var frame = new LilInset(0.2f, 0.1f, 0.2f, 0);
      var plan = new Plan(WithWindow(0.6f, 0.9f, frame, EnOpeningEdges.MinU | EnOpeningEdges.MaxU));
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), frame, asset: Special);

      // Act/Assert: Partly covered is not hidden.
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxX, plan.Realize().Panel(EnDimension.Y, 0, 1, 2), "Above");
    }

    [Fact]
    public void OpeningsAndEntities_HaveNoHiddenSides()
    {
      // Arrange: A window whose frame lies in a wall, and a crate in the corner of a floor and that wall.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall).Fill(EnDimension.Z, 0, 0, 0, 3, 3, plan.Slab);
      plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), new LilInset(0.05f, 0.05f, 0.05f, 0.05f));
      var crate = plan.Editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "crate", Box = new(new(-0.3f, -0.3f, 0), new(0.3f, 0.3f, 0.6f)), Occupancy = EnOccupancy.Body,
      });
      plan.Editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = crate, SpaceId = 1, Position = new(0.5f, 0.5f, 0), Anchor = new(0, 0, 0), Mount = EnMount.Floor,
        Rotation = Quaternion.Identity,
      });

      // Act: Realize.
      plan.Realize();

      // Assert: The consumer draws both whole, and every strip.
      var others = plan.Map.Pieces.Except(plan.Panels).Except(plan.Fillers).ToArray();
      Assert.True(others.Except(RimStripsOf(plan.Map)).Count() == 2, $"{others.Length} pieces.");
      Assert.All(others, piece => Assert.Equal(EnPieceSides.None, piece.HiddenSides));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PlaceholderRoom_HidesNoSpotThatCanBeSeen(long seed)
    {
      // Arrange: A completed placeholder map: opaque boxes of its panels, wall fill and fillers, and its openings' frames as the
      // outline less the clear area.
      var map = CompletedWorld(seed).Map;
      var strips = RimStripsOf(map).ToLookup(strip => strip.Source);
      var boxes = map.Pieces.Select(piece => (Piece: piece, Box: BoxOf(map, piece))).Where(entry => entry.Box is not null)
        .Select(entry => (entry.Piece, Box: entry.Box!.Value)).ToList();
      const float step = 0.002f; // more than the tolerance
      const float rounding = 0.0001f; // spots lie on joints between boxes too
      var hiddenSides = 0;

      // Act/Assert: Just outside many spots of every hidden side lies another box, or the spot lies on another drawn side.
      foreach (var (piece, box) in boxes.Where(entry => entry.Piece.HiddenSides != EnPieceSides.None))
      {
        var size = box.Max - box.Min;
        foreach (var (side, normal, u, v) in new[]
          {
            (EnPieceSides.MinX, -Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ), (EnPieceSides.MaxX, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
            (EnPieceSides.MinY, -Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ), (EnPieceSides.MaxY, Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ),
            (EnPieceSides.MinZ, -Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY), (EnPieceSides.MaxZ, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY),
          })
        {
          if (!IsHidden(piece, box, normal)) continue;
          hiddenSides++;
          var middle = (box.Min + box.Max) / 2 + normal * MathF.Abs(Vector3.Dot(size, normal)) / 2;
          for (var i = -4; i <= 4; i++)
          for (var j = -4; j <= 4; j++)
          {
            var spot = middle + u * (Vector3.Dot(size, u) - 2 * step) * i / 8 + v * (Vector3.Dot(size, v) - 2 * step) * j / 8;
            var isCovered = boxes.Any(other => !ReferenceEquals(other.Piece, piece) && (Holds(other.Box, other.Piece, spot + normal * step)
              || (Holds(other.Box, other.Piece, spot - normal * step) && !IsHidden(other.Piece, other.Box, normal))));
            Assert.True(isCovered, $"Seed {seed}: {piece} hides {side}, but {spot} can be seen.");
          }
        }
      }
      Assert.True(hiddenSides > 200, $"Only {hiddenSides} hidden sides.");

      // A panel's rim is hidden when it has no strip; its other sides and those of fillers when they are marked.
      bool IsHidden(LilPiece piece, (Vector3 Min, Vector3 Max) box, Vector3 direction) =>
        IsMarked(piece, direction) && !strips[piece.Source].Any(strip => Near(FacingOf(strip), direction)
          && MathF.Abs(Vector3.Dot(strip.Position, direction) - MathF.Max(Vector3.Dot(box.Min, direction), Vector3.Dot(box.Max, direction))) <= Tolerance);

      bool Holds((Vector3 Min, Vector3 Max) box, LilPiece piece, Vector3 spot) =>
        Vector3.Min(spot, box.Min - new Vector3(rounding)) == box.Min - new Vector3(rounding)
        && Vector3.Max(spot, box.Max + new Vector3(rounding)) == box.Max + new Vector3(rounding) && !IsClear(map, piece, spot);
    }

    /// <summary>Whether a piece marks its side facing a world direction as hidden, by turning each of its local sides.</summary>
    private static bool IsMarked(LilPiece piece, Vector3 direction)
    {
      (EnPieceSides Side, Vector3 Outward)[] sides =
      [
        (EnPieceSides.MinX, -Vector3.UnitX), (EnPieceSides.MaxX, Vector3.UnitX), (EnPieceSides.MinY, -Vector3.UnitY),
        (EnPieceSides.MaxY, Vector3.UnitY), (EnPieceSides.MinZ, -Vector3.UnitZ), (EnPieceSides.MaxZ, Vector3.UnitZ),
      ];
      return (piece.HiddenSides & sides.Single(side => Vector3.Dot(Vector3.Transform(side.Outward, piece.Rotation), direction) > 0.9f).Side) != 0;
    }

    /// <summary>The box of a panel, wall fill, filler, door or window (clear area included); null for other pieces.</summary>
    private static (Vector3 Min, Vector3 Max)? BoxOf(LilMap map, LilPiece piece)
    {
      if (IsNotchFiller(piece)) return (piece.Position, piece.Position + piece.Scale);
      if (RectOf(map, piece) is not { } rect || IsRimStrip(map, piece)) return null;
      var half = map.BoundaryTypes[map.Spaces[0].GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType].Thickness / 2;
      var key = KeyOf(map, piece);
      if (key == DebugKeys.FillPanel)
      {
        var (side, fill) = SpanOf(piece);
        return Box(fill, side == EnFaceSide.B ? 0 : -half, side == EnFaceSide.A ? 0 : half);
      }
      if (piece.Source.Kind == EnPieceSource.Faces) return Box(PlaneSpan.Of(rect), -half, half);
      if (DebugThemeCatalog.Shared.Assets.Assets[key] is not { Kind: EnThmAssetKind.Opening } model) return null;
      // A door closes the wall all through, a window only as deep as it is.
      var depth = model.Components.Count > 0 ? half : model.Depth!.Value / 2;
      return Box(OutlineOf(map, piece.Source.Id, DebugThemeCatalog.Shared), -depth, depth);

      (Vector3 Min, Vector3 Max) Box(PlaneSpan span, float min, float max) =>
        (PanelFrame.ToWorld(rect.Axis, rect.Plane + min, span.MinU, span.MinV), PanelFrame.ToWorld(rect.Axis, rect.Plane + max, span.MaxU, span.MaxV));
    }

    /// <summary>Whether a spot lies in the clear area of a door or window, or below a door's.</summary>
    private static bool IsClear(LilMap map, LilPiece piece, Vector3 spot)
    {
      if (piece.Source.Kind != EnPieceSource.Opening || KeyOf(map, piece) == DebugKeys.FillPanel) return false;
      var (outline, frame) = (OutlineOf(map, piece.Source.Id, DebugThemeCatalog.Shared), DebugThemeCatalog.Shared.Assets.Assets[KeyOf(map, piece)].Frame!.Value);
      var (_, u, v) = PanelFrame.FromWorld(map.Openings[piece.Source.Id - 1].Rect.Axis, spot);
      return u > outline.MinU + frame.MinU && u < outline.MaxU - frame.MaxU && v > outline.MinV + frame.MinV && v < outline.MaxV - frame.MaxV;
    }
  }

  /// <summary>The boxes of doors and windows.</summary>
  public sealed class FrameTests
  {
    /// <summary>Number of frame boxes of an opening in a realized plan.</summary>
    private static int Bands(Plan plan, int opening)
    {
      var boxes = new HiddenSides();
      var context = new PieceContext(plan.Editor, new ThemeResolver(plan.Catalog), new DirtyChunks(plan.Map));
      var pieceBoxes = new PieceBoxes(context);
      var model = ModelOf(plan.Map, opening);
      Assert.True(pieceBoxes.ShapeOf(model) == EnPieceShape.Opening, $"Shape {pieceBoxes.ShapeOf(model)}.");
      pieceBoxes.AddFrame(boxes, context.LayoutOf(plan.Map.Openings[opening - 1]));
      return boxes.Count;
    }

    [Theory]
    [InlineData(0.1f, 0.1f, 0.1f, 0.1f, 4)]
    [InlineData(0.1f, 0f, 0.1f, 0.1f, 3)]
    [InlineData(0f, 0f, 0f, 0f, 0)]
    public void Window_HasABandPerSideOfItsFrame(float minU, float minV, float maxU, float maxV, int expected)
    {
      // Arrange: A window in a 3 × 3 wall.
      var frame = new LilInset(minU, minV, maxU, maxV);
      var plan = new Plan(WithWindow(1 - minU - maxU, 1 - minV - maxV, frame, EnOpeningEdges.None));
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      var window = plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), frame, asset: Special);

      // Act/Assert: One box per side wider than 0.
      Assert.Equal(expected, Bands(plan.Realize(), window));
    }

    [Theory]
    [InlineData(EnOpeningPlace.Middle, 0f, false, false, 4)]
    [InlineData(EnOpeningPlace.Front, 0f, false, false, 4)]
    [InlineData(EnOpeningPlace.Back, 0f, false, false, 4)]
    [InlineData(EnOpeningPlace.Front, 0.03f, false, false, 4)]
    [InlineData(EnOpeningPlace.Front, 0.06f, false, false, 0)] // stands out of the wall as a whole
    [InlineData(EnOpeningPlace.Back, 0.06f, false, false, 0)]
    [InlineData(EnOpeningPlace.Middle, 0f, true, false, 0)] // stands in the clear area
    [InlineData(EnOpeningPlace.Middle, 0f, false, true, 0)] // may be moved away
    public void Component_CountsWhenItIsFixedOnTheOutline_InsideTheWall(EnOpeningPlace place, float protrusion, bool hasAnchor, bool moves, int expected)
    {
      // Arrange: A window with a frame of 0.1 m whose only depth is that of a component, 0.05 m.
      var frame = new LilInset(0.1f, 0.1f, 0.1f, 0.1f);
      var catalog = new TestCatalogs.Realizer();
      catalog.Assets[SpecialLining] = catalog.Assets[TestCatalogs.Realizer.WideLeaf] with { Depth = 0.05f };
      catalog.Assets[Special] = catalog.Assets[TestCatalogs.Realizer.RowRightTwin] with
      {
        Clear = new ThmClear(0.8f, 0.8f), Frame = frame, Depth = null, FrameProtrusion = protrusion,
        Components = [new ThmOpeningComponent { Asset = SpecialLining, Place = place, Anchor = hasAnchor ? Vector2.Zero : null, Moves = moves }],
      };
      var plan = new Plan(catalog.Create());
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      var window = plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), frame, asset: Special);

      // Act/Assert: One box per side of the frame, or none.
      Assert.Equal(expected, Bands(plan.Realize(), window));
    }

    [Theory]
    [InlineData(EnFaceSide.A, EnOpeningPlace.Middle, 1.98f, 2.02f)]
    [InlineData(EnFaceSide.B, EnOpeningPlace.Middle, 1.98f, 2.02f)]
    [InlineData(EnFaceSide.B, EnOpeningPlace.Front, 2.07f, 2.11f)]
    [InlineData(EnFaceSide.B, EnOpeningPlace.Back, 1.89f, 1.93f)]
    [InlineData(EnFaceSide.A, EnOpeningPlace.Front, 1.89f, 1.93f)]
    [InlineData(EnFaceSide.A, EnOpeningPlace.Back, 2.07f, 2.11f)]
    public void DepthRange_ReachesFromThePlaceIntoTheWall_AndOutByTheProtrusion(EnFaceSide front, EnOpeningPlace place, float min, float max)
    {
      // Arrange: A window whose frame stands 0.01 m out of a 0.2 m wall on plane 2.
      var catalog = new TestCatalogs.Realizer();
      catalog.Assets[Special] = catalog.Assets[TestCatalogs.Realizer.RowRightTwin] with { FrameProtrusion = 0.01f };
      var plan = new Plan(catalog.Create());
      plan.Fill(EnDimension.Y, 2, 0, 0, 3, 3, plan.Wall);
      var window = plan.Cut(new LilFaceRect(EnDimension.Y, 2, 1, 1, 1, 1), new LilInset(0.05f, 0.05f, 0.05f, 0.05f), asset: Special);
      plan.Map.Openings[window - 1].Front = front;
      var context = new PieceContext(plan.Editor, new ThemeResolver(plan.Catalog), new DirtyChunks(plan.Map));

      // Act: The range of something 0.04 m deep.
      var range = context.LayoutOf(plan.Map.Openings[window - 1]).DepthRange(place, 0.04f);

      // Assert: Lower end first.
      Assert.True(MathF.Abs(range.Min - min) <= Tolerance && MathF.Abs(range.Max - max) <= Tolerance, $"{range}, expected {min}..{max}.");
    }

    [Fact]
    public void LiningWithoutAFrameWidth_StillClosesTheEdge()
    {
      // Arrange: A window without a visible frame, lined on all four sides.
      var plan = new Plan(WithWindow(1, 1, default, EnOpeningEdges.MinU | EnOpeningEdges.MinV | EnOpeningEdges.MaxU | EnOpeningEdges.MaxV));
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      var window = plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), default, asset: Special);

      // Act/Assert: Four boxes, and nothing around the window shows its rim.
      Assert.Equal(4, Bands(plan.Realize(), window));
      Assert.True((plan.HiddenOf(plan.Panel(EnDimension.Y, 0, 0, 1)) & EnPieceSides.MaxX) != 0, "The rim beside it.");
    }

    [Fact]
    public void Door_CountsItsLining_NotItsLeafNorTheFramesStandingOutOfTheWall()
    {
      // Arrange: A debug door, whose front and back frames lie on the wall's surfaces.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      var door = plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 0, 1, 2), new LilInset(0.1f, 0.1f, 0.1f, 0.1f), EnOpeningKind.Doorway);

      // Act/Assert: Two jambs and a lintel.
      const int closedEdges = 3;
      Assert.Equal(closedEdges, Bands(plan.Realize(), door));
    }
  }

  /// <summary>Realization after edits.</summary>
  public sealed class UpdateTests
  {
    /// <summary>Assert that a realized plan has the pieces of its full realization, hidden sides included, in any order.</summary>
    private static void AssertLikeFull(Plan plan) => RealizerMaps.AssertLikeFull(plan.Map, plan.Catalog);

    /// <summary>Realize after an edit; returns the chunks a consumer must redraw.</summary>
    private static LilPoint[] RealizeAfter(Plan plan, Action edit)
    {
      var drawn = plan.Map.RealizedRevision;
      edit();
      Assert.True(RealizerMaps.Realize(plan.Editor, plan.Catalog), "Nothing to realize.");
      return [.. plan.Map.Spaces[0].ChunksChangedSince(drawn)];
    }

    /// <summary>A realized wall along X through chunks 0 and 1, one cell high.</summary>
    private static Plan LongWall()
    {
      var plan = new Plan();
      return plan.Fill(EnDimension.Y, 4, 4, 1, 24, 1, plan.Wall).Realize();
    }

    [Fact]
    public void WallRemovedInTheNextChunk_ChangesOnlyTheNeighborsSides_AndStampsItsChunk()
    {
      // Arrange: Panels 15 and 16 of a wall lie in different chunks.
      var plan = LongWall();
      var before = plan.Panel(EnDimension.Y, 4, 16, 1);
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxX, before, "Before");

      // Act: Take panel 15 out.
      var redrawn = RealizeAfter(plan, () => plan.Fill(EnDimension.Y, 4, 15, 1, 1, 1, 0));

      // Assert: The same piece shows its end now, and both chunks are redrawn.
      var after = plan.Panel(EnDimension.Y, 4, 16, 1);
      Assert.True(ReferenceEquals(before, after), "Panel 16 should not be redone.");
      AssertHidden(plan, EnPieceSides.MaxX, after, "After");
      Assert.True(redrawn.SequenceEqual([new LilPoint(0, 0, 0), new LilPoint(1, 0, 0)]), $"Redrawn: {string.Join(", ", redrawn)}.");
      AssertLikeFull(plan);
    }

    [Fact]
    public void EditThatChangesNoNeighborsSides_StampsNoNeighborChunk()
    {
      // Arrange: The wall again.
      var plan = LongWall();
      var finish = plan.Editor.AddFinish("paint");

      // Act: Paint panel 16, right beside the chunk border.
      var redrawn = RealizeAfter(plan,
        () => plan.Editor.SetFace(1, new LilFaceRef(new LilPoint(16, 4, 1), EnDimension.Y), new LilFace(plan.Wall, finish, finish, 0)));

      // Assert: Only its own chunk.
      Assert.True(redrawn.SequenceEqual([new LilPoint(1, 0, 0)]), $"Redrawn: {string.Join(", ", redrawn)}.");
      AssertLikeFull(plan);
    }

    [Fact]
    public void SolidCellInTheNextChunk_HidesTheWallsSide()
    {
      // Arrange: A wall on plane x = 16, whose faces belong to chunk 1.
      var plan = new Plan();
      plan.Fill(EnDimension.X, 16, 4, 1, 1, 1, plan.Wall).Realize();

      // Act/Assert: Fill the cell before it, in chunk 0: the wall's side there is hidden.
      RealizeAfter(plan, () => plan.Solid(15, 4, 1));
      AssertHidden(plan, EnPieceSides.MaxY, plan.Panel(EnDimension.X, 16, 4, 1), "Solid");
      AssertLikeFull(plan);
      // Act: Empty it again.
      RealizeAfter(plan, () => plan.Editor.SetCell(1, new LilPoint(15, 4, 1), default));

      // Assert: The side shows again.
      AssertHidden(plan, EnPieceSides.None, plan.Panel(EnDimension.X, 16, 4, 1), "Emptied");
      AssertLikeFull(plan);
    }

    [Fact]
    public void WideWindow_EditFarFromItsPosition_ReachesItsWallFill()
    {
      // Arrange: A 40 m wide opening with a small window in the middle, next to a column of walls that hides the end of the wall fill
      // beside it. The fill on side A reaches from chunk 2, where its position is, through chunk 1 to the edge of chunk 0.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 4, 14, 0, 44, 3, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 4, 16, 0, 40, 2), default);
      plan.Realize();
      LilPiece Fill() => Assert.Single(plan.Map.Pieces, piece => plan.IsWallFill(piece) && SpanOf(piece) is { Side: EnFaceSide.A, Span: { MinU: 16, SizeV: > 1 } });
      const EnPieceSides towardMinX = EnPieceSides.MaxX; // the fill faces −Y, so it is turned round
      var fill = Fill();
      Assert.True(fill.Position.X > 32, $"The fill's position is {fill.Position}.");
      Assert.True((plan.HiddenOf(fill) & towardMinX) != 0, $"Before: hidden {plan.HiddenOf(fill)}.");

      // Act: Turn the walls at its far end, in chunk 0, into glass.
      RealizeAfter(plan, () => plan.Fill(EnDimension.Y, 4, 15, 0, 1, 2, plan.Glass));

      // Assert: The fill isn't redone, but has a strip at that end.
      Assert.True(ReferenceEquals(fill, Fill()), "The fill should not be redone.");
      Assert.True((plan.HiddenOf(fill) & towardMinX) == 0, $"After: hidden {plan.HiddenOf(fill)}.");
      AssertLikeFull(plan);
    }

    [Fact]
    public void HighWindow_EditFarFromItsPosition_ReachesItsWallFill()
    {
      // Arrange: A 12 m high opening with a small window at its foot: wall fill over it, with a column of walls beside it, in the
      // next chunks. The fill's position lies in the lowest layer of chunks.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 4, 15, 0, 4, 14, plan.Wall).Fill(EnDimension.X, 16, 4, 0, 2, 14, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 4, 16, 0, 1, 12), new LilInset(0.05f, 0.05f, 0.05f, 11.05f));
      plan.Realize();
      LilPiece Fill() => Assert.Single(plan.Map.Pieces, piece => plan.IsWallFill(piece) && SpanOf(piece) is { Side: EnFaceSide.A, Span.SizeV: > 10 });
      const EnPieceSides towardMinX = EnPieceSides.MaxX; // the fill faces −Y, so it is turned round
      var fill = Fill();
      Assert.True(fill.Position.Z < 4, $"The fill's position is {fill.Position}.");
      Assert.True((plan.HiddenOf(fill) & towardMinX) != 0, $"Before: hidden {plan.HiddenOf(fill)}.");

      // Act: Turn the wall beside its top, two layers of chunks higher, into glass.
      RealizeAfter(plan, () => plan.Fill(EnDimension.Y, 4, 15, 10, 1, 1, plan.Glass));

      // Assert: The fill isn't redone, but has a strip on its side.
      Assert.True(ReferenceEquals(fill, Fill()), "The fill should not be redone.");
      Assert.True((plan.HiddenOf(fill) & towardMinX) == 0, $"After: hidden {plan.HiddenOf(fill)}.");
      AssertLikeFull(plan);
    }

    [Fact]
    public void WallRedoneBesideTheTopOfAHighWindow_StaysHiddenByItsJamb()
    {
      // Arrange: A 12 m high window with lined jambs, right behind the chunk border x = 16. Its position lies in the lowest layer.
      var frame = new LilInset(0.15f, 0, 0.15f, 0);
      var plan = new Plan(WithWindow(0.7f, 12, frame, EnOpeningEdges.MinU | EnOpeningEdges.MaxU));
      plan.Fill(EnDimension.Y, 4, 15, 0, 3, 14, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 4, 16, 0, 1, 12), frame, asset: Special);
      plan.Realize();
      const EnPieceSides hidden = EnPieceSides.MaxX | EnPieceSides.MinZ | EnPieceSides.MaxZ;
      var before = plan.Panel(EnDimension.Y, 4, 15, 10);
      AssertHidden(plan, hidden, before, "Before");

      // Act: Paint the wall beside its top, before the border and two layers of chunks higher, so that only it is redone.
      var finish = plan.Editor.AddFinish("paint");
      RealizeAfter(plan, () => plan.Editor.SetFace(1, new LilFaceRef(new LilPoint(15, 4, 10), EnDimension.Y), new LilFace(plan.Wall, finish, finish, 0)));

      // Assert: The window, which wasn't redone, still covers the wall's side.
      var after = plan.Panel(EnDimension.Y, 4, 15, 10);
      Assert.False(ReferenceEquals(before, after), "The wall should be redone.");
      AssertHidden(plan, hidden, after, "After");
      AssertLikeFull(plan);
    }

    [Fact]
    public void SolidCellsBeforeAWallsEnd_InTheNextChunk_CoverIt()
    {
      // Arrange: A wall that starts at the chunk border x = 16, with solid cells before its end, in chunk 0.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 4, 16, 1, 3, 1, plan.Wall).Solid(15, 3, 1).Solid(15, 4, 1).Realize();
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 4, 16, 1), "Before");

      // Act/Assert: Redone, it is still covered by them.
      var finish = plan.Editor.AddFinish("paint");
      RealizeAfter(plan, () => plan.Editor.SetFace(1, new LilFaceRef(new LilPoint(16, 4, 1), EnDimension.Y), new LilFace(plan.Wall, finish, finish, 0)));
      AssertHidden(plan, EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 4, 16, 1), "Painted");
      AssertLikeFull(plan);

      // Act/Assert: With one of them emptied, it shows its end.
      RealizeAfter(plan, () => plan.Editor.SetCell(1, new LilPoint(15, 3, 1), default));
      AssertHidden(plan, EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 4, 16, 1), "Emptied");
      AssertLikeFull(plan);
    }

    [Fact]
    public void ThickerSlabUnderOneEndOfAWideWindow_ChangesItsWallFillEverywhere()
    {
      // Arrange: A 40 m wide opening with a small window and a floor under it.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 4, 0, -1, 42, 4, plan.Wall).Fill(EnDimension.Z, 0, 0, 3, 42, 2, plan.Slab);
      plan.Cut(new LilFaceRect(EnDimension.Y, 4, 1, 0, 40, 2), new LilInset(0, 0.15f, 0, 0));
      plan.Realize();

      // Act: One thicker block of floor at its near end.
      RealizeAfter(plan, () => plan.Fill(EnDimension.Z, 0, 1, 3, 1, 1, plan.ThickSlab));

      // Assert: Like a full realization, also at the far end.
      AssertLikeFull(plan);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RandomEdits_AcrossChunkBorders_EqualFullRealizationAfterEach(int seed)
    {
      // Arrange: Random walls, slabs, glass and solid cells around the point where eight chunks meet.
      var random = new Random(seed);
      var plan = new Plan();
      var origin = new LilPoint(14, 14, 2);
      LilPoint Cell() => new(origin.X + random.Next(4), origin.Y + random.Next(4), origin.Z + random.Next(4));
      void Edit()
      {
        var cell = Cell();
        if (random.Next(5) == 0)
        {
          plan.Editor.SetCell(1, cell, random.Next(2) == 0 ? LilCell.Solid() : default);
          return;
        }
        var axis = (EnDimension)random.Next(3);
        ushort[] types = axis == EnDimension.Z ? [plan.Slab, plan.ThickSlab] : [plan.Wall, plan.ThickWall, plan.Glass];
        plan.Editor.SetFace(1, new LilFaceRef(cell, axis), random.Next(4) == 0 ? default : new LilFace(types[random.Next(types.Length)], 0, 0, 0));
      }
      for (var edit = 0; edit < 120; edit++) Edit();
      plan.Realize();

      for (var round = 0; round < 60; round++)
      {
        // Act: One to three edits, then realization.
        for (var edits = random.Next(1, 4); edits > 0; edits--) Edit();
        plan.Realize();

        // Assert: The same pieces, hidden sides included.
        AssertLikeFull(plan);
      }
    }

    [Fact]
    public void SecondSpace_IsLookedAtByItself()
    {
      // Arrange: Two spaces with a wall panel each at coordinates that lie beside each other.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall);
      plan.Editor.AddSpace();
      var area = plan.Editor.AddArea(new LilAreaSpec { SpaceId = 2, Tags = ["s.room"] });
      plan.Editor.FillOwners(2, new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 4)), area);
      plan.Editor.SetFace(2, new LilFaceRef(new LilPoint(1, 0, 0), EnDimension.Y), new LilFace(plan.Wall, 0, 0, 0));

      // Act: Realize.
      plan.Realize();

      // Assert: Neither hides anything of the other.
      Assert.True(plan.Panels.Count() == 2, $"{plan.Map.Pieces.Count} pieces.");
      foreach (var space in new[] { 1, 2 })
        Assert.True(RimStripsOf(plan.Map).Count(strip => strip.SpaceId == space) == 8, $"Space {space}: two strips on each of four rims.");
    }
  }
}
