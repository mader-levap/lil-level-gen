using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="OpeningPieces"/> and <see cref="OpeningLayout"/>: models, components, dressings and wall fill of openings.</summary>
public sealed class OpeningPiecesTests
{
  #region Helpers

  /// <summary>Both sides of a wall on either kind of plane.</summary>
  public static TheoryData<EnDimension, EnFaceSide> Walls => new()
  {
    { EnDimension.X, EnFaceSide.A }, { EnDimension.X, EnFaceSide.B }, { EnDimension.Y, EnFaceSide.A }, { EnDimension.Y, EnFaceSide.B },
  };

  /// <summary>Margins of a debug door 1 cell wide and 2 high between two thin slabs, and of a debug window of one cell, meters.</summary>
  private static readonly LilInset DoorInset = new(0.1f, 0.115f, 0.1f, 0.1f), WindowInset = new(0.05f, 0.05f, 0.05f, 0.05f);

  /// <summary>A plan of one theme with a wall on plane 0 of an axis (U −4..4, V 0..4), without floors.</summary>
  private static ThemePlan Wall(EnDimension axis = EnDimension.Y, Catalog? catalog = null, string? themeA = Catalog.Main, string? themeB = Catalog.Main,
    bool isThick = false)
  {
    var plan = new ThemePlan(catalog?.Create()).Split(axis, themeA, themeB);
    return plan.Fill(axis, 0, -4, 0, 8, 4, isThick ? plan.ThickWall : plan.Wall);
  }

  /// <summary>Slabs on planes Z = 0 and 2 on both sides of the wall.</summary>
  private static ThemePlan WithFloors(ThemePlan plan) =>
    plan.Fill(EnDimension.Z, 0, -4, -4, 8, 8, plan.Slab).Fill(EnDimension.Z, 2, -4, -4, 8, 8, plan.Slab);

  /// <summary>Direction from a wall toward one of its sides.</summary>
  private static Vector3 Toward(EnDimension axis, EnFaceSide side) => PanelFrame.SignOf(side) * Unit(axis);

  /// <summary>Assert that a piece of a fixed size lies at a depth over a span, facing a direction.</summary>
  private static void AssertAt(LilPiece piece, EnDimension axis, float n, PlaneSpan span, Vector3 facing)
  {
    var end = piece.Position + Vector3.Transform(new Vector3(span.SizeU, 0, span.SizeV), piece.Rotation);
    var (n1, u1, v1) = PanelFrame.FromWorld(axis, piece.Position);
    var (_, u2, v2) = PanelFrame.FromWorld(axis, end);
    var actual = new PlaneSpan(MathF.Min(u1, u2), MathF.Max(u1, u2), MathF.Min(v1, v2), MathF.Max(v1, v2));
    Assert.True(Near(FacingOf(piece), facing), $"Faces {FacingOf(piece)}, expected {facing}.");
    Assert.True(MathF.Abs(n1 - n) <= Tolerance && Near(actual, span), $"At {n1} over {actual}, expected {n} over {span}.");
  }

  /// <summary>Assert that a threshold fills a span through a wall, turned like a door's model seen from its front.</summary>
  private static void AssertThreshold(LilPiece piece, EnDimension axis, EnFaceSide front, float half, PlaneSpan span)
  {
    var size = new Vector3(span.SizeU, 2 * half, span.SizeV);
    Assert.True(Near(piece.Scale, size), $"Scale {piece.Scale}, expected {size}.");
    AssertAt(piece, axis, 0, span, Toward(axis, front));
  }

  /// <summary>Assert the wall fill of an opening, in any order.</summary>
  private static void AssertFill(LilMap map, int opening, params (EnFaceSide Side, PlaneSpan Span)[] expected)
  {
    var actual = WallFillOf(map, opening).Select(SpanOf).ToList();
    var text = string.Join("; ", actual);
    Assert.True(actual.Count == expected.Length, $"{actual.Count} strips, expected {expected.Length}: {text}.");
    foreach (var strip in expected)
      Assert.True(actual.Exists(other => other.Side == strip.Side && Near(other.Span, strip.Span)), $"No strip {strip} in {text}.");
  }

  #endregion

  #region Models

  /// <summary>Own models and components.</summary>
  public sealed class ModelTests
  {
    [Theory]
    [MemberData(nameof(Walls), MemberType = typeof(OpeningPiecesTests))]
    public void DoorOfTheTheme_StandsWithItsPartsInTheWall_AndLeavesNothingToFill(EnDimension axis, EnFaceSide front)
    {
      // Arrange: A doorway 1 × 2 between slabs in a thick wall, without an asset, seen from one of its sides.
      var plan = WithFloors(Wall(axis, isThick: true));
      var door = plan.Open(new LilFaceRect(axis, 0, 1, 0, 1, 2), change: spec => spec with { Inset = DoorInset, Front = front });

      // Act: Realize.
      plan.Realize();

      // Assert: The frame's front and back on the wall's surfaces, both facing away from it over the outline.
      const float half = ThemePlan.ThickWallThickness / 2;
      var outline = new PlaneSpan(1, 2, 0.115f, 2);
      var (toFront, toBack) = (Toward(axis, front), -Toward(axis, front));
      var sign = PanelFrame.SignOf(front);
      Assert.Equal([DebugKeys.Door, DebugKeys.DoorBack, DebugKeys.DoorLining, DebugKeys.DoorLeaf, DebugKeys.ThresholdSeam], PiecesOfOpening(plan.Map, door).Select(plan.KeyOf));
      AssertAt(PartOf(plan.Map, door, DebugKeys.Door), axis, sign * half, outline, toFront);
      AssertAt(PartOf(plan.Map, door, DebugKeys.DoorBack), axis, -sign * half, outline, toBack);

      // Assert: The lining goes through the wall from its middle; the leaf hangs at the clear area's lower corner, on the front of the frame.
      var lining = PartOf(plan.Map, door, DebugKeys.DoorLining);
      AssertAt(lining, axis, 0, outline, toFront);
      AssertAt(PartOf(plan.Map, door, DebugKeys.DoorLeaf), axis, sign * (half + DebugOpenings.FrameProtrusion), new PlaneSpan(1.1f, 1.9f, 0.115f, 1.9f), toFront);

      // Assert: The threshold fills the gap below, through the wall.
      var threshold = PartOf(plan.Map, door, DebugKeys.ThresholdSeam);
      AssertThreshold(threshold, axis, front, half, new PlaneSpan(1, 2, 0.1f, 0.115f));

      // Assert: Only they are scaled, the lining just to the wall's thickness.
      Assert.True(Near(lining.Scale, new Vector3(1, ThemePlan.ThickWallThickness, 1)), $"Lining scale {lining.Scale}.");
      Assert.All(PiecesOfOpening(plan.Map, door).Except([lining, threshold]), piece => Assert.Equal(Vector3.One, piece.Scale));
    }

    [Theory]
    [InlineData(EnOpeningPlace.Middle, EnFaceSide.B, 0.5f, 0f)]
    [InlineData(EnOpeningPlace.Middle, EnFaceSide.A, 1.3f, 0f)]
    [InlineData(EnOpeningPlace.Front, EnFaceSide.B, 0.5f, 1f)]
    [InlineData(EnOpeningPlace.Front, EnFaceSide.A, 1.3f, -1f)]
    [InlineData(EnOpeningPlace.Back, EnFaceSide.B, 1.3f, -1f)]
    [InlineData(EnOpeningPlace.Back, EnFaceSide.A, 0.5f, 1f)]
    public void Hinge_MovesThePivotAlongThePartsOwnAxes_AndNothingElse(EnOpeningPlace place, EnFaceSide front, float atU, float surface)
    {
      // Arrange: The same door twice, 0.8 m clear from U = 0.5; the leaf of the second has its hinge away from the anchor.
      var offset = new Vector3(-0.015f, 0.055f, 0.02f);
      LilPiece LeafWith(ThmHinge? hinge)
      {
        var catalog = new Catalog().Change(Catalog.WideDoor, door => door with
        {
          Components = [.. door.Components.Select(part => part.Moves ? part with { Place = place, Hinge = hinge } : part)],
        });
        var plan = WithFloors(Wall(catalog: catalog));
        var opening = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2),
          change: spec => spec with { Asset = Catalog.WideDoor, Front = front, Inset = new LilInset(0.3f, 0.1f, 0.5f, 0.3f) });
        return PartOf(plan.Realize().Map, opening, Catalog.WideLeaf);
      }

      // Act: Realize both.
      var (plain, hinged) = (LeafWith(null), LeafWith(new ThmHinge { Offset = offset, OpenAngle = 90f }));

      // Assert: Without a hinge at the anchor; with one, moved as the part itself is turned. It is still closed.
      Assert.True(Near(plain.Position, new Vector3(atU, surface * ThemePlan.WallThickness / 2, 0.1f)), $"{plain.Position}.");
      Assert.True(Near(hinged.Position - plain.Position, Vector3.Transform(offset, plain.Rotation)), $"{hinged.Position - plain.Position}.");
      Assert.Equal((plain.Rotation, plain.Scale), (hinged.Rotation, hinged.Scale));
    }

    [Fact]
    public void DoorInAWiderRect_IsFilledBesideAndAbove_NotBelow()
    {
      // Arrange: A 2 × 2 doorway between slabs, its debug door in the middle.
      var plan = WithFloors(Wall());
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), change: spec => spec with { Inset = new LilInset(0.6f, 0.115f, 0.6f, 0.1f) });

      // Act: Realize.
      plan.Realize();

      // Assert: A strip at each side of the frame on each side of the wall, from the lower slab to the plane of the upper one, in which the frame ends.
      AssertFill(plan.Map, door, (EnFaceSide.A, new PlaneSpan(0, 0.5f, 0.1f, 2)), (EnFaceSide.A, new PlaneSpan(1.5f, 2, 0.1f, 2)),
        (EnFaceSide.B, new PlaneSpan(0, 0.5f, 0.1f, 2)), (EnFaceSide.B, new PlaneSpan(1.5f, 2, 0.1f, 2)));
    }

    [Fact]
    public void SecretDoor_WithoutAnAsset_IsTheThemesSecretOne_CenteredOnTheLowerEdgeOfItsClearArea()
    {
      // Arrange: A secret doorway whose clear area is larger than that of the theme's secret door (0.6 × 1.6 m).
      var plan = WithFloors(Wall());
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2),
        change: spec => spec with { Secret = true, Front = EnFaceSide.B, Inset = new LilInset(0.1f, 0.1f, 0.2f, 0.1f) });

      // Act: Realize.
      plan.Realize();

      // Assert: Clear area 0.15..0.75 on 0.1 with jambs of 0.1 and a lintel of 0.05; the wall around it is filled up to the slab's plane.
      var outline = new PlaneSpan(0.05f, 0.85f, 0.1f, 1.75f);
      AssertAt(PartOf(plan.Map, door, Catalog.SecretDoor), EnDimension.Y, 0, outline, Vector3.UnitY);
      foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B })
      {
        var area = WallFillOf(plan.Map, door).Select(SpanOf).Where(strip => strip.Side == side).Sum(strip => strip.Span.SizeU * strip.Span.SizeV);
        Assert.True(MathF.Abs(area - (1 * 1.9f - outline.SizeU * outline.SizeV)) <= Tolerance, $"Side {side}: {area} m² of wall fill.");
      }
    }

    [Theory]
    [InlineData(EnFaceSide.B, false, Catalog.LeftDoor, Catalog.NarrowJamb, Catalog.WideJamb)]
    [InlineData(EnFaceSide.A, false, Catalog.LeftDoor, Catalog.WideJamb, Catalog.NarrowJamb)]
    [InlineData(EnFaceSide.B, true, Catalog.RightDoor, Catalog.WideJamb, Catalog.NarrowJamb)]
    [InlineData(EnFaceSide.A, true, Catalog.RightDoor, Catalog.NarrowJamb, Catalog.WideJamb)]
    public void UnevenFrame_SwapsItsSides_WhenTurnedOrMirrored(EnFaceSide front, bool isMirrored, string key, float atMinU, float atMaxU)
    {
      // Arrange: A door with a wider jamb on one side in a rect 2 wide, its clear area 0.6..1.3.
      var plan = WithFloors(Wall());
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), change: spec => spec with
      {
        Asset = Catalog.LeftDoor, Front = front, Mirrored = isMirrored, Inset = new LilInset(0.6f, 0.1f, 0.7f, 0.1f),
      });

      // Act: Realize.
      plan.Realize();

      // Assert: The clear area stays where it is; the frame around it is wide where the model has it.
      var outline = new PlaneSpan(0.6f - atMinU, 1.3f + atMaxU, 0.1f, 0.1f + Catalog.LeftDoorHeight + Catalog.Lintel);
      AssertAt(PartOf(plan.Map, door, key), EnDimension.Y, 0, outline, Toward(EnDimension.Y, front));
      Assert.Contains(WallFillOf(plan.Map, door).Select(SpanOf), strip => Near(strip.Span, new PlaneSpan(0, outline.MinU, 0.1f, 2)));
      Assert.Contains(WallFillOf(plan.Map, door).Select(SpanOf), strip => Near(strip.Span, new PlaneSpan(outline.MaxU, 2, 0.1f, 2)));
    }

    [Fact]
    public void AssetWithoutAMirroredTwin_LooksTheSameMirrored()
    {
      // Arrange: A mirrored doorway with the theme's door, which has no twin.
      var plan = WithFloors(Wall());
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), change: spec => spec with { Inset = DoorInset, Mirrored = true });

      // Act/Assert: The door itself.
      Assert.Equal(DebugKeys.Door, plan.KeyOf(ModelOf(plan.Realize().Map, door)));
    }

    [Theory]
    [InlineData(null, EnOpeningKind.Window)]
    [InlineData("no.such.asset", EnOpeningKind.Doorway)]
    [InlineData(DebugKeys.Curtain, EnOpeningKind.Doorway)]
    public void OpeningWithoutAFittingAsset_IsMissing_OverItsClearArea(string? asset, EnOpeningKind kind)
    {
      // Arrange: An opening whose kind has no default, or that names something that is no opening.
      var catalog = new Catalog();
      catalog.Defaults = catalog.Defaults with
      {
        Openings = catalog.Defaults.Openings.Where(pair => pair.Key != EnOpeningKind.Window).ToDictionary(pair => pair.Key, pair => pair.Value),
      };
      var plan = Wall(catalog: catalog, isThick: true);
      var opening = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1), kind,
        spec => spec with { Asset = asset, Front = EnFaceSide.B, Inset = new LilInset(0.1f, 0.2f, 0.3f, 0.1f) });

      // Act: Realize.
      plan.Realize();

      // Assert: A stand-in as deep as the wall over the clear area, and the wall around it.
      var piece = PartOf(plan.Map, opening, DebugKeys.Missing);
      AssertAt(piece, EnDimension.Y, 0, new PlaneSpan(0.1f, 0.7f, 1.2f, 1.9f), Vector3.UnitY);
      Assert.True(Near(piece.Scale, new Vector3(0.6f, ThemePlan.ThickWallThickness, 0.7f)), $"Scale {piece.Scale}.");
      Assert.NotEmpty(WallFillOf(plan.Map, opening));
    }

    [Fact]
    public void ComponentTheCatalogLacks_IsMissing_TheRestIsDrawn()
    {
      // Arrange: A catalog without the lining and leaf of a door.
      var catalog = new Catalog();
      catalog.Assets.Remove(Catalog.WideLining);
      catalog.Assets.Remove(Catalog.WideLeaf);
      var plan = WithFloors(Wall(catalog: catalog));
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), change: spec => spec with { Asset = Catalog.WideDoor, Inset = DoorInset });

      // Act: Realize.
      plan.Realize();

      // Assert: The model, a stand-in for each, one through the wall and one flat, and the threshold.
      var pieces = PiecesOfOpening(plan.Map, door).Where(piece => !plan.KeyOf(piece).EndsWith("fill", StringComparison.Ordinal)).ToList();
      Assert.Equal([Catalog.WideDoor, DebugKeys.Missing, DebugKeys.Missing, DebugKeys.ThresholdSeam], pieces.Select(plan.KeyOf));
      Assert.Equal([ThemePlan.WallThickness, PieceContext.MinDepth], pieces.Skip(1).Take(2).Select(piece => piece.Scale.Y));
    }

    [Fact]
    public void HoleWithoutAnAsset_HasNoPiece_EvenWhenTheThemeHasADefaultForHoles()
    {
      // Arrange: A theme that names an asset for holes.
      var catalog = new Catalog();
      var openings = new Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>(catalog.Defaults.Openings)
      {
        [EnOpeningKind.Hole] = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.InteriorWall] = Catalog.SecretDoor },
      };
      catalog.Defaults = catalog.Defaults with { Openings = openings };
      var plan = Wall(catalog: catalog);
      var rect = new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 2);
      var hole = plan.Open(rect, EnOpeningKind.Hole);

      // Act: Realize.
      plan.Realize();

      // Assert: Nothing of it, and no panels in it.
      Assert.Empty(PiecesOfOpening(plan.Map, hole));
      Assert.Empty(plan.Panels(EnDimension.Y, 0, 0, 1));
    }

    [Fact]
    public void HoleWithAnAsset_HasItsFrame_AndTrimsOpeningsBesideIt()
    {
      // Arrange: A framed hole through a thick wall beside a window in another wall, on the window's front side.
      var plan = Wall(isThick: false);
      plan.Fill(EnDimension.X, 0, 0, 0, 4, 4, plan.ThickWall);
      var rect = new LilFaceRect(EnDimension.X, 0, 0, 1, 1, 2);
      var hole = plan.Open(rect, EnOpeningKind.Hole, spec => spec with { Asset = Catalog.SecretDoor, Inset = new LilInset(0.2f, 0, 0.2f, 0) });

      // Act: Realize.
      plan.Realize();

      // Assert: The frame and wall fill around it; an opening beside it is trimmed as by a wall.
      Assert.Equal(Catalog.SecretDoor, plan.KeyOf(ModelOf(plan.Map, hole)));
      Assert.NotEmpty(WallFillOf(plan.Map, hole));
      var trim = OpeningTrims.Of(plan.Map, plan.Map.Spaces[0], new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1));
      Assert.Equal(ThemePlan.ThickWallThickness / 2, trim.MinU);
    }

    [Fact]
    public void RemovedOpening_LosesAllItsPieces()
    {
      // Arrange: A realized door in a wide rect, so with components, fill and dressing.
      var plan = WithFloors(Wall());
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2),
        change: spec => spec with { Inset = new LilInset(0.6f, 0.115f, 0.6f, 0.1f), DressingFront = DebugKeys.Lock });
      plan.Realize();
      Assert.True(PiecesOfOpening(plan.Map, door).Length > 5, "The door should have parts and fill.");

      // Act: Remove it and realize.
      plan.Editor.RemoveOpening(door);

      // Assert: Nothing of it is left; the result is a full realization.
      plan.RealizeAndCompare();
      Assert.Empty(PiecesOfOpening(plan.Map, door));
    }
  }

  #endregion

  #region Thresholds

  /// <summary>What closes the gap between the floors and a door that starts above them.</summary>
  public sealed class ThresholdTests
  {
    /// <summary>Tops of the slabs on plane 0, and the clear area's lower edge above both, meters.</summary>
    private const float Top = ThemePlan.SlabThickness / 2, ThickTop = ThemePlan.ThickSlabThickness / 2, Bottom = 0.25f;

    /// <summary>A doorway of 2 × 2 in the wall, whose frame lies over 0.5..1.5.</summary>
    private static int Open(ThemePlan plan, EnFaceSide front = EnFaceSide.B, string? asset = Catalog.WideDoor, float bottom = Bottom, int column = 0) =>
      plan.Open(new LilFaceRect(EnDimension.Y, 0, column, 0, 2, 2),
        change: spec => spec with { Asset = asset, Front = front, Inset = new LilInset(0.6f, bottom, 0.6f, 0.05f) });

    /// <summary>The door's threshold; null for none.</summary>
    private static LilPiece? ThresholdOf(ThemePlan plan, int door) =>
      PiecesOfOpening(plan.Map, door).SingleOrDefault(piece => IsThreshold(plan.Map, piece));

    /// <summary>Lay a slab in the door's columns on one side of the wall.</summary>
    private static void Floor(ThemePlan plan, EnFaceSide side, ushort type, int column = 0, int columns = 2) =>
      plan.Fill(EnDimension.Z, 0, column, side == EnFaceSide.A ? -2 : 0, columns, 2, type);

    [Theory]
    [InlineData(EnFaceSide.A)]
    [InlineData(EnFaceSide.B)]
    public void UnevenFloors_AreFilledFromTheLower_ThroughTheWholeWall(EnFaceSide lower)
    {
      // Arrange: A door between a thin and a thick floor.
      var plan = Wall(isThick: true);
      Floor(plan, lower, plan.Slab);
      Floor(plan, lower.Opposite(), plan.ThickSlab);
      var door = Open(plan);

      // Act: Realize.
      plan.Realize();

      // Assert: From the lower floor up to the frame, as wide as the frame; no wall fill below the frame.
      AssertThreshold(ThresholdOf(plan, door)!, EnDimension.Y, EnFaceSide.B, ThemePlan.ThickWallThickness / 2, new PlaneSpan(0.5f, 1.5f, Top, Bottom));
      Assert.DoesNotContain(WallFillOf(plan.Map, door).Select(SpanOf), strip => strip.Span.MaxU > 0.6f && strip.Span.MinU < 1.4f && strip.Span.MinV < Bottom);
    }

    [Theory]
    [InlineData(EnFaceSide.A)]
    [InlineData(EnFaceSide.B)]
    public void FloorOnOneSide_IsEnough_AndTheOtherSideIsFilledBelow(EnFaceSide side)
    {
      // Arrange: A door from a room with a floor into a shaft.
      var plan = Wall();
      Floor(plan, side, plan.Slab);
      var door = Open(plan);

      // Act: Realize.
      plan.Realize();

      // Assert: The threshold from the floor's top; on the other side wall below it, up to where it starts.
      AssertThreshold(ThresholdOf(plan, door)!, EnDimension.Y, EnFaceSide.B, ThemePlan.WallThickness / 2, new PlaneSpan(0.5f, 1.5f, Top, Bottom));
      EnFaceSide[] FilledAt(float v) => WallFillOf(plan.Map, door).Select(SpanOf)
        .Where(strip => strip.Span is { MinU: < 1, MaxU: > 1 } && strip.Span.MinV < v && strip.Span.MaxV > v).Select(strip => strip.Side).ToArray();
      Assert.Equal([side.Opposite()], FilledAt(Top - 0.001f));
      Assert.Empty(FilledAt(Top + 0.001f));
    }

    [Fact]
    public void SolidGround_CountsAsAFloorAtItsTop()
    {
      // Arrange: Solid ground below plane 0 on both sides, of different materials.
      var plan = Wall();
      var (stone, soil) = (plan.Editor.AddFinish("stone"), plan.Editor.AddFinish("soil"));
      plan.Editor.FillCells(1, new LilBox(new LilPoint(0, -1, -1), new LilPoint(2, 1, 1)), LilCell.Solid(stone));
      plan.Editor.FillCells(1, new LilBox(new LilPoint(0, 0, -1), new LilPoint(2, 1, 1)), LilCell.Solid(soil));
      var door = Open(plan);

      // Act: Realize.
      plan.Realize();

      // Assert: From the ground up, with the ground's materials.
      var threshold = ThresholdOf(plan, door)!;
      AssertThreshold(threshold, EnDimension.Y, EnFaceSide.B, ThemePlan.WallThickness / 2, new PlaneSpan(0.5f, 1.5f, 0, Bottom));
      Assert.Equal((stone, soil), (threshold.Materials.M0, threshold.Materials.M1));
    }

    [Fact]
    public void LowestOfAllColumns_Counts()
    {
      // Arrange: A thick floor on both sides but for one thin slab in the second column.
      var plan = Wall();
      Floor(plan, EnFaceSide.A, plan.ThickSlab);
      Floor(plan, EnFaceSide.B, plan.ThickSlab);
      Floor(plan, EnFaceSide.B, plan.Slab, column: 1, columns: 1);
      var door = Open(plan);

      // Act/Assert: Down to the thin one.
      AssertThreshold(ThresholdOf(plan.Realize(), door)!, EnDimension.Y, EnFaceSide.B, ThemePlan.WallThickness / 2, new PlaneSpan(0.5f, 1.5f, Top, Bottom));
    }

    [Fact]
    public void DoorWithoutFloors_OrRightOnThem_OrWithALowerFrame_HasNone()
    {
      // Arrange: A door over nothing; one right on its floors; a window with a frame all round.
      var shaft = Wall();
      var overNothing = Open(shaft);
      var level = WithFloors(Wall());
      var onTheFloor = Open(level, bottom: Top);
      var window = level.Open(new LilFaceRect(EnDimension.Y, 0, -2, 0, 1, 1), EnOpeningKind.Window, spec => spec with { Inset = new LilInset(0.05f, 0.3f, 0.05f, 0.05f) });

      // Act/Assert: None.
      Assert.Null(ThresholdOf(shaft.Realize(), overNothing));
      Assert.Null(ThresholdOf(level.Realize(), onTheFloor));
      Assert.Null(ThresholdOf(level, window));
    }

    [Theory]
    [InlineData(EnOpeningKind.Window, false)]
    [InlineData(EnOpeningKind.Vent, false)]
    [InlineData(EnOpeningKind.Doorway, true)]
    [InlineData(EnOpeningKind.Arch, true)]
    public void OpeningWithoutAnAsset_HasOne_OnlyWhenOneWalksThroughIt(EnOpeningKind kind, bool hasThreshold)
    {
      // Arrange: An opening above the floors whose asset is unknown, so no frame tells whether it is open at the bottom.
      var plan = WithFloors(Wall());
      var opening = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), kind,
        spec => spec with { Asset = "no.such.asset", Inset = new LilInset(0.1f, 0.4f, 0.1f, 0.1f) });

      // Act/Assert: The gap below it is a step for a door and wall for the rest.
      Assert.Equal(hasThreshold, ThresholdOf(plan.Realize(), opening) is not null);
    }

    [Theory]
    [InlineData(EnFaceSide.A, Catalog.OtherFloor, DebugKeys.WoodFloor)]
    [InlineData(EnFaceSide.B, DebugKeys.WoodFloor, Catalog.OtherFloor)]
    public void Materials_AreThoseOfTheFloorsOnItsSides_AlsoTurned(EnFaceSide front, string atBack, string atFront)
    {
      // Arrange: A door between two themes, seen from either side.
      var plan = WithFloors(Wall(themeB: Catalog.Other));
      var door = Open(plan, front);

      // Act: Realize.
      plan.Realize();

      // Assert: Turned like the door; each side's floor is on its side.
      var threshold = ThresholdOf(plan, door)!;
      AssertThreshold(threshold, EnDimension.Y, front, ThemePlan.WallThickness / 2, new PlaneSpan(0.5f, 1.5f, Top, Bottom));
      Assert.Equal((atBack, atFront), (FinishKey(plan.Map, threshold.Materials.M0), FinishKey(plan.Map, threshold.Materials.M1)));
    }

    [Theory]
    [InlineData(0, DebugKeys.ThresholdSeam)]
    [InlineData(20, Catalog.OtherThreshold)]
    public void Asset_ComesFromTheDominantTheme(int otherRank, string expected)
    {
      // Arrange: A door between two themes, the first of rank 10.
      var plan = WithFloors(Wall(catalog: new Catalog { OtherRank = otherRank }, themeB: Catalog.Other));
      var door = Open(plan);

      // Act/Assert: The stronger theme's threshold.
      Assert.Equal(expected, plan.KeyOf(ThresholdOf(plan.Realize(), door)!));
    }

    [Theory]
    [InlineData(Catalog.WideDoor, Catalog.WideDoor)]
    [InlineData(null, DebugKeys.Door)]
    public void DoorWithItsOwn_ShowsThatOne_NotTheThemes(string? asset, string drawn)
    {
      // Arrange: A door, named or the theme's default, that brings its own threshold.
      var plan = WithFloors(Wall(catalog: new Catalog().Change(drawn, door => door with { Threshold = Catalog.FloorThreshold })));
      var door = Open(plan, asset: asset);

      // Act/Assert: Its own, in the same place as the theme's.
      var threshold = ThresholdOf(plan.Realize(), door)!;
      Assert.Equal((drawn, Catalog.FloorThreshold), (plan.KeyOf(ModelOf(plan.Map, door)), plan.KeyOf(threshold)));
      AssertThreshold(threshold, EnDimension.Y, EnFaceSide.B, ThemePlan.WallThickness / 2, OutlineOf(plan.Map, door) with { MinV = Top, MaxV = Bottom });
    }

    [Fact]
    public void MirroredDoor_ShowsThatOfItsAsset_NotOfTheTwinDrawn()
    {
      // Arrange: A door whose twin has another threshold.
      var plan = WithFloors(Wall(catalog: new Catalog().Change(Catalog.LeftDoor, door => door with { Threshold = Catalog.FloorThreshold })
        .Change(Catalog.RightDoor, door => door with { Threshold = Catalog.OtherThreshold })));
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), change: spec => spec with
      {
        Asset = Catalog.LeftDoor, Front = EnFaceSide.B, Mirrored = true, Inset = new LilInset(0.65f, Bottom, 0.65f, 0f),
      });

      // Act/Assert: The twin stands on the threshold of the asset the door was given.
      plan.Realize();
      Assert.Equal((Catalog.RightDoor, Catalog.FloorThreshold), (plan.KeyOf(ModelOf(plan.Map, door)), plan.KeyOf(ThresholdOf(plan, door)!)));
    }

    [Theory]
    [InlineData("no.such.threshold")]
    [InlineData(DebugKeys.Lock)]
    public void DoorWithOneThatIsNone_ShowsAStandIn_NotTheThemes(string key)
    {
      // Arrange: A door that names something unknown, or no seam.
      var plan = WithFloors(Wall(catalog: new Catalog().Change(Catalog.WideDoor, door => door with { Threshold = key })));
      var door = Open(plan);

      // Act/Assert: The mistake shows, and the gap is closed.
      plan.Realize();
      Assert.Null(ThresholdOf(plan, door));
      AssertThreshold(PartOf(plan.Map, door, DebugKeys.Missing), EnDimension.Y, EnFaceSide.B, ThemePlan.WallThickness / 2, new PlaneSpan(0.5f, 1.5f, Top, Bottom));
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(null, ThmSeamDefaults.NoThreshold, false)]
    [InlineData(DebugKeys.ThresholdSeam, ThmSeamDefaults.NoThreshold, false)]
    [InlineData(DebugKeys.ThresholdSeam, "None", false)]
    [InlineData(ThmSeamDefaults.NoThreshold, null, false)]
    [InlineData(DebugKeys.ThresholdSeam, null, true)]
    [InlineData(null, DebugKeys.ThresholdSeam, true)]
    [InlineData(ThmSeamDefaults.NoThreshold, DebugKeys.ThresholdSeam, true)]
    public void ThemeAndDoor_DecideWhetherThereIsOne(string? ofTheme, string? ofDoor, bool hasThreshold)
    {
      // Arrange: What the theme names and what the door names.
      var catalog = new Catalog().Change(Catalog.WideDoor, door => door with { Threshold = ofDoor });
      catalog.Defaults = catalog.Defaults with { Seams = catalog.Defaults.Seams! with { Threshold = ofTheme } };
      var plan = WithFloors(Wall(catalog: catalog));
      var door = Open(plan);

      // Act: Realize.
      plan.Realize();

      // Assert: A threshold or nothing; neither a stand-in nor a string that names no asset.
      Assert.Equal(hasThreshold, ThresholdOf(plan, door) is not null);
      Assert.DoesNotContain(DebugKeys.Missing, PiecesOfOpening(plan.Map, door).Select(plan.KeyOf));
      Assert.DoesNotContain(plan.Map.Strings, text => string.Equals(text, ThmSeamDefaults.NoThreshold, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ThemeWithSomethingElse_ShowsAStandInThatClosesTheGap()
    {
      // Arrange: Something that is no seam.
      var catalog = new Catalog();
      catalog.Defaults = catalog.Defaults with { Seams = catalog.Defaults.Seams! with { Threshold = DebugKeys.Lock } };
      var plan = WithFloors(Wall(catalog: catalog));
      var door = Open(plan);

      // Act: Realize.
      plan.Realize();

      // Assert: The stand-in fills the same box.
      AssertThreshold(PartOf(plan.Map, door, DebugKeys.Missing), EnDimension.Y, EnFaceSide.B, ThemePlan.WallThickness / 2, new PlaneSpan(0.5f, 1.5f, Top, Bottom));
    }

    [Fact]
    public void JoinedDoors_HaveOneEach_ThatMeetWhereTheFramesDo()
    {
      // Arrange: Two joined doorways of one cell, their clear areas reaching their shared edge.
      var plan = WithFloors(Wall());
      LilInset Inset(bool isFirst) => new(isFirst ? 0.1f : 0, Bottom, isFirst ? 0 : 0.1f, 0.05f);
      var first = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), change: spec => spec with { Asset = "no.such.asset", Front = EnFaceSide.B, Inset = Inset(true) });
      var second = plan.Open(new LilFaceRect(EnDimension.Y, 0, 1, 0, 1, 2), change: spec => spec with { Asset = "no.such.asset", Front = EnFaceSide.B, Inset = Inset(false) });
      plan.Join(first, second);

      // Act: Realize.
      plan.Realize();

      // Assert: Together under the whole width.
      var half = ThemePlan.WallThickness / 2;
      AssertThreshold(ThresholdOf(plan, first)!, EnDimension.Y, EnFaceSide.B, half, new PlaneSpan(0.1f, 1, Top, Bottom));
      AssertThreshold(ThresholdOf(plan, second)!, EnDimension.Y, EnFaceSide.B, half, new PlaneSpan(1, 1.9f, Top, Bottom));
    }

    [Fact]
    public void FloorChangedInTheNextChunk_RedoesIt()
    {
      // Arrange: A door on a chunk border, with its second column in the next chunk.
      var plan = WithFloors(Wall());
      var door = Open(plan, column: -1);
      plan.Realize();

      // Act: Make the floors thicker in both chunks.
      Floor(plan, EnFaceSide.A, plan.ThickSlab, column: -1);
      Floor(plan, EnFaceSide.B, plan.ThickSlab, column: -1);
      plan.RealizeAndCompare();

      // Assert: Up to the thick floors' top now.
      AssertThreshold(ThresholdOf(plan, door)!, EnDimension.Y, EnFaceSide.B, ThemePlan.WallThickness / 2, new PlaneSpan(-0.5f, 0.5f, ThickTop, Bottom));
    }
  }

  #endregion

  #region Joined rows

  /// <summary>Openings joined into one wide one.</summary>
  public sealed class JoinedTests
  {
    /// <summary>The row's parts in order of U, and the lone window's asset.</summary>
    private static string[] KeysOf(ThemePlan plan) => Enumerable.Range(1, 4).Select(id => plan.KeyOf(ModelOf(plan.Map, id))).ToArray();

    /// <summary>A wall with windows of one cell at u = 0, 1, 2 (ids 1–3), joined, and 3 cells before them (id 4).</summary>
    private static ThemePlan Row(EnDimension axis, EnFaceSide front, bool isMirrored = false, string? asset = null, string? dressing = null)
    {
      var plan = Wall(axis);
      foreach (var u in new[] { 0, 1, 2, -3 })
        plan.Open(new LilFaceRect(axis, 0, u, 1, 1, 1), EnOpeningKind.Window, spec => spec with
        {
          Inset = WindowInset, Front = front, Mirrored = isMirrored, Asset = asset, DressingFront = dressing, DressingBack = dressing,
        });
      plan.Join(1, 2);
      plan.Join(2, 3);
      return plan;
    }

    [Theory]
    [InlineData(EnDimension.Y, EnFaceSide.B, false)]
    [InlineData(EnDimension.Y, EnFaceSide.A, true)]
    [InlineData(EnDimension.X, EnFaceSide.A, false)]
    [InlineData(EnDimension.X, EnFaceSide.B, true)]
    public void Row_TakesTheParts_InTheModelsOrder(EnDimension axis, EnFaceSide front, bool isTurned)
    {
      // Act: A row seen from either side.
      var plan = Row(axis, front).Realize();

      // Assert: The left part is at the model's −X end, which is the maximum-U end when it is turned round.
      string[] parts = [DebugKeys.WindowLeft, DebugKeys.WindowMiddle, DebugKeys.WindowRight];
      Assert.Equal([.. isTurned ? parts.Reverse() : parts, DebugKeys.Window], KeysOf(plan));
    }

    [Theory]
    [MemberData(nameof(Walls), MemberType = typeof(OpeningPiecesTests))]
    public void RowOfDebugWindows_HasNoFrameAndNoWall_WhereTheyMeet(EnDimension axis, EnFaceSide front)
    {
      // Arrange: Three joined windows, their clear areas reaching the edges they share.
      var plan = Wall(axis);
      for (var u = 0; u < 3; u++)
      {
        var inset = new LilInset(u == 0 ? 0.05f : 0, 0.05f, u == 2 ? 0.05f : 0, 0.05f);
        plan.Open(new LilFaceRect(axis, 0, u, 1, 1, 1), EnOpeningKind.Window, spec => spec with { Inset = inset, Front = front });
      }
      plan.Join(1, 2);
      plan.Join(2, 3);

      // Act: Realize.
      plan.Realize();

      // Assert: Each part covers its whole cell, with a frame at the row's ends only.
      for (var u = 0; u < 3; u++)
      {
        var model = ModelOf(plan.Map, u + 1);
        AssertAt(model, axis, 0, new PlaneSpan(u, u + 1, 1, 2), Toward(axis, front));
        var frame = OpeningParts.FrameInPlane(Catalog.Shared.Assets.Assets[plan.KeyOf(model)].Frame!.Value, PanelFrame.IsTurned(axis, front));
        Assert.True((frame.MinU > 0, frame.MaxU > 0) == (u == 0, u == 2), $"The part at {u} has the frame {frame}.");

        // Assert: No wall is filled in around it.
        AssertFill(plan.Map, u + 1);
      }

      // Assert: Upright sides of the hole show at the row's ends (and at the wall's own ends), not between two parts.
      var uprights = RimStripsOf(plan.Map).Where(strip => MathF.Abs(Vector3.Dot(FacingOf(strip), Unit(axis.GetU()))) > 0.5f)
        .Select(strip => MathF.Round(PanelFrame.FromWorld(axis, strip.Position).U, 3)).Distinct().Order();
      Assert.Equal([-4f, 0f, 3f, 4f], uprights);
    }

    [Theory]
    [InlineData(EnFaceSide.B, new[] { Catalog.RowRightTwin, Catalog.RowMiddleTwin, Catalog.RowLeftTwin })]
    [InlineData(EnFaceSide.A, new[] { Catalog.RowLeftTwin, Catalog.RowMiddleTwin, Catalog.RowRightTwin })]
    public void MirroredRow_TakesTheTwinsOfTheOppositeParts(EnFaceSide front, string[] expected)
    {
      // Act: A mirrored row of windows whose parts have twins.
      var plan = Row(EnDimension.Y, front, isMirrored: true, Catalog.RowWindow).Realize();

      // Assert: The mirror image of the whole row; the lone window has no twin of its own.
      Assert.Equal([.. expected, Catalog.RowWindow], KeysOf(plan));
    }

    [Fact]
    public void MirroredRow_WithAPartWithoutATwin_StaysAsItIs()
    {
      // Act: The debug windows have no twins.
      var plan = Row(EnDimension.Y, EnFaceSide.B, isMirrored: true).Realize();

      // Assert: As unmirrored.
      Assert.Equal([DebugKeys.WindowLeft, DebugKeys.WindowMiddle, DebugKeys.WindowRight, DebugKeys.Window], KeysOf(plan));
    }

    [Fact]
    public void Row_WithLinksStoredTheOtherWayRound_IsTheSame()
    {
      // Arrange: The links' ends swapped.
      var plan = Row(EnDimension.Y, EnFaceSide.B);
      foreach (var link in plan.Map.ObjectLinks) (link.A, link.B) = (link.B, link.A);

      // Act/Assert: Sides come from the rects.
      Assert.Equal([DebugKeys.WindowLeft, DebugKeys.WindowMiddle, DebugKeys.WindowRight, DebugKeys.Window], KeysOf(plan.Realize()));
    }

    [Fact]
    public void RowOfDressings_FollowsItsOwnSide()
    {
      // Act: A row seen from its unturned side, with a dressing that has parts on both sides.
      var plan = Row(EnDimension.Y, EnFaceSide.B, dressing: Catalog.RowCurtain).Realize();

      // Assert: In front as the windows, on the back the other way round, since it is seen from there.
      string[] KeysToward(Vector3 direction) => Enumerable.Range(1, 4).Select(id => plan.KeyOf(PiecesOfOpening(plan.Map, id)
        .Single(piece => plan.KeyOf(piece).StartsWith(Catalog.RowCurtain, StringComparison.Ordinal) && Near(FacingOf(piece), direction)))).ToArray();
      string[] parts = [Catalog.RowCurtainLeft, Catalog.RowCurtainMiddle, Catalog.RowCurtainRight];
      Assert.Equal([.. parts, Catalog.RowCurtain], KeysToward(Vector3.UnitY));
      Assert.Equal([.. parts.Reverse(), Catalog.RowCurtain], KeysToward(-Vector3.UnitY));
    }

    [Theory]
    [InlineData(Catalog.RowCurtainLeft, 1)]
    [InlineData(Catalog.RowCurtain, 3)]
    public void RowOfDressings_WithAnAssetThatDoesntFit_IsMissingWhereItIsUsed(string unfit, int missing)
    {
      // Arrange: A row of windows with a dressing in front; one of its parts, or the asset they belong to, is for doors.
      var catalog = new Catalog().Change(unfit, asset => asset with { Fits = new ThmFits { Dresses = [EnOpeningKind.Doorway] } });
      var plan = Wall(catalog: catalog);
      foreach (var u in new[] { 0, 1, 2 })
        plan.Open(new LilFaceRect(EnDimension.Y, 0, u, 1, 1, 1), EnOpeningKind.Window,
          spec => spec with { Inset = WindowInset, Front = EnFaceSide.B, DressingFront = Catalog.RowCurtain });
      plan.Join(1, 2);
      plan.Join(2, 3);

      // Act: Realize.
      plan.Realize();

      // Assert: A stand-in for each window that uses it.
      var actual = Enumerable.Range(1, 3).Count(id => PiecesOfOpening(plan.Map, id).Any(piece => plan.KeyOf(piece) == DebugKeys.Missing));
      Assert.True(actual == missing, $"{actual} of 3 windows have a stand-in, expected {missing}.");
    }

    [Fact]
    public void Unjoined_TheWindowsAreRedone()
    {
      // Arrange: The row, realized; a new revision.
      var plan = Row(EnDimension.Y, EnFaceSide.B).Realize();
      plan.Editor.BeginRevision();

      // Act: Unjoin 2–3 and realize again.
      plan.Editor.RemoveLink(2);
      plan.RealizeAndCompare();

      // Assert: Window 2 is now the right end, window 3 a lone one.
      Assert.Equal([DebugKeys.WindowLeft, DebugKeys.WindowRight, DebugKeys.Window, DebugKeys.Window], KeysOf(plan));

      // Act/Assert: Window 2 removed: window 1 is alone too.
      plan.Editor.RemoveOpening(2);
      plan.RealizeAndCompare();
      Assert.Equal(DebugKeys.Window, plan.KeyOf(ModelOf(plan.Map, 1)));
    }

    [Fact]
    public void PartnerRemovedInTheNextChunk_RedoesTheSurvivor()
    {
      // Arrange: Joined windows on both sides of the chunk border x = 16, realized; a new revision.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(18, 2, 2)));
      plan.Fill(EnDimension.Y, 0, 0, 0, 18, 2, plan.Wall);
      foreach (var x in new[] { ChunkAddressing.ChunkSizeX - 1, ChunkAddressing.ChunkSizeX })
        plan.Open(new LilFaceRect(EnDimension.Y, 0, x, 1, 1, 1), EnOpeningKind.Window, spec => spec with { Inset = WindowInset, Front = EnFaceSide.B });
      plan.Join(1, 2);
      plan.Realize();
      Assert.Equal(DebugKeys.WindowLeft, plan.KeyOf(ModelOf(plan.Map, 1)));
      plan.Editor.BeginRevision();

      // Act: Remove the window in chunk 1 and realize again.
      plan.Editor.RemoveOpening(2);
      plan.RealizeAndCompare();

      // Assert: The window in chunk 0 was redone as a lone one (its chunk was stamped though nothing in it changed).
      Assert.Equal(DebugKeys.Window, plan.KeyOf(ModelOf(plan.Map, 1)));
    }
  }

  #endregion

  #region Dressings

  /// <summary>Curtains, locks and the like.</summary>
  public sealed class DressingTests
  {
    [Theory]
    [MemberData(nameof(Walls), MemberType = typeof(OpeningPiecesTests))]
    public void Curtains_HangOnBothSurfaces_StretchedOverTheClearArea(EnDimension axis, EnFaceSide front)
    {
      // Arrange: A window with curtains on both sides.
      var plan = Wall(axis);
      var window = plan.Open(new LilFaceRect(axis, 0, 0, 1, 1, 1), EnOpeningKind.Window,
        spec => spec with { Inset = WindowInset, Front = front, DressingFront = DebugKeys.Curtain, DressingBack = DebugKeys.Curtain });

      // Act: Realize.
      plan.Realize();

      // Assert: One toward each side, on its surface, over the glass.
      foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B })
      {
        var curtain = Assert.Single(PiecesOfOpening(plan.Map, window), piece => plan.KeyOf(piece) == DebugKeys.Curtain && Near(FacingOf(piece), Toward(axis, side)));
        AssertAt(curtain, axis, PanelFrame.SignOf(side) * ThemePlan.WallThickness / 2, new PlaneSpan(0.05f, 0.95f, 1.05f, 1.95f), Toward(axis, side));
        Assert.True(Near(curtain.Scale, new Vector3(0.9f, 1, 0.9f)), $"Scale {curtain.Scale}.");
      }
    }

    [Theory]
    [InlineData(EnFaceSide.B, 0.6f)]
    [InlineData(EnFaceSide.A, 1.2f)]
    public void StretchedAlongOneAxis_StartsAtTheEdgeThere_AndStandsAtItsAnchorAlongTheOther(EnFaceSide front, float pivot)
    {
      // Arrange: A bar whose box reaches from −0.5 to 1.5, stretched over a clear area 0.3..1.5 wide and 1.6 high, at a quarter of its height.
      var plan = WithFloors(Wall());
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), change: spec => spec with
      {
        Asset = "no.such.asset", Front = front, Inset = new LilInset(0.3f, 0.1f, 0.5f, 0.3f), DressingFront = Catalog.Bar,
      });

      // Act: Realize.
      var bar = PartOf(plan.Realize().Map, door, Catalog.Bar);

      // Assert: 0.6 of its size along X only; the pivot a quarter from its own −X end, 0.4 m up.
      Assert.True(Near(bar.Scale, new Vector3(0.6f, 1, 1)), $"Scale {bar.Scale}.");
      Assert.True(Near(bar.Position, new Vector3(pivot, PanelFrame.SignOf(front) * ThemePlan.WallThickness / 2, 0.5f)), $"{bar.Position}.");
    }

    [Theory]
    [InlineData(EnFaceSide.B, 0.6f)]
    [InlineData(EnFaceSide.A, 1.2f)]
    public void StretchedUpward_StartsAtTheLowerEdge_WhereverItsPivotIs(EnFaceSide front, float pivot)
    {
      // Arrange: A strip whose box reaches from 0.25 below its pivot to 1.75 above, stretched over a clear area 0.3..1.5 wide and 0.1..1.7 high,
      // at a quarter of its width.
      var catalog = new Catalog().Change(Catalog.Bar, bar => bar with
      {
        Box = new(new Vector3(-0.1f, 0f, -0.25f), new Vector3(0.1f, 0.05f, 1.75f)), Stretch = EnThmAxes.Z, Anchor = new Vector2(0.25f, 0.9f),
      });
      var plan = WithFloors(Wall(catalog: catalog));
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), change: spec => spec with
      {
        Asset = "no.such.asset", Front = front, Inset = new LilInset(0.3f, 0.1f, 0.5f, 0.3f), DressingFront = Catalog.Bar,
      });

      // Act: Realize.
      var strip = PartOf(plan.Realize().Map, door, Catalog.Bar);

      // Assert: 1.6 m high instead of 2; a quarter of the width from its own −X end.
      Assert.True(Near(strip.Scale, new Vector3(1, 1, 0.8f)), $"Scale {strip.Scale}.");
      Assert.True(Near(strip.Position, new Vector3(pivot, PanelFrame.SignOf(front) * ThemePlan.WallThickness / 2, 0.3f)), $"{strip.Position}.");
    }

    [Fact]
    public void DressingsOnBothSides_DrawTheirLooksApart()
    {
      // Arrange: Windows with the same curtain on both sides, whose looks are drawn per piece.
      var catalog = new Catalog().Change(Catalog.RowCurtain, curtain => curtain with
      {
        Parts = null, VariantScope = EnVariantScope.Piece, Variants = [new ThmVariant(), new ThmVariant(), new ThmVariant(), new ThmVariant()],
      });
      var plan = Wall(catalog: catalog);
      int[] windows = [.. Enumerable.Range(-4, 8).Select(u => plan.Open(new LilFaceRect(EnDimension.Y, 0, u, 1, 1, 1), EnOpeningKind.Window,
        spec => spec with { Inset = WindowInset, DressingFront = Catalog.RowCurtain, DressingBack = Catalog.RowCurtain }))];

      // Act: Realize.
      plan.Realize();

      // Assert: Somewhere the two sides differ.
      var differing = windows.Count(id => PiecesOfOpening(plan.Map, id).Where(piece => plan.KeyOf(piece) == Catalog.RowCurtain)
        .Select(piece => piece.Variant).Distinct().Count() == 2);
      Assert.True(differing > 0, "Every window has the same look on both sides.");
    }

    [Fact]
    public void Lock_SitsAtItsAnchor_Unscaled()
    {
      // Arrange: A door with a lock in front.
      var plan = WithFloors(Wall());
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2),
        change: spec => spec with { Inset = DoorInset, Front = EnFaceSide.B, DressingFront = DebugKeys.Lock });

      // Act: Realize.
      var piece = PartOf(plan.Realize().Map, door, DebugKeys.Lock);

      // Assert: In the middle of the clear area (0.115..1.9 high).
      Assert.True(Near(piece.Position, new Vector3(0.5f, ThemePlan.WallThickness / 2, 1.0075f)) && piece.Scale == Vector3.One, $"{piece}.");
    }

    [Theory]
    [InlineData(DebugKeys.Lock)]
    [InlineData(DebugKeys.Window)]
    [InlineData("no.such.asset")]
    public void DressingThatDoesntFit_IsMissing(string dressing)
    {
      // Arrange: A window dressed with something for doors, with no dressing at all, or an unknown key.
      var plan = Wall();
      var window = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1), EnOpeningKind.Window,
        spec => spec with { Inset = WindowInset, Front = EnFaceSide.B, DressingBack = dressing });

      // Act: Realize.
      var piece = PartOf(plan.Realize().Map, window, DebugKeys.Missing);

      // Assert: A flat stand-in over the clear area on the back.
      AssertAt(piece, EnDimension.Y, -ThemePlan.WallThickness / 2, new PlaneSpan(0.05f, 0.95f, 1.05f, 1.95f), -Vector3.UnitY);
      Assert.True(Near(piece.Scale, new Vector3(0.9f, PieceContext.MinDepth, 0.9f)), $"Scale {piece.Scale}.");
    }

    [Fact]
    public void PlainHole_KeepsTheDressingABuilderGivesIt()
    {
      // Arrange: A catalog whose bar also dresses holes.
      var catalog = new Catalog().Change(Catalog.Bar, bar => bar with { Fits = bar.Fits! with { Dresses = [EnOpeningKind.Hole] } });
      var plan = Wall(catalog: catalog);
      var hole = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1), EnOpeningKind.Hole, spec => spec with { DressingFront = Catalog.Bar });

      // Act/Assert: Only the dressing.
      Assert.Equal([Catalog.Bar], PiecesOfOpening(plan.Realize().Map, hole).Select(plan.KeyOf));
    }
  }

  #endregion

  #region Wall fill

  /// <summary>Wall fill beside frames.</summary>
  public sealed class FillTests
  {
    /// <summary>Cut the window 0.65 m wide that fits beside a thick wall at minimum U.</summary>
    private static int CutNarrow(ThemePlan plan, LilFaceRect rect) => plan.Open(rect, EnOpeningKind.Window,
      spec => spec with { Asset = DebugKeys.NarrowWindow, Inset = new LilInset(0.3f, 0.05f, 0.05f, 0.05f), Front = EnFaceSide.B });

    [Fact]
    public void WindowInACorner_ByAThickWallInside_IsFilledOutsideOnly_InTheFacadesLook()
    {
      // Arrange: A building at y ≥ 0 with a thick wall on plane X = 0 inside; a window right beside it.
      var plan = Wall(themeA: null);
      plan.Fill(EnDimension.X, 0, 0, 0, 4, 4, plan.ThickWall);
      var window = CutNarrow(plan, new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1));

      // Act: Realize.
      plan.Realize();

      // Assert: The frame starts at the thick wall's surface; the strip before it outside is facade on the wall's surface.
      AssertAt(ModelOf(plan.Map, window), EnDimension.Y, 0, new PlaneSpan(0.25f, 1, 1, 2), Vector3.UnitY);
      var fill = Assert.Single(WallFillOf(plan.Map, window));
      Assert.Equal((EnFaceSide.A, Catalog.Fill, DebugKeys.Facade), (SpanOf(fill).Side, plan.KeyOf(fill), FinishKey(plan.Map, fill.Materials.M0)));
      Assert.True(Near(SpanOf(fill).Span, new PlaneSpan(0, 0.25f, 1, 2)) && MathF.Abs(fill.Position.Y + ThemePlan.WallThickness / 2) <= Tolerance, $"{fill}.");
      Assert.True(Near(fill.Scale, new Vector3(0.25f, 1, 1)), $"A fill panel stretches along the wall only: {fill.Scale}.");
    }

    [Fact]
    public void WindowUnderACeilingThatEndsAtTheFacade_IsFilledAboveOnBothSides()
    {
      // Arrange: A building at y ≥ 0 with a ceiling 0.4 m thick on plane Z = 2; a window under it, 0.15 m lower than usual.
      var plan = Wall(themeA: null, catalog: new Catalog().Change(DebugKeys.Window, window => window with { Clear = new(0.9f, 0.7f) }));
      plan.Fill(EnDimension.Z, 2, -4, 0, 8, 4, plan.ThickSlab);
      var window = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1), EnOpeningKind.Window,
        spec => spec with { Inset = new LilInset(0.05f, 0.05f, 0.05f, 0.25f) });

      // Act: Realize.
      plan.Realize();

      // Assert: The band above the frame is wall, inside also behind the ceiling, like the wall beside the window.
      AssertFill(plan.Map, window, (EnFaceSide.A, new PlaneSpan(0, 1, 1.8f, 2)), (EnFaceSide.B, new PlaneSpan(0, 1, 1.8f, 2)));
    }

    [Fact]
    public void FrameSmallerThanTheTrimmedRect_LeavesOneStripPerSide_NotTwo()
    {
      // Arrange: The thick wall inside only, and a frame that starts 0.1 m after its surface.
      var plan = Wall(themeA: null);
      plan.Fill(EnDimension.X, 0, 0, 0, 4, 4, plan.ThickWall);
      var window = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 1, 2, 1), EnOpeningKind.Window,
        spec => spec with { Asset = DebugKeys.NarrowWindow, Inset = new LilInset(0.4f, 0.05f, 0.95f, 0.05f) });

      // Act: Realize.
      plan.Realize();

      // Assert: Outside from the rect's edge to the frame in one piece; inside from the wall's surface; the far side twice.
      AssertFill(plan.Map, window, (EnFaceSide.A, new PlaneSpan(0, 0.35f, 1, 2)), (EnFaceSide.B, new PlaneSpan(0.25f, 0.35f, 1, 2)),
        (EnFaceSide.A, new PlaneSpan(1.1f, 2, 1, 2)), (EnFaceSide.B, new PlaneSpan(1.1f, 2, 1, 2)));
    }

    [Fact]
    public void WallBetweenTwoThemes_IsFilledInEachSidesLook()
    {
      // Arrange: A door in the middle of a wide doorway between two themes.
      var plan = WithFloors(Wall(themeA: Catalog.Other));
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), change: spec => spec with { Inset = new LilInset(0.6f, 0.115f, 0.6f, 0.1f) });

      // Act: Realize.
      plan.Realize();

      // Assert: Fill panel and wallpaper of the room it faces.
      var looks = WallFillOf(plan.Map, door).Select(fill => (SpanOf(fill).Side, plan.KeyOf(fill), FinishKey(plan.Map, fill.Materials.M0))).Distinct().ToList();
      Assert.Equal([(EnFaceSide.A, Catalog.OtherFill, Catalog.OtherWallpaper), (EnFaceSide.B, Catalog.Fill, DebugKeys.Wallpaper)], looks);
    }

    [Theory]
    [InlineData(true, Catalog.Fill)]
    [InlineData(false, DebugKeys.Missing)]
    public void GlassWall_IsFilledInTheDominantLook_OrMissingWithoutAFillPanel(bool hasFill, string expected)
    {
      // Arrange: A door in a wide doorway of a see-through wall between two themes.
      var catalog = new Catalog().ChangeWalls(walls => hasFill ? walls : walls with { Fill = null });
      var plan = WithFloors(Wall(catalog: catalog, themeA: Catalog.Other));
      plan.Fill(EnDimension.Y, 0, -4, 0, 8, 4, plan.Glass);
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), change: spec => spec with { Inset = new LilInset(0.6f, 0.115f, 0.6f, 0.1f) });

      // Act: Realize.
      plan.Realize();

      // Assert: Four strips beside the frame, both sides alike.
      Assert.True(PiecesOfOpening(plan.Map, door).Count(piece => plan.KeyOf(piece) == expected) == 4,
        string.Join(", ", PiecesOfOpening(plan.Map, door).Select(plan.KeyOf)));
    }

    [Fact]
    public void DoorToFreeVoid_IsFilledBelowOutside_UpToTheFloorsTop()
    {
      // Arrange: A building at y ≥ 0 with a floor and a door out into nothing.
      var plan = Wall(themeA: null);
      plan.Fill(EnDimension.Z, 0, -4, 0, 8, 4, plan.Slab);
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), change: spec => spec with { Inset = DoorInset });

      // Act: Realize.
      plan.Realize();

      // Assert: The facade goes on below the door up to the floor's top; the gap of 1.5 cm above it is for a threshold.
      AssertFill(plan.Map, door, (EnFaceSide.A, new PlaneSpan(0, 1, 0, ThemePlan.SlabThickness / 2)));
    }

    [Fact]
    public void DoorBetweenTwoFloors_IsNotFilledBelow()
    {
      // Arrange: Floors on both sides.
      var plan = WithFloors(Wall());
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), change: spec => spec with { Inset = DoorInset });

      // Act/Assert: Nothing to fill.
      Assert.Empty(WallFillOf(plan.Realize().Map, door));
    }

    [Fact]
    public void GroundAddedInTheChunkBelow_RedoesTheDoor()
    {
      // Arrange: A realized door at the bottom of a chunk, out of a building with a floor into nothing.
      var plan = new ThemePlan().Split(EnDimension.Y, null, Catalog.Main);
      plan.Fill(EnDimension.Y, 0, -4, 4, 8, 4, plan.Wall).Fill(EnDimension.Z, 4, -4, 0, 8, 4, plan.Slab);
      var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 4, 1, 2), change: spec => spec with { Inset = DoorInset });
      plan.Realize();
      var before = WallFillOf(plan.Map, door).Length;

      // Act: Solid ground outside, right below the door: only the chunk below changes.
      plan.Editor.SetCell(1, new LilPoint(0, -1, 3), LilCell.Solid());
      plan.RealizeAndCompare();

      // Assert: The facade that went on below the door is gone, since there is a floor now.
      Assert.Equal((1, 0), (before, WallFillOf(plan.Map, door).Length));
    }

    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Z)]
    public void WallOrCeilingAddedInTheNextChunk_CoversTheFillOnlyBesideTheWall(EnDimension axis)
    {
      // Arrange: A realized window that ends at a chunk border along X or Z.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(8, 0, 0), new LilPoint(12, 4, 6)));
      plan.Fill(EnDimension.Y, 0, 8, 0, 12, 6, plan.Wall);
      var window = plan.Open(new LilFaceRect(EnDimension.Y, 0, 15, 3, 1, 1), EnOpeningKind.Window, spec => spec with
      {
        Asset = DebugKeys.NarrowWindow, Inset = axis == EnDimension.X ? new LilInset(0.05f, 0.05f, 0.3f, 0.05f) : new LilInset(0.175f, 0.05f, 0.175f, 0.05f),
      });
      plan.Realize();
      var before = WallFillOf(plan.Map, window).Length;

      // Act: Put a thick wall or slab right behind the border, on the inner side.
      if (axis == EnDimension.X) plan.Fill(EnDimension.X, 16, 0, 0, 4, 6, plan.ThickWall);
      else plan.Fill(EnDimension.Z, 4, 8, 0, 12, 4, plan.ThickSlab);
      plan.RealizeAndCompare();

      // Assert: The strip beside the wall is covered inside now; behind the ceiling the strips go on as before.
      var fill = WallFillOf(plan.Map, window).Select(SpanOf).ToList();
      if (axis == EnDimension.X) Assert.Equal((2, 1), (before, fill.Count));
      else
      {
        Assert.Equal((4, 4), (before, fill.Count));
        Assert.All(fill, strip => Assert.True(MathF.Abs(strip.Span.MaxV - 4) <= Tolerance, $"{strip}."));
      }
    }
  }

  #endregion
}
