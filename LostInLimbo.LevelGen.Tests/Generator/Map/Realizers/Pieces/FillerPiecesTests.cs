using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="FillerPieces"/>: notch fillers of whole maps, their order and their materials.</summary>
public sealed class FillerPiecesTests
{
  #region Materials

  /// <summary>Key and materials of fillers.</summary>
  public sealed class MaterialTests
  {
    /// <summary>A plan of a building at x, y ≥ 0 with two walls meeting at the origin over a floor, all without finishes unless given.</summary>
    private static ThemePlan Corner(string theme = Catalog.Main, Catalog? catalog = null, bool isPainted = false)
    {
      var plan = new ThemePlan(catalog?.Create());
      plan.Area(new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 2)), theme);
      var (red, blue) = isPainted ? (plan.Editor.AddFinish("red"), plan.Editor.AddFinish("blue")) : (default, default);
      return plan.Fill(EnDimension.X, 0, 0, 0, 1, 1, plan.Wall, red).Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall, blue)
        .Fill(EnDimension.Z, 0, 0, 0, 1, 1, plan.Slab);
    }

    /// <summary>The filler that closes the walls' corner above the floor.</summary>
    private static LilPiece Edge(ThemePlan plan) => Assert.Single(plan.Map.Pieces, piece => IsNotchFiller(piece) && piece.Position.Z >= 0);

    [Fact]
    public void FillerBetweenSurfacesWithoutFinishes_TakesTheirDefaults()
    {
      // Act: Realize the corner.
      var plan = Corner().Realize();

      // Assert: Outside is facade, at the floor's lower edge its underside; nothing stays without a material.
      Assert.Equal(DebugKeys.Facade, FinishKey(plan.Map, Edge(plan).Materials.M0));
      var fillers = plan.Map.Pieces.Where(IsNotchFiller).ToList();
      Assert.True(fillers.Count > 1 && fillers.All(piece => piece.Materials is { M0: > 0, M1: > 0, M2: > 0 }), string.Join("; ", fillers));
      Assert.Contains(fillers, piece => FinishKey(plan.Map, piece.Materials.M2) == DebugKeys.Fundament);
    }

    [Fact]
    public void FillerBetweenTwoFinishes_HasThemPerAxis_AndTheSameKey()
    {
      // Act: Walls painted red (⊥X) and blue (⊥Y) outside.
      var plan = Corner(isPainted: true).Realize();
      var materials = Edge(plan).Materials;

      // Assert: Each axis its own; one key for all fillers, equal materials or not.
      Assert.Equal(("red", "blue"), (FinishKey(plan.Map, materials.M0), FinishKey(plan.Map, materials.M1)));
      Assert.Equal([DebugKeys.Filler], plan.Map.Pieces.Where(IsNotchFiller).Select(plan.KeyOf).Distinct());
    }

    [Fact]
    public void ThemeWithoutAFiller_IsMissing_AsLargeAsTheNotch()
    {
      // Arrange: A theme that names none.
      var catalog = new Catalog();
      catalog.Defaults = catalog.Defaults with { Filler = null };

      // Act: Realize.
      var filler = Edge(Corner(catalog: catalog).Realize());
      var usual = Edge(Corner().Realize());

      // Assert: The same box with the stand-in's key, hiding nothing.
      Assert.Equal((usual.Position, usual.Scale, EnPieceSides.None), (filler.Position, filler.Scale, filler.HiddenSides));
      Assert.Equal(DebugKeys.Missing, Corner(catalog: catalog).Realize().KeyOf(filler));
    }

    [Fact]
    public void OwnerChangedBeyondTheFillersFace_InTheNextChunk_RedoesItsMaterial()
    {
      // Arrange: A corner at the chunk border x = 16 whose walls get their outside from what lies in the chunk before it.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(16, 4, 1), new LilPoint(3, 3, 1)), Catalog.Yard);
      var building = plan.Area(LilBox.FromCell(new LilPoint(0, 0, 0)));
      plan.Fill(EnDimension.X, 16, 4, 1, 3, 1, plan.Wall).Fill(EnDimension.Y, 4, 16, 1, 3, 1, plan.Wall);
      plan.Realize();
      var before = FinishKey(plan.Map, Edge(plan).Materials.M0);

      // Act: Build a room on the walls' other sides.
      plan.Editor.FillOwners(1, new LilBox(new LilPoint(13, 1, 1), new LilPoint(3, 6, 1)), building);
      plan.RealizeAndCompare();

      // Assert: The filler follows.
      Assert.Equal((Catalog.OtherFacade, DebugKeys.Wallpaper), (before, FinishKey(plan.Map, Edge(plan).Materials.M0)));
    }
  }

  #endregion

  /// <summary>Fillers along missing blocks of a platform, realized again after edits across chunk borders.</summary>
  public sealed class MissingBlockTests
  {
    /// <summary>
    /// A 3×7 platform on walls round its outline, its blocks at x 2, y 2..4 as given, placed at (13, 11): its max-X wall
    /// lies on X = 16, and its row y 5 starts the next chunk (Y = 16).
    /// </summary>
    private static PlatformPlan Platform(char block) => new(
      ["+-+-+-+", "|# # #|", "+ + + +", "|# # #|", "+ + + +", $"|# # {block}|", "+ + + +", $"|# # {block}|", "+ + + +", $"|# # {block}|",
        "+ + + +", "|# # #|", "+ + + +", "|# # #|", "+-+-+-+"], origin: new LilPoint(13, 11, 0));

    /// <summary>Top and finish of the fillers on the X = 16 wall's halves (inner, outer) along a row of cells.</summary>
    private static (float Top, ushort Finish)[] RaisedAt(PlatformPlan plan, int y) => plan.Map.Pieces
      .Where(piece => piece.Source.Kind == EnPieceSource.Cells && piece.Position.Z == 0 && piece.Scale.Y == 1 && piece.Position.Y == y
        && piece.Position.X >= 16 - PlatformPlan.Wall / 2 && piece.Position.X <= 16)
      .Select(piece => (piece.Position.Z + piece.Scale.Z, piece.Materials.M0)).ToArray();

    /// <summary>Realize, then assert the map's pieces are those of a full realization.</summary>
    private static void RealizeAndCompare(PlatformPlan plan)
    {
      Realize(plan.Editor);
      AssertLikeFull(plan.Map);
    }

    [Fact]
    public void ThreeBlockGapAlongAnXWall_IsRaisedAlongItsWholeLength()
    {
      // Arrange: A 3-block gap; the wall's middle face there touches no Y or Z face.
      var plan = Platform('x');

      // Act: Realize.
      Realize(plan.Editor);

      // Assert: Both halves of every wall face along the gap are raised.
      for (var y = 13; y <= 15; y++)
      {
        var raised = RaisedAt(plan, y);
        Assert.True(raised.Length == 2 && raised.All(half => half == (PlatformPlan.Slab / 2, plan.Top)), $"Row {y}: {string.Join(", ", raised)}.");
      }
    }

    [Fact]
    public void BlockClearedRestoredAndHoled_EqualsFullRealizationEachTime()
    {
      // Arrange: The whole platform, realized.
      var plan = Platform('#');
      var block = plan.At(2, 3);
      Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;

      // Act/Assert: Clear the block: the wall's inner half is raised too.
      plan.SetSlab(block, 0);
      RealizeAndCompare(plan);
      Assert.Equal(2, RaisedAt(plan, block.Y).Length);

      // Act/Assert: Put it back: as before.
      plan.SetSlab(block, plan.SlabType);
      RealizeAndCompare(plan);
      Assert.Single(RaisedAt(plan, block.Y));
      Assert.Equal(before, plan.Map.Pieces.Count);

      // Act/Assert: Cut a hole instead: raised again.
      var hole = plan.CutHole(block);
      RealizeAndCompare(plan);
      Assert.Equal(2, RaisedAt(plan, block.Y).Length);

      // Act/Assert: Remove the hole: as before.
      plan.Editor.RemoveOpening(hole);
      RealizeAndCompare(plan);
      Assert.Equal(before, plan.Map.Pieces.Count);
    }

    [Fact]
    public void SlabAtTheFarEndOfAGap_InTheNextChunk_RedoesTheWholeGap()
    {
      // Arrange: The 3-block gap at y 13..15, realized; the slab at its far end (y 16) lies in the next chunk.
      var plan = Platform('x');
      var end = plan.At(2, 5);
      Assert.Equal(16, end.Y);
      Realize(plan.Editor);

      // Act: Make that slab thin.
      plan.SetSlab(end, plan.ThinType);
      RealizeAndCompare(plan);

      // Assert: The near end follows it, down to the thin slab.
      var lowered = RaisedAt(plan, 13);
      Assert.True(lowered.Length == 2 && lowered.All(half => half == (PlatformPlan.ThinSlab / 2, plan.ThinTop)), $"{string.Join(", ", lowered)}.");

      // Act: Remove it and the one after it: the gap grows past the limit.
      plan.SetSlab(end, 0);
      plan.SetSlab(plan.At(2, 6), 0);
      RealizeAndCompare(plan);

      // Assert: The near end is low.
      Assert.Empty(RaisedAt(plan, 13));

      // Act: Put both back.
      plan.SetSlab(end, plan.SlabType);
      plan.SetSlab(plan.At(2, 6), plan.SlabType);
      RealizeAndCompare(plan);

      // Assert: Raised again.
      Assert.Equal(2, RaisedAt(plan, 13).Length);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void RandomSlabEdits_AcrossChunkBorders_EqualFullRealizationAfterEach(int seed)
    {
      // Arrange: A random 10×10 platform on random walls over the corner of four chunks, realized.
      var random = new Random(seed);
      var plan = PlatformPlan.Random(random, 10, new LilPoint(11, 11, 0));
      Realize(plan.Editor);
      for (var edit = 0; edit < 12; edit++)
      {
        // Act: Flip one slab.
        var position = plan.At(random.Next(10), random.Next(10));
        var open = plan.Space.GetFace(new LilFaceRef(position, EnDimension.Z)).BoundaryType == 0;
        plan.SetSlab(position, open ? plan.SlabType : (ushort)0);

        // Assert: As a full realization.
        RealizeAndCompare(plan);
      }
    }
  }

  /// <summary>Fillers beside missing wall blocks and wall holes, realized again after edits across chunk borders.</summary>
  public sealed class MissingWallBlockTests
  {
    /// <summary>Realize, then assert the map's pieces are those of a full realization.</summary>
    private static void RealizeAndCompare(HousePlan plan)
    {
      Realize(plan.Editor);
      AssertLikeFull(plan.Map);
    }

    [Fact]
    public void WallBlockClearedRestoredAndHoled_EqualsFullRealizationEachTime()
    {
      // Arrange: A house 2 high whose roof lies on the border of two chunks, realized; its wall on X = 16.
      var plan = new HousePlan(HousePlan.House(), [], origin: new LilPoint(13, 13, 4));
      Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;
      LilFaceRef[] passage = [plan.At(HousePlan.X(3, 2, -2)), plan.At(HousePlan.X(3, 2, -1))];
      // Fillers outside the wall's plane at the passage: its rim, its threshold and the corner beside it.
      int Outside() => plan.Map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells && piece.Position is { X: 16, Y: >= 15 });
      var whole = Outside();
      // What the open passage adds: its threshold, its top rim, and the corner beside it on each of the two layers.
      const int openPassage = 4;

      // Act/Assert: Clear the upper block, then the lower one: the rims and then the corner are filled.
      plan.Clear(passage[1]);
      RealizeAndCompare(plan);
      plan.Clear(passage[0]);
      RealizeAndCompare(plan);
      Assert.Equal(whole + openPassage, Outside());

      // Act/Assert: Put them back: as before.
      foreach (var block in passage) plan.Set(block);
      RealizeAndCompare(plan);
      Assert.Equal(before, plan.Map.Pieces.Count);

      // Act/Assert: Cut holes instead, then remove them.
      var holes = passage.Select(plan.CutHole).ToList();
      RealizeAndCompare(plan);
      Assert.Equal(whole + openPassage, Outside());
      foreach (var hole in holes) plan.Editor.RemoveOpening(hole);
      RealizeAndCompare(plan);
      Assert.Equal(before, plan.Map.Pieces.Count);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SlabAtTheFootOfAWallEnd_InTheChunkBelow_RedoesItsTop(int originZ)
    {
      // Arrange: A corner passage 3 high, at every height against the chunk borders (4 layers), realized.
      var gaps = Enumerable.Range(-3, 3).Select(z => HousePlan.X(3, 2, z));
      var plan = new HousePlan(HousePlan.House(height: 3), gaps, origin: new LilPoint(13, 13, originZ));
      Realize(plan.Editor);
      int AtTheTop() => plan.Map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells && piece.Scale.Z > 0.5f
        && piece.Position is { X: 16, Y: > 15 } && piece.Position.Z == originZ - 1);
      Assert.Equal(2, AtTheTop());

      // Act/Assert: Without the floor there, the wall end borders no gap.
      var floor = plan.At(HousePlan.Z(2, 2, -3));
      plan.Clear(floor);
      RealizeAndCompare(plan);
      Assert.Equal(0, AtTheTop());

      // Act/Assert: With it, filled again.
      plan.Set(floor);
      RealizeAndCompare(plan);
      Assert.Equal(2, AtTheTop());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void HoleAtTheHousesCorner_AwayFromFloorAndRoof_EqualsFullRealizationEachTime(int originZ)
    {
      // Arrange: A house 5 high, at every height against the chunk borders (4 layers), realized.
      var plan = new HousePlan(HousePlan.House(height: 5), [], origin: new LilPoint(13, 13, originZ));
      Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;

      // Act/Assert: Cut three blocks at the corner, one after the other: each time the corner stays filled.
      var blocks = Enumerable.Range(-4, 3).Select(z => plan.At(HousePlan.X(3, 2, z))).ToList();
      var holes = new List<int>();
      foreach (var block in blocks)
      {
        holes.Add(plan.CutHole(block));
        RealizeAndCompare(plan);
        foreach (var cut in blocks.Take(holes.Count))
          Assert.True(plan.Map.Pieces.Any(piece => piece.Source.Kind == EnPieceSource.Cells && piece.Position is { X: >= 16, Y: >= 15 }
            && piece.Position.Z <= cut.Cell.Z + 0.5f && piece.Position.Z + piece.Scale.Z >= cut.Cell.Z + 0.5f), $"No filler at the corner beside {cut}.");
      }

      // Act/Assert: A fourth one makes the gap too high; without them, as before.
      holes.Add(plan.CutHole(plan.At(HousePlan.X(3, 2, -5))));
      RealizeAndCompare(plan);
      foreach (var hole in holes)
      {
        plan.Editor.RemoveOpening(hole);
        RealizeAndCompare(plan);
      }
      Assert.Equal(before, plan.Map.Pieces.Count);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void GapsFollowedAlongAWall_EditsAtTheirFarEnds_EqualFullRealizationEachTime(int originZ)
    {
      // Arrange: A house 5 high across chunk borders: a hole 3 high and wide beside the wall on y = 5, and the roof and the
      // other wall missing beside the corner (4, 0), 4 long; realized.
      var gaps = (from y in Enumerable.Range(2, 3) from z in Enumerable.Range(-4, 3) select HousePlan.X(4, y, z))
        .Concat(Enumerable.Range(0, 4).SelectMany(x => new[] { HousePlan.Z(x, 0, 0), HousePlan.Y(x, 0, -1) })).ToArray();
      var plan = new HousePlan(HousePlan.House(4, 5, 5), gaps, origin: new LilPoint(12, 13, originZ));
      Realize(plan.Editor);
      var before = plan.Map.Pieces.ToList();

      // Act/Assert: Remove and restore what the gaps end at: the facade above and below the hole, the roof and the wall
      // round the corner, and the side wall; then fill and reopen a block within each gap.
      foreach (var face in new[] { HousePlan.X(4, 4, -1), HousePlan.X(4, 4, -5), HousePlan.Z(3, 1, 0), HousePlan.Y(3, 0, -2), HousePlan.X(4, 0, -1),
        HousePlan.Y(3, 5, -3) })
      {
        plan.Clear(plan.At(face));
        RealizeAndCompare(plan);
        plan.Set(plan.At(face));
        RealizeAndCompare(plan);
        Assert.Equal(before.Count, plan.Map.Pieces.Count);
      }
      foreach (var face in new[] { HousePlan.X(4, 3, -3), HousePlan.Z(2, 0, 0) })
      {
        plan.Set(plan.At(face));
        RealizeAndCompare(plan);
        plan.Clear(plan.At(face));
        RealizeAndCompare(plan);
        Assert.Equal(before.Count, plan.Map.Pieces.Count);
      }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CornerOpenFromFloorToRoof_EditsOfWhatClosesIt_EqualFullRealizationEachTime(int originZ)
    {
      // Arrange: A house 3 high across chunk borders, its walls missing at the corner (5, 5) from floor to roof, 2 blocks
      // along each side; realized. The roof closes the gap above the floor's edge, the floor the gap below the roof's.
      var gaps = from z in Enumerable.Range(-3, 3) from i in new[] { 3, 4 } from face in new[] { HousePlan.X(5, i, z), HousePlan.Y(i, 5, z) } select face;
      var plan = new HousePlan(HousePlan.House(5, 5, 3), gaps, origin: new LilPoint(12, 13, originZ));
      Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;

      // Act/Assert: Remove and restore a block of the roof and of the floor over and under the gap, 3 layers from the other.
      foreach (var face in new[] { HousePlan.Z(4, 4, 0), HousePlan.Z(4, 3, 0), HousePlan.Z(4, 4, -3), HousePlan.Z(3, 4, -3) })
      {
        plan.Clear(plan.At(face));
        RealizeAndCompare(plan);
        plan.Set(plan.At(face));
        RealizeAndCompare(plan);
        Assert.Equal(before, plan.Map.Pieces.Count);
      }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void WallHoleWhereAFloorAndAWallMeet_EditsAtItsFarEnds_EqualFullRealizationEachTime(int originZ)
    {
      // Arrange: The largest hole whose sides are both filled, across chunk borders, realized.
      var plan = HousePlan.WallHole(4, 3, origin: new LilPoint(12, 13, originZ));
      Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;

      // Act/Assert: Remove and restore the wall past each far end, then the floor and the wall at the joint.
      foreach (var face in new[] { HousePlan.X(3, 1, -1), HousePlan.X(3, 2, -1), HousePlan.X(3, 6, -4), HousePlan.X(3, 6, -5), HousePlan.Z(2, 1, -4),
        HousePlan.Y(2, 2, -5) })
      {
        plan.Clear(plan.At(face));
        RealizeAndCompare(plan);
        plan.Set(plan.At(face));
        RealizeAndCompare(plan);
        Assert.Equal(before, plan.Map.Pieces.Count);
      }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void RandomWallEdits_AcrossChunkBorders_EqualFullRealizationAfterEach(int seed)
    {
      // Arrange: A random house with gaps where four chunks meet, at a random height against the chunk borders; realized.
      var random = new Random(seed);
      var height = 1 + seed % 4;
      var plan = HousePlan.Random(random, height, new LilPoint(13, 13, random.Next(0, 4)), thinSlabs: true);
      Realize(plan.Editor);
      for (var edit = 0; edit < 15; edit++)
      {
        // Act: Add, remove or thin one face.
        var face = plan.At(HousePlan.RandomFace(random, height));
        if (!plan.IsSet(face)) plan.Set(face);
        else if (random.Next(3) == 0) plan.Set(face, thin: true);
        else plan.Clear(face);

        // Assert: As a full realization.
        RealizeAndCompare(plan);
      }
    }
  }

  /// <summary>Order of filler pieces across chunk borders, and fillers of clean chunks kept.</summary>
  public sealed class FillerOrderTests
  {
    /// <summary>
    /// A room of cells (12..19, 12..19, 0..1) with a slab floor and walls on all four sides, crossing the chunk borders
    /// at X = 16 and Y = 16 (4 chunks, each with fillers of its own). Not realized.
    /// </summary>
    private static LevelMapEditor FourChunkRoom()
    {
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      editor.FillOwners(space, new LilBox(new LilPoint(12, 12, 0), new LilPoint(8, 8, 2)), area);
      const EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = flags, Thickness = SlabThickness });
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = WallThickness });
      editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 0, 12, 12, 8, 8), new LilFace(slab, 0, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 12, 12, 0, 8, 2), new LilFace(wall, 0, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 20, 12, 0, 8, 2), new LilFace(wall, 0, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 12, 12, 0, 8, 2), new LilFace(wall, 0, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 20, 12, 0, 8, 2), new LilFace(wall, 0, 0, 0));
      return editor;
    }

    [Fact]
    public void Fillers_AcrossChunkBorders_FollowGlobalVertexOrder()
    {
      // Arrange: The four-chunk room; one (Z, Y) row of vertices spans two chunks.
      var editor = FourChunkRoom();

      // Act: Realize.
      Realize(editor);
      var mins = editor.Map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Cells).Select(piece => Vertex(piece.Source.Box!.Value)).ToList();
      static LilPoint Vertex(LilBox box) => box.Size.X <= 3 ? box.Min : new LilPoint(box.Min.X + GapFaces.MaxLength + 1, box.Min.Y + GapFaces.MaxLength + 1,
        box.Min.Z + (box.Size.Z > 3 ? GapFaces.MaxHeight : 0));

      // Assert: Fillers exist on both sides of both borders, within one row; their dependency boxes (whose minimum is
      // the vertex − 1, less the reach of a search and the far side of its walls) come in (Z, Y, X) order of the vertex.
      Assert.True(mins.Any(min => min.X < 15 && min.Y == 11) && mins.Any(min => min.X > 16 && min.Y == 11), "A row of fillers crosses X = 16.");
      Assert.True(mins.Any(min => min.Y < 15) && mins.Any(min => min.Y > 16), "Fillers on both sides of Y = 16.");
      var sorted = mins.OrderBy(min => (min.Z, min.Y, min.X)).ToList();
      Assert.True(mins.SequenceEqual(sorted), $"Fillers out of vertex order: {string.Join(" ", mins)}.");
    }

    [Fact]
    public void Fillers_AreThoseOfEveryVertexAndEdge_NoneMissed()
    {
      // All around a house of 5 × 5 cells and up to 4 layers below its roof on Z = 0.
      var around = new LilBox(new LilPoint(-2, -2, -5), new LilPoint(10, 10, 7));
      for (var seed = 0; seed < 40; seed++)
      {
        // Arrange: A random house with gaps, across chunk borders on every axis.
        var random = new Random(seed);
        var origin = new LilPoint(ChunkAddressing.ChunkSizeX - 1, ChunkAddressing.ChunkSizeY - 2, ChunkAddressing.ChunkSizeZ + 1);
        var plan = HousePlan.Random(random, random.Next(1, 5), origin, thinSlabs: seed % 2 == 0);

        // Act: Realize.
        Realize(plan.Editor);

        // Assert: A piece for every filler found by asking everywhere, whichever faces are around it.
        var expected = new List<(Vector3 Min, Vector3 Size)>();
        foreach (var offset in around.Cells())
        {
          var vertex = new LilPoint(origin.X + offset.X, origin.Y + offset.Y, origin.Z + offset.Z);
          var fillers = NotchFillers.ForVertex(plan.Map, plan.Space, vertex)
            .Concat(NotchFillers.Axes.SelectMany(axis => NotchFillers.ForEdge(plan.Map, plan.Space, vertex, axis)));
          expected.AddRange(fillers.Select(filler => (filler.Min, filler.Max - filler.Min)));
        }
        var actual = plan.Map.Pieces.Where(IsNotchFiller).Select(piece => (piece.Position, piece.Scale)).ToList();
        var missed = expected.Except(actual).ToList();
        Assert.True(expected.Count > 0 && missed.Count == 0 && actual.Count == expected.Count,
          $"Seed {seed}: {actual.Count} pieces for {expected.Count} fillers; without one: {string.Join(", ", missed)}.");
      }
    }

    [Fact]
    public void FloorEditInOneChunk_LeavesFillersOfCleanNeighborChunks()
    {
      // Arrange: The four-chunk room, realized.
      var editor = FourChunkRoom();
      var map = editor.Map;
      Realize(editor);
      var fillers = map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells);

      // Act: Give one floor face in the middle of chunk (0, 0, 0), away from its fillers, the wall type (2), then realize.
      editor.SetFace(1, new LilFaceRef(new LilPoint(13, 13, 0), EnDimension.Z), new LilFace(2, 0, 0, 0));
      Realize(editor);

      // Assert: The fillers of the other chunks are not added twice; the same as a full realization.
      var after = map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells);
      Assert.True(after == fillers, $"{fillers} fillers before, {after} after.");
      AssertLikeFull(map);
    }
  }
}
