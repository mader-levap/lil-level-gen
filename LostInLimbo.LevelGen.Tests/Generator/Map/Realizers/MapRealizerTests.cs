using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="MapRealizer"/>: completed maps, stale pieces, and realizing again after edits.</summary>
public sealed class MapRealizerTests
{
  #region One realization

  /// <summary>What one realization of a hand-made map does.</summary>
  public sealed class RealizeTests
  {
    [Fact]
    public void HandMadeRoom_GivesFacesFillersOpeningsAndEntities_ThenStrips()
    {
      // Arrange: The hand-made room.
      var editor = HandMadeRoom();

      // Act: Realize it.
      Realize(editor);
      var map = editor.Map;

      // Assert: 21 faces − 3 under openings; 9 fillers (2 on the wall corner, 3 under each wall's floor edge, 1 at the
      // corner vertex); then openings and entities by id (the reservation has none); strips last.
      var strips = RimStripsOf(map);
      var others = map.Pieces.Take(map.Pieces.Count - strips.Length).ToList();
      Assert.True(strips.Length > 0 && map.Pieces.Skip(others.Count).SequenceEqual(strips), "Strips last.");
      Assert.True(others.Take(18).All(piece => piece.Source.Kind == EnPieceSource.Faces), "Faces first.");
      Assert.True(others.Skip(18).Take(9).All(IsNotchFiller), "Fillers next.");
      Assert.Equal([(EnPieceSource.Opening, Door), (EnPieceSource.Opening, Window), (EnPieceSource.Entity, Chair), (EnPieceSource.Entity, Painting),
        (EnPieceSource.Entity, Wardrobe), (EnPieceSource.Entity, Probe)], others.Skip(27).Select(piece => (piece.Source.Kind, piece.Source.Id)).Distinct());

      // Assert: Base looks, since nothing has others; realized at revision 0 (the room's), now at revision 1, nothing stale.
      Assert.True(map.Pieces.All(piece => piece.Variant == 0 && piece.SpaceId == 1), "Variant 0, space 1.");
      Assert.True(map.RealizedRevision == 0 && map.Revision == 1 && MapCompare.StaleChunks(map).Count == 0,
        $"Realized {map.RealizedRevision}, revision {map.Revision}, stale {string.Join(", ", MapCompare.StaleChunks(map))}.");
    }

    [Fact]
    public void Realize_TwiceFromTheSameMap_GivesTheSamePiecesInTheSameOrder()
    {
      // Arrange/Act: Two equal rooms.
      var (first, second) = (HandMadeRoom(), HandMadeRoom());
      Realize(first);
      Realize(second);

      // Assert: Equal maps.
      DeepAssert.Equal(first.Map, second.Map);
    }

    [Theory]
    [InlineData(CoordinateLimits.MinCell, CoordinateLimits.MinCell, EnFaceSide.B)]
    [InlineData(CoordinateLimits.MaxCell + 1, CoordinateLimits.MaxCell, EnFaceSide.A)]
    public void DoorOnTheOutermostPlane_IsRealized_WithoutWhatLiesBeyond(int plane, int room, EnFaceSide inside)
    {
      // Arrange: A room at the coordinate limit; a wall on its outer side with a door seen from inside.
      var plan = new ThemePlan();
      plan.Area(new LilBox(new LilPoint(0, room, 0), new LilPoint(1, 1, 3)));
      plan.Fill(EnDimension.Y, plane, 0, 0, 1, 3, plan.Wall);
      var door = plan.Open(new LilFaceRect(EnDimension.Y, plane, 0, 0, 1, 2),
        change: spec => spec with { Front = inside, Inset = new LilInset(0.1f, 0.115f, 0.1f, 0.1f) });

      // Act: Realize, again after a change.
      plan.RealizeAndCompare();
      plan.Fill(EnDimension.Y, plane, 0, 2, 1, 1, plan.ThickWall).RealizeAndCompare();

      // Assert: The wall and the door's front, not its back, which no cell could see.
      Assert.Single(plan.Panels(EnDimension.Y, plane, 0, 2));
      var keys = PiecesOfOpening(plan.Map, door).Select(plan.KeyOf).ToList();
      Assert.True(keys.Contains(DebugKeys.Door) && !keys.Contains(DebugKeys.DoorBack), string.Join(", ", keys));
      Assert.All(plan.Map.Pieces, piece => Assert.True(CoordinateLimits.IsPositionInLimits(piece.Position), $"{piece.Position}"));
    }

    [Fact]
    public void Realize_WithoutArguments_Throws()
    {
      // Act/Assert: Both are needed.
      Assert.Throws<ArgumentNullException>(() => new MapRealizer(null!));
      Assert.Throws<ArgumentNullException>(() => new MapRealizer(DebugThemeCatalog.Shared).Realize(null!));
    }
  }

  #endregion

  /// <summary>Pieces of completed placeholder maps: counts, overlaps, and equality with a full realization.</summary>
  public sealed class CompletedMapTests
  {
    [Fact]
    public void PieceCount_MatchesFacesOpeningsAndEntities_PlusFillersAndStrips()
    {
      foreach (var seed in Enumerable.Range(0, 20))
      {
        // Arrange: A completed placeholder map.
        var map = CompletedWorld(seed).Map;

        // Act: Count faces with a boundary, those cut by an opening, live doors and windows and their dressings, live features
        // and live non-reserve entities.
        var (boundaryFaces, cutFaces) = (0, 0);
        foreach (var space in map.Spaces.Where(space => !space.Removed))
          foreach (var (_, chunk) in space.Geometry.SortedChunks())
            foreach (var face in chunk.Faces.Where(face => face.BoundaryType != 0))
            {
              boundaryFaces++;
              if (face.Opening != 0) cutFaces++;
            }
        var doors = map.Openings.Count(opening => opening is { Removed: false, Kind: EnOpeningKind.Doorway });
        var windows = map.Openings.Count(opening => opening is { Removed: false, Kind: EnOpeningKind.Window });
        var dressings = map.Openings.Where(opening => !opening.Removed).Sum(opening => (opening.DressingFront != 0 ? 1 : 0) + (opening.DressingBack != 0 ? 1 : 0));
        var features = map.Features.Count(feature => !feature.Removed);
        var entities = map.Entities.Count(entity => !entity.Removed && entity.Kind != EnEntityKind.Reserve);

        // Assert: One piece each, five per door with its threshold, and no seams within one look, besides fillers, strips on rims and wall fill (a room always has corners).
        const int doorPieces = 5;
        var expected = boundaryFaces - cutFaces + doorPieces * doors + windows + dressings + features + entities;
        var fillers = map.Pieces.Count(IsNotchFiller);
        var actual = map.Pieces.Count(piece => !IsNotchFiller(piece) && KeyOf(map, piece) != DebugKeys.FillPanel);
        Assert.True(actual == expected, $"Seed {seed}: {actual} pieces besides fillers, expected {expected}: {boundaryFaces} faces, {cutFaces} cut, " +
          $"{doors} doors, {windows} windows, {dressings} dressings, {features} features, {entities} entities.");
        Assert.True(fillers > 0, $"Seed {seed}: no fillers.");

        // Assert: Nothing is missing.
        Assert.DoesNotContain(map.Pieces, piece => KeyOf(map, piece) == DebugKeys.Missing);
      }
    }

    [Fact]
    public void FillersAndWallFill_OverlapNoPanelFrameOrOtherFiller()
    {
      var strips = 0;
      var holes = 0;
      foreach (var seed in SweepSeeds.Until(20, 500, () => strips > 0 && holes > 0))
      {
        // Arrange: A completed placeholder map; the boxes of its panels, frames, fillers and wall fill.
        var map = CompletedWorld(seed).Map;
        holes += map.Openings.Count(opening => !opening.Removed && opening.Kind == EnOpeningKind.Hole);
        var boxes = new List<(int SpaceId, string Name, Vector3 Min, Vector3 Max, bool Filler)>();
        foreach (var piece in map.Pieces.Where(piece => !IsRimStrip(map, piece)))
        {
          if (IsNotchFiller(piece)) boxes.Add((piece.SpaceId, $"filler at {piece.Position}", piece.Position, piece.Position + piece.Scale, true));
          else if (piece.Source.Kind == EnPieceSource.Faces && piece.Source.Rect is { } rect) boxes.Add(WallBox(map, piece.SpaceId, $"face {rect}", rect, PlaneSpan.Of(rect)));
          else if (piece.Source.Kind == EnPieceSource.Opening && KeyOf(map, piece) == DebugKeys.FillPanel)
          {
            var (side, span) = SpanOf(piece);
            boxes.Add(WallBox(map, piece.SpaceId, $"fill of opening {piece.Source.Id}", map.Openings[piece.Source.Id - 1].Rect, span, side));
            strips++;
          }
        }
        foreach (var opening in map.Openings.Where(opening => !opening.Removed && opening.Kind != EnOpeningKind.Hole))
        {
          // The frame's ends may lie inside perpendicular panels; a door's lower one lies on the floor.
          var trim = OpeningTrims.Of(map, map.Spaces[opening.SpaceId - 1], opening.Rect);
          var (rect, outline) = (opening.Rect, OutlineOf(map, opening.Id, DebugThemeCatalog.Shared));
          boxes.Add(WallBox(map, opening.SpaceId, $"opening {opening.Id}", rect, new PlaneSpan(MathF.Max(outline.MinU, rect.MinU + trim.MinU),
            MathF.Min(outline.MaxU, rect.MaxU - trim.MaxU), MathF.Max(outline.MinV, rect.MinV + trim.MinV), MathF.Min(outline.MaxV, rect.MaxV - trim.MaxV))));
        }

        // Act/Assert: No filler and no wall fill overlaps another box of its space.
        foreach (var filler in boxes.Where(box => box.Filler))
          foreach (var other in boxes.Where(box => box.SpaceId == filler.SpaceId && box != filler))
            Assert.False(Overlap(filler.Min, filler.Max, other.Min, other.Max),
              $"Seed {seed}: {filler.Name} {filler.Min}–{filler.Max} overlaps {other.Name} {other.Min}–{other.Max}.");
      }

      // Assert: The sweep had wall fill and holes.
      Assert.True(strips > 0 && holes > 0, $"Wall fill {strips}, holes {holes}: the maps should have both, or the test checks less than meant.");
    }

    /// <summary>The box of a span of a wall: as deep as the wall, or half of it on one side, which makes it a filler.</summary>
    private static (int, string, Vector3, Vector3, bool) WallBox(LilMap map, int spaceId, string name, LilFaceRect rect, PlaneSpan span, EnFaceSide? side = null)
    {
      var type = map.Spaces[spaceId - 1].GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType;
      var half = map.BoundaryTypes[type].Thickness / 2;
      return (spaceId, name, PanelFrame.ToWorld(rect.Axis, side == EnFaceSide.B ? rect.Plane : rect.Plane - half, span.MinU, span.MinV),
        PanelFrame.ToWorld(rect.Axis, side == EnFaceSide.A ? rect.Plane : rect.Plane + half, span.MaxU, span.MaxV), side is not null);
    }

    /// <summary>Whether two boxes overlap by more than <see cref="Tolerance"/> on every axis.</summary>
    private static bool Overlap(Vector3 minA, Vector3 maxA, Vector3 minB, Vector3 maxB) =>
      minA.X < maxB.X - Tolerance && minB.X < maxA.X - Tolerance && minA.Y < maxB.Y - Tolerance && minB.Y < maxA.Y - Tolerance
      && minA.Z < maxB.Z - Tolerance && minB.Z < maxA.Z - Tolerance;

    [Fact]
    public void Realize_GeneratedMap_AddsNoStringOrFinish()
    {
      foreach (var seed in Enumerable.Range(0, 20))
      {
        // Arrange: A generated map that was never realized; its root step has added all a realization may need.
        var world = MapRunHelpers.NewWorld();
        var generator = NewGenerator(seed, world);
        MapRunHelpers.RunToCompletion(generator);
        var (strings, finishes) = (world.Map.Strings.ToArray(), world.Map.Finishes.ToArray());
        Assert.True(world.Map.Pieces.Count == 0, $"Seed {seed}: realized already.");

        // Act: Realize.
        generator.Realize();

        // Assert: The same tables, so they don't depend on where generation stopped; and nothing was missing.
        Assert.Equal(strings, world.Map.Strings);
        Assert.Equal(finishes, world.Map.Finishes);
        Assert.DoesNotContain(world.Map.Pieces, piece => KeyOf(world.Map, piece) == DebugKeys.Missing);
      }
    }

    [Fact]
    public void Realize_CleanMap_ChangesNothing()
    {
      // Arrange: A completed, realized map and a copy of it.
      var map = CompletedWorld(3).Map;
      var before = WorldCopy.Copy(new LilWorld { Map = map })!.Map;

      // Act: Realize again.
      var realized = Realize(new LevelMapEditor(map, 3), DebugThemeCatalog.Shared);

      // Assert: Nothing to do; the map, revisions included, is unchanged.
      Assert.False(realized, "A clean map should not be realized again.");
      DeepAssert.Equal(before, map);
    }

    [Fact]
    public void CompletedMap_EqualsFullRealization()
    {
      foreach (var seed in Enumerable.Range(0, 10))
      {
        // Arrange/Act: A completed map (realized once, at the end).
        var map = CompletedWorld(seed).Map;

        // Assert: The same content as a full realization from scratch, which adds no string or finish.
        AssertLikeFull(map, DebugThemeCatalog.Shared);
      }
    }

    /// <summary>Pieces of space 1 whose source is gone or was never there, and pieces of spaces that are.</summary>
    public static TheoryData<string, int, EnPieceSource, int> LostPieces => new()
    {
      { "no space", 0, EnPieceSource.None, 0 },
      { "space past the list", 9, EnPieceSource.None, 0 },
      { "removed space", 3, EnPieceSource.None, 0 },
      { "faces without a rect", 1, EnPieceSource.Faces, 0 },
      { "cells without a box", 1, EnPieceSource.Cells, 0 },
      { "opening 0", 1, EnPieceSource.Opening, 0 },
      { "opening past the list", 1, EnPieceSource.Opening, 99 },
      { "removed opening", 1, EnPieceSource.Opening, 3 },
      { "feature past the list", 1, EnPieceSource.Feature, 99 },
      { "removed feature", 1, EnPieceSource.Feature, 1 },
      { "entity past the list", 1, EnPieceSource.Entity, 99 },
      { "removed entity", 1, EnPieceSource.Entity, 6 },
    };

    [Theory]
    [MemberData(nameof(LostPieces))]
    public void PieceWhoseSourceIsGone_IsRemoved_AlsoWhereNothingElseChanged(string lost, int space, EnPieceSource kind, int id)
    {
      // Arrange: The room in space 1 with a removed opening, feature and entity; an empty space 2 and a removed space 3; realized.
      var editor = HandMadeRoom();
      var map = editor.Map;
      editor.RemoveOpening(editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
        Inset = new LilInset(0.05f, 0.05f, 0.05f, 0.05f),
      }));
      editor.RemoveFeature(editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, 1, 2)),
      }));
      Add(editor, EnEntityKind.Marker, map.Entities[Probe - 1].Type, new(1.5f, 2.5f, 0.3f), new(1, 2, 0), EnMount.None);
      editor.RemoveEntity(map.Entities.Count);
      var other = editor.AddSpace();
      editor.RemoveSpace(editor.AddSpace());
      Realize(editor);
      var before = map.Pieces.ToArray();

      // Act: The lost piece appears (as in a map from elsewhere), something changes in space 2 only, and the map is realized again.
      map.Pieces.Add(new LilPiece { AssetKey = before[0].AssetKey, SpaceId = space, Source = new LilPieceSource(kind, null, null, id) });
      editor.SetCell(other, new LilPoint(0, 0, 0), LilCell.Solid());
      var realized = Realize(editor);

      // Assert: It is gone; the room's pieces stay as they were.
      Assert.True(realized, "Space 2 changed.");
      Assert.True(before.SequenceEqual(map.Pieces.Where(piece => piece.SpaceId != other)), $"{lost}: {map.Pieces.Count} pieces, {before.Length} before.");
    }

    [Fact]
    public void RemoveEntity_AfterRealization_DropsOnlyItsPieceAndMarksStale()
    {
      // Arrange: A completed map; its spawn.
      var map = CompletedWorld(5).Map;
      var spawn = map.Entities.Single(entity => entity.Kind == EnEntityKind.Spawn);
      var count = map.Pieces.Count;

      // Act: Remove the spawn.
      new LevelMapEditor(map, 5).RemoveEntity(spawn.Id);

      // Assert: One piece fewer, none sourced from it, and its chunks stale.
      Assert.True(map.Pieces.Count == count - 1, $"{map.Pieces.Count} pieces, expected {count - 1}.");
      Assert.DoesNotContain(map.Pieces, piece => piece.Source.Kind == EnPieceSource.Entity && piece.Source.Id == spawn.Id);
      Assert.True(MapCompare.StaleChunks(map).Count > 0, "Removing an entity should leave stale chunks.");
    }

    [Fact]
    public void FurnishedEntities_AreOffsetFromTheirLogicalPositions()
    {
      // Arrange: A completed map.
      var map = CompletedWorld(7).Map;

      // Act: The spawn's piece.
      var spawn = map.Entities.Single(entity => entity.Kind == EnEntityKind.Spawn);
      var piece = PieceOf(map, EnPieceSource.Entity, spawn.Id);

      // Assert: Raised by half the debug slab.
      Assert.True(Near(piece.Position - spawn.Position, new Vector3(0, 0, DebugStructure.SlabThickness / 2)),
        $"Spawn piece at {piece.Position}, spawn at {spawn.Position}.");
    }
  }

  /// <summary>Realizing again after edits redoes only what changed, across chunk borders, and matches a full realization.</summary>
  public sealed class IncrementalTests
  {
    /// <summary>Boundary type indices of <see cref="TwoChunkMap"/>.</summary>
    private const ushort Wall = 1, ThickWall = 2;

    /// <summary>Thickness of <see cref="ThickWall"/>, meters.</summary>
    private const float ThickWallThickness = 0.4f;

    /// <summary>Entity id of the crate in <see cref="TwoChunkMap"/>.</summary>
    private const int Crate = 1;

    /// <summary>
    /// Space 1, area 1 owning cells (12..19, 0..2, 0..1), across the chunk plane X = 16; walls on plane Y = 0 over
    /// X 12..19 and on plane X = 16 over Y 0..2 (faces owned by cells X = 16, chunk (1, 0, 0)); a 0.5 m crate (Body,
    /// unmounted) in cell (15, 1, 0) touching the plane X = 16 from below. Realized once.
    /// </summary>
    private static LevelMapEditor TwoChunkMap()
    {
      var editor = new LevelMapEditor(new LilMap(), 1);
      editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
      editor.FillOwners(1, new LilBox(new LilPoint(12, 0, 0), new LilPoint(8, 3, 2)), area);
      editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = WallThickness,
      });
      editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall.thick", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = ThickWallThickness,
      });
      editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 12, 0, 8, 2), new LilFace(Wall, 0, 0, 0));
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(Wall, 0, 0, 0));
      var crate = AddType(editor, "crate", new(-0.25f, -0.25f, 0), new(0.25f, 0.25f, 0.5f), EnOccupancy.Body);
      Add(editor, EnEntityKind.Prop, crate, new(15.75f, 1.5f, 0.2f), new(15, 1, 0), EnMount.None);
      Realize(editor);
      return editor;
    }

    [Fact]
    public void FaceEditInOneChunk_RedoesOnlyPiecesTouchingIt()
    {
      // Arrange: The realized two-chunk map; the face pieces of chunk (0, 0, 0).
      var editor = TwoChunkMap();
      var map = editor.Map;
      var westFaces = map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces && !IsRimStrip(map, piece)
          && piece.Source.Rect!.Value.GetCells(EnFaceSide.B).Min.X < 16)
        .ToList();

      // Act: Thicken one wall face at X = 18 (chunk (1, 0, 0)), then realize.
      editor.SetFace(1, new LilFaceRef(new LilPoint(18, 0, 0), EnDimension.Y), new LilFace(ThickWall, 0, 0, 0));
      Realize(editor);

      // Assert: The west face pieces are the same instances, in order, at the front; the content matches a full
      // realization, the thick face included.
      Assert.True(map.Pieces.Take(westFaces.Count).Zip(westFaces, ReferenceEquals).All(same => same), "West face pieces were redone.");
      AssertLikeFull(map);
      Assert.Contains(map.Pieces, piece => KeyOf(map, piece) == TestCatalogs.Realizer.Wall && MathF.Abs(piece.Scale.Y - ThickWallThickness) <= Tolerance);
    }

    [Fact]
    public void FillerAcrossChunkBorder_FollowsFaceEditInTheOtherChunk()
    {
      // Arrange: The two-chunk map with the Y = 0 wall opened east of X = 16, so the walls meet in an L at (16, 0)
      // (wall X = 16 in chunk (1, 0, 0), wall Y = 0 ending in chunk (0, 0, 0)); realized.
      var editor = TwoChunkMap();
      var map = editor.Map;
      editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 16, 0, 4, 2), default);
      Realize(editor);
      var fillersBefore = map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells);

      // Act: Thicken the last Y = 0 face before the corner (cell X = 15, chunk (0, 0, 0)), then realize.
      editor.SetFace(1, new LilFaceRef(new LilPoint(15, 0, 0), EnDimension.Y), new LilFace(ThickWall, 0, 0, 0));
      Realize(editor);

      // Assert: The corner had fillers (2 rows); the lower one follows the thick face; the same as a full realization.
      Assert.True(fillersBefore == 2, $"{fillersBefore} fillers before.");
      var lower = Assert.Single(map.Pieces, piece => piece.Source.Kind == EnPieceSource.Cells && piece.Position.Z < 0.5f);
      Assert.True(MathF.Abs(lower.Position.Y + ThickWallThickness / 2) <= Tolerance, $"Filler at {lower.Position}.");
      AssertLikeFull(map);
    }

    [Fact]
    public void WallRemoved_RemovesItsFillers()
    {
      // Arrange: The two-chunk map with the Y = 0 wall opened east of X = 16, so the walls meet in an L at (16, 0); realized.
      var editor = TwoChunkMap();
      var map = editor.Map;
      editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 16, 0, 4, 2), default);
      Realize(editor);

      // Act: Open the X = 16 wall, then realize.
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), default);
      Realize(editor);

      // Assert: No filler is left; the same as a full realization.
      Assert.DoesNotContain(map.Pieces, piece => piece.Source.Kind == EnPieceSource.Cells);
      AssertLikeFull(map);
    }

    [Fact]
    public void WallInNeighboringPlusChunk_Changed_RedoesEntityOffset()
    {
      // Arrange: The realized two-chunk map; the crate is pushed off the wall at X = 16 by half its thickness.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var before = PieceOf(map, EnPieceSource.Entity, Crate).Position.X;
      Assert.True(MathF.Abs(before - (15.75f - WallThickness / 2)) <= Tolerance, $"Crate piece X {before}.");

      // Act: Thicken the wall at X = 16 (its faces belong to chunk (1, 0, 0), the crate to chunk (0, 0, 0)), realize.
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0));
      Realize(editor);

      // Assert: The crate's piece follows the thicker wall.
      var after = PieceOf(map, EnPieceSource.Entity, Crate).Position.X;
      Assert.True(MathF.Abs(after - (15.75f - ThickWallThickness / 2)) <= Tolerance, $"Crate piece X {after}.");
    }

    /// <summary>
    /// Space 1 with area 1 owning the cells up to 5 away from a cell, and a boundary of a thickness on each of the given
    /// faces. Not realized.
    /// </summary>
    private static LevelMapEditor AreaAround(LilPoint cell, params (LilFaceRef Face, float Thickness)[] boundaries)
    {
      var editor = new LevelMapEditor(new LilMap(), 1);
      editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
      editor.FillOwners(1, new LilBox(new LilPoint(cell.X - 5, cell.Y - 5, cell.Z - 5), new LilPoint(11, 11, 11)), area);
      foreach (var (face, thickness) in boundaries)
      {
        var type = editor.AddBoundaryType(new LilBoundaryTypeSpec
        {
          Key = $"boundary.{thickness}", Kind = face.Axis == EnDimension.Z ? EnBoundaryKind.Slab : EnBoundaryKind.Wall,
          Flags = EnBoundaryFlags.BlocksMovement, Thickness = thickness,
        });
        editor.SetFace(1, face, new LilFace(type, 0, 0, 0));
      }
      return editor;
    }

    /// <summary>Add an unmounted 1 m cube filling a cell, which may clip 0.2 m into walls on every side; returns its id.</summary>
    private static int AddCube(LevelMapEditor editor, LilPoint cell)
    {
      var type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "cube", Box = new(new Vector3(-0.5f), new Vector3(0.5f)), InnerBox = new(new Vector3(-0.3f), new Vector3(0.3f)),
        Occupancy = EnOccupancy.Body,
      });
      return editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = type, SpaceId = 1, Position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f), Anchor = cell,
        Mount = EnMount.None,
      });
    }

    /// <summary>How far an entity's piece is drawn from its logical position.</summary>
    private static Vector3 ShiftOf(LilMap map, int entityId) => PieceOf(map, EnPieceSource.Entity, entityId).Position - map.Entities[entityId - 1].Position;

    /// <summary>Make a cell unusable for the things beside it: solid, or owned by nobody.</summary>
    private static void Close(LevelMapEditor editor, LilPoint cell, bool isSolid)
    {
      if (isSolid) editor.FillCells(1, LilBox.FromCell(cell), LilCell.Solid(0));
      else editor.FillOwners(1, LilBox.FromCell(cell), 0);
    }

    [Theory]
    [InlineData(EnDimension.X, true)]
    [InlineData(EnDimension.X, false)]
    [InlineData(EnDimension.Y, true)]
    [InlineData(EnDimension.Y, false)]
    [InlineData(EnDimension.Z, true)]
    [InlineData(EnDimension.Z, false)]
    public void CellBeyondMinusSide_InTheNextChunk_Changed_RedoesEntityOffset(EnDimension axis, bool isSolid)
    {
      // Arrange: A cube in a cell that is the first of its chunk along the axis and inside it along the others, pushed
      // half a 0.5 m boundary on its plus side toward the free cell before it; realized.
      var cell = axis switch { EnDimension.X => new LilPoint(16, 5, 1), EnDimension.Y => new LilPoint(5, 16, 1), _ => new LilPoint(5, 5, 4) };
      var editor = AreaAround(cell, (new LilFaceRef(cell.Move(axis, 1), axis), 0.5f));
      var map = editor.Map;
      var cube = AddCube(editor, cell);
      Realize(editor);
      var before = ShiftOf(map, cube);
      Assert.True(Near(before, -0.25f * Unit(axis)), $"{axis}: shift {before} before.");

      // Act: Close the cell before it, in the previous chunk, realize.
      Close(editor, cell.Move(axis, -1), isSolid);
      Realize(editor);

      // Assert: The cube may not leave its cell any more, so it is back in place and clips the boundary, as in a full
      // realization.
      var after = ShiftOf(map, cube);
      Assert.True(Near(after, Vector3.Zero), $"{axis}: shift {after} after.");
      AssertLikeFull(map);
    }

    [Fact]
    public void FarWallBeyondPlusSide_InTheNextChunk_Changed_RedoesEntityOffset()
    {
      // Arrange: A cube in cell (14, 5, 1) between a 0.5 m wall on its plane X = 14 and a 0.8 m one across the free cell
      // beside it, on plane X = 16, whose face belongs to the next chunk; realized.
      var cell = new LilPoint(14, 5, 1);
      var editor = AreaAround(cell, (new LilFaceRef(cell, EnDimension.X), 0.5f), (new LilFaceRef(new LilPoint(16, 5, 1), EnDimension.X), 0.8f));
      var map = editor.Map;
      var cube = AddCube(editor, cell);
      Realize(editor);
      var before = ShiftOf(map, cube);
      Assert.True(Near(before, new Vector3(0.25f, 0, 0)), $"Shift {before} before.");

      // Act: Add a window whose frame stands 0.45 m out of the far wall, realize.
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 16, 5, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
        FrameProtrusion = 0.45f,
      });
      Realize(editor);

      // Assert: The cube is centered between the near wall and the frame, as in a full realization.
      var after = ShiftOf(map, cube);
      Assert.True(Near(after, new Vector3(0.2f, 0, 0)), $"Shift {after} after.");
      AssertLikeFull(map);
    }

    [Fact]
    public void CellBeyondMinusSideOfTheRoot_Changed_RedoesCarriedItem()
    {
      // Arrange: A bench over cells (16..18, 5, 1), pushed off a 0.5 m wall on plane X = 19 toward the free cell before
      // it, and keys on it in cell 18, whose own neighborhood stays in the bench's chunk; realized.
      var cell = new LilPoint(17, 5, 1);
      var editor = AreaAround(cell, (new LilFaceRef(new LilPoint(19, 5, 1), EnDimension.X), 0.5f));
      var map = editor.Map;
      var benchType = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "bench", Box = new(new(-1.5f, -0.25f, 0), new(1.5f, 0.25f, 0.5f)), InnerBox = new(new(-1.3f, -0.25f, 0), new(1.3f, 0.25f, 0.5f)),
        Occupancy = EnOccupancy.Body, Surfaces = [new LilEntitySurface(new Vector3(-1.5f, -0.25f, 0.5f), new Vector3(1.5f, 0.25f, 0.5f))],
      });
      var (_, keysType) = AddStackTypes(editor, new(-0.1f, -0.1f, 0), new(0.1f, 0.1f, 0.1f));
      var bench = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = benchType, SpaceId = 1, Position = new(17.5f, 5.5f, 1f), Anchor = cell, Mount = EnMount.None,
      });
      var keys = AddCarried(editor, keysType, new(18.5f, 5.5f, 1.5f), new(18, 5, 1), bench);
      Realize(editor);
      var before = ShiftOf(map, keys);
      Assert.True(Near(before, new Vector3(-0.25f, 0, 0)), $"Keys' shift {before} before.");

      // Act: Fill the cell before the bench, in the previous chunk, realize.
      Close(editor, new LilPoint(15, 5, 1), isSolid: true);
      Realize(editor);

      // Assert: The keys move back with the bench, which may not leave its cells any more, as in a full realization.
      var after = ShiftOf(map, keys);
      Assert.True(Near(after, Vector3.Zero), $"Keys' shift {after} after.");
      AssertLikeFull(map);
    }

    [Fact]
    public void WallTouchingOnlyTheSupport_Changed_RedoesCarriedItem()
    {
      // Arrange: The realized two-chunk map with a 1.8 m bench over cells (14..15, 2, 0) touching the wall at X = 16, and
      // keys on its −X end in cell 14, whose own neighborhood stays in chunk (0, 0, 0); realized.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var (benchType, keysType) = AddStackTypes(editor, new(-0.9f, -0.25f, 0), new(0.9f, 0.25f, 0.5f));
      var bench = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = benchType, SpaceId = 1, Position = new(15.1f, 2.5f, 0), Anchor = new(15, 2, 0), Mount = EnMount.None,
      });
      var keys = AddCarried(editor, keysType, new(14.3f, 2.5f, 0.5f), new(14, 2, 0), bench);
      Realize(editor);
      var before = PieceOf(map, EnPieceSource.Entity, keys).Position.X;
      Assert.True(MathF.Abs(before - (14.3f - WallThickness / 2)) <= Tolerance, $"Keys piece X {before}.");

      // Act: Thicken the wall at X = 16 (chunk (1, 0, 0)), realize.
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0));
      Realize(editor);

      // Assert: The keys' piece follows the bench's; the same as a full realization.
      var after = PieceOf(map, EnPieceSource.Entity, keys).Position.X;
      var benchShift = PieceOf(map, EnPieceSource.Entity, bench).Position.X - map.Entities[bench - 1].Position.X;
      Assert.True(MathF.Abs(after - (14.3f - ThickWallThickness / 2)) <= Tolerance && MathF.Abs(after - 14.3f - benchShift) <= Tolerance,
        $"Keys piece X {after}, bench shift {benchShift}.");
      AssertLikeFull(map);
    }

    [Fact]
    public void WallTouchingOnlyTheRoot_Changed_RedoesItemTwoLevelsUp()
    {
      // Arrange: The realized two-chunk map with the bench touching the wall at X = 16, a 0.2 m tray on its −X end and
      // keys on the tray (level 2), both in cell 14; realized.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var (benchType, keysType) = AddStackTypes(editor, new(-0.9f, -0.25f, 0), new(0.9f, 0.25f, 0.5f));
      var trayType = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "tray", Box = new(new(-0.1f, -0.1f, 0), new(0.1f, 0.1f, 0.02f)), Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.Bottom,
        Surfaces = [new LilEntitySurface(new Vector3(-0.1f, -0.1f, 0.02f), new Vector3(0.1f, 0.1f, 0.02f))],
      });
      var bench = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = benchType, SpaceId = 1, Position = new(15.1f, 2.5f, 0), Anchor = new(15, 2, 0), Mount = EnMount.None,
      });
      var tray = AddCarried(editor, trayType, new(14.3f, 2.5f, 0.5f), new(14, 2, 0), bench);
      var keys = AddCarried(editor, keysType, new(14.3f, 2.5f, 0.52f), new(14, 2, 0), tray);
      Realize(editor);
      var before = PieceOf(map, EnPieceSource.Entity, keys).Position.X;
      Assert.True(MathF.Abs(before - (14.3f - WallThickness / 2)) <= Tolerance, $"Keys piece X {before}: the root's offset.");

      // Act: Thicken the wall at X = 16 (chunk (1, 0, 0)), realize.
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0));
      Realize(editor);

      // Assert: The keys' piece follows the bench's, as the tray's does; the same as a full realization.
      var after = PieceOf(map, EnPieceSource.Entity, keys).Position.X;
      var trayAfter = PieceOf(map, EnPieceSource.Entity, tray).Position.X;
      Assert.True(MathF.Abs(after - (14.3f - ThickWallThickness / 2)) <= Tolerance && MathF.Abs(after - trayAfter) <= Tolerance,
        $"Keys piece X {after}, tray piece X {trayAfter}.");
      AssertLikeFull(map);
    }

    [Fact]
    public void EditSequence_RealizedAfterEach_EqualsFullRealization()
    {
      // Arrange: The realized two-chunk map.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var crate = map.Entities[Crate - 1].Type;
      Action[] edits =
      [
        () => editor.AddOpening(new LilOpeningSpec
        {
          SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 15, 0, 2, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both,
        }),
        () => Add(editor, EnEntityKind.Prop, crate, new(18.5f, 1.5f, 0), new(18, 1, 0), EnMount.None),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 12, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0)),
        () => editor.RemoveOpening(1),
        () => editor.RemoveEntity(Crate),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), default),
        () => editor.AddOpening(new LilOpeningSpec
        {
          SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 13, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
        }),
      ];

      foreach (var (edit, index) in edits.Select((edit, index) => (edit, index)))
      {
        // Act: The edit, then realization.
        edit();
        Assert.True(Realize(editor), $"Edit {index}: nothing to realize.");

        // Assert: The same content as a full realization; nothing stale.
        AssertLikeFull(map);
        Assert.True(MapCompare.StaleChunks(map).Count == 0, $"Edit {index}: stale {string.Join(", ", MapCompare.StaleChunks(map))}.");
      }
    }

    [Fact]
    public void ConsumerRedrawingChangedChunks_MatchesAllPieces()
    {
      // Arrange: The realized two-chunk map; a consumer holding its pieces grouped by the chunk of their position,
      // and the revision they match.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var crate = map.Entities[Crate - 1].Type;
      var drawn = GroupByPositionChunk(map.Pieces);
      var drawnRevision = map.RealizedRevision;
      Action[] edits =
      [
        // The crate (chunk (0, 0, 0)) is redone through the wall at X = 16, whose faces belong to chunk (1, 0, 0).
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0)),
        () => editor.AddOpening(new LilOpeningSpec
        {
          SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 15, 0, 2, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both,
        }),
        () => Add(editor, EnEntityKind.Prop, crate, new(18.5f, 1.5f, 0), new(18, 1, 0), EnMount.None),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 12, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0)),
        () => editor.RemoveOpening(1),
        () => editor.RemoveEntity(Crate),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), default),
        () => editor.AddOpening(new LilOpeningSpec
        {
          SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 13, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
        }),
        // Only the hidden sides of the wall panel at x = 15 change, in chunk (0, 0, 0); the edit lies in chunk (1, 0, 0).
        () => editor.SetFace(1, new LilFaceRef(new LilPoint(16, 0, 0), EnDimension.Y), default),
      ];

      foreach (var (edit, index) in edits.Select((edit, index) => (edit, index)))
      {
        // Act: The edit and realization; the consumer redraws only the chunks changed since the revision it drew.
        edit();
        Assert.True(Realize(editor), $"Edit {index}: nothing to realize.");
        var current = GroupByPositionChunk(map.Pieces);
        foreach (var space in map.Spaces.Where(space => !space.Removed))
          foreach (var chunk in space.ChunksChangedSince(drawnRevision))
          {
            var key = (space.Id, chunk);
            if (current.TryGetValue(key, out var pieces)) drawn[key] = pieces;
            else drawn.Remove(key);
          }
        drawnRevision = map.RealizedRevision;

        // Assert: The consumer's groups hold exactly the map's pieces.
        AssertSameGroups(current, drawn, $"Edit {index}");
      }
    }

    /// <summary>Pieces grouped by space and by the chunk of their position (the cell it lies in), as a consumer draws them.</summary>
    private static Dictionary<(int SpaceId, LilPoint Chunk), List<LilPiece>> GroupByPositionChunk(IEnumerable<LilPiece> pieces) =>
      pieces.GroupBy(piece => (piece.SpaceId, LilSpace.ChunkKeyOf(new LilPoint(
          (int)MathF.Floor(piece.Position.X), (int)MathF.Floor(piece.Position.Y), (int)MathF.Floor(piece.Position.Z)))))
        .ToDictionary(group => group.Key, group => group.ToList());

    /// <summary>Assert two groupings have the same keys and, per key, the same pieces in any order.</summary>
    private static void AssertSameGroups(Dictionary<(int SpaceId, LilPoint Chunk), List<LilPiece>> expected,
      Dictionary<(int SpaceId, LilPoint Chunk), List<LilPiece>> actual, string step)
    {
      var expectedKeys = expected.Keys.OrderBy(key => key.ToString()).ToList();
      var actualKeys = actual.Keys.OrderBy(key => key.ToString()).ToList();
      Assert.True(expectedKeys.SequenceEqual(actualKeys),
        $"{step}: drawn chunks [{string.Join(", ", actualKeys)}], expected [{string.Join(", ", expectedKeys)}].");
      foreach (var key in expectedKeys)
      {
        var left = actual[key].ToList();
        var missing = expected[key].Where(piece => !left.Remove(piece)).ToList();
        Assert.True(missing.Count == 0 && left.Count == 0,
          $"{step}: chunk {key} is stale: {missing.Count} pieces missing, {left.Count} extra.");
      }
    }

    [Fact]
    public void Realize_RecordsRealizedRevisionAndBeginsNewOne()
    {
      // Arrange: The realized two-chunk map at revision 1; a new revision with an edit.
      var editor = TwoChunkMap();
      var map = editor.Map;
      editor.BeginRevision();
      editor.SetFace(1, new LilFaceRef(new LilPoint(18, 0, 0), EnDimension.Y), new LilFace(ThickWall, 0, 0, 0));

      // Act: Realize.
      Realize(editor);

      // Assert: Realized at 2, now at 3.
      Assert.True(map.RealizedRevision == 2 && map.Revision == 3, $"Realized {map.RealizedRevision}, revision {map.Revision}.");
    }
  }

  #region Random edits

  /// <summary>Realizing after random edits of everything pieces depend on.</summary>
  public sealed class RandomEditTests
  {
    /// <summary>First cell of the edited box, and its size: eight chunks meet in its middle.</summary>
    private static readonly LilPoint Origin = new(13, 13, 1), Size = new(6, 6, 6);

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(6, false)]
    public void PartialRealization_EqualsAFullOne_AfterEveryEdit(int seed, bool hasThreshold)
    {
      // Arrange: Rooms of three themes and free void in blocks around the chunk borders, with looks per area and per piece.
      var catalog = new TestCatalogs.Realizer()
        .AddLooks(EnVariantScope.Area, TestCatalogs.Realizer.Wall, TestCatalogs.Realizer.Half, DebugKeys.Window, DebugKeys.WindowLeft)
        .AddLooks(EnVariantScope.Piece, TestCatalogs.Realizer.Fill, TestCatalogs.Realizer.Mass, TestCatalogs.Realizer.WideDoor, TestCatalogs.Realizer.WideLeaf);
      catalog.Degeneration = catalog.Degeneration with { ComponentMismatch = 0.5f };
      catalog.Assets["tests.lining.other"] = catalog.Assets[TestCatalogs.Realizer.WideLining];
      catalog.Assets["tests.leaf.other"] = catalog.Assets[TestCatalogs.Realizer.WideLeaf];
      catalog.Change(TestCatalogs.Realizer.WideDoor, door => door with
      {
        Threshold = hasThreshold ? TestCatalogs.Realizer.FloorThreshold : ThmSeamDefaults.NoThreshold,
        Components =
        [
          door.Components[0] with { Alternatives = [new ThmAlternative { Asset = "tests.lining.other" }], AlternativeScope = EnAlternativeScope.Unit },
          door.Components[1] with { Alternatives = [new ThmAlternative { Asset = "tests.leaf.other" }] },
        ],
      });
      var plan = new ThemePlan(catalog.Create(), seed);
      var random = new Random(seed);
      var areas = new List<int> { 0 };
      foreach (var theme in new[] { TestCatalogs.Realizer.Main, TestCatalogs.Realizer.Other, TestCatalogs.Realizer.Yard, TestCatalogs.Realizer.Main })
        areas.Add(plan.Area(new LilBox(Origin.Move(EnDimension.X, areas.Count - 1), new LilPoint(1, 1, 1)), theme, degeneration: 25 * areas.Count));
      foreach (var x in new[] { 0, 3 })
      foreach (var y in new[] { 0, 3 })
      foreach (var z in new[] { 0, 3 })
        plan.Editor.FillOwners(1, new LilBox(new LilPoint(Origin.X + x, Origin.Y + y, Origin.Z + z), new LilPoint(3, 3, 3)), areas[random.Next(areas.Count)]);
      var paint = plan.Editor.AddFinish("paint");
      for (var edit = 0; edit < 60; edit++) Edit();
      plan.Realize();
      var kinds = new HashSet<EnPieceSource>();
      var (seams, thresholds, across) = (0, 0, 0);

      for (var round = 0; round < 60; round++)
      {
        // Act: One to three edits, then realization.
        for (var edits = random.Next(1, 4); edits > 0; edits--) Edit();

        // Assert: The same pieces as a full realization: looks, materials, strips and hidden sides included.
        plan.RealizeAndCompare();
        kinds.UnionWith(plan.Map.Pieces.Select(piece => piece.Source.Kind));
        seams += SeamsOf(plan.Map).Length;
        thresholds += plan.Map.Pieces.Count(piece => IsThreshold(plan.Map, piece));
        across += SeamsOf(plan.Map).Count(seam => MathF.Abs(seam.Position.Z % 1 - 0.25f) < Tolerance); // only a threshold is that high
      }

      // Assert: All kinds of pieces occurred.
      Assert.True(kinds.IsSupersetOf([EnPieceSource.Faces, EnPieceSource.Cells, EnPieceSource.Opening]), $"Only {string.Join(", ", kinds)}.");
      Assert.True(seams > 0 && thresholds > 0 && across > 0 == hasThreshold, $"{seams} seams, {across} of them on {thresholds} thresholds.");

      LilPoint Cell() => new(Origin.X + random.Next(Size.X), Origin.Y + random.Next(Size.Y), Origin.Z + random.Next(Size.Z));

      // One random edit; one the editor refuses, or that would cut an opening's wall, is skipped.
      void Edit()
      {
        var cell = Cell();
        var axis = (EnDimension)random.Next(3);
        switch (random.Next(10))
        {
          case 0:
            plan.Editor.SetCell(1, cell, random.Next(2) == 0 ? LilCell.Solid() : default);
            break;
          case 1:
            plan.Editor.SetOwner(1, cell, areas[random.Next(areas.Count)]);
            break;
          case 2 or 3:
            AddOpening(axis, cell);
            break;
          case 4:
            var openings = plan.Map.Openings.Where(opening => !opening.Removed).ToList();
            if (openings.Count > 0) plan.Editor.RemoveOpening(openings[random.Next(openings.Count)].Id);
            break;
          default:
            // A block of up to 2 × 2 faces, mostly a boundary.
            ushort[] types = axis == EnDimension.Z ? [plan.Slab, plan.ThickSlab] : [plan.Wall, plan.ThickWall, plan.Glass];
            var type = random.Next(4) == 0 ? (ushort)0 : types[random.Next(types.Length)];
            var (at, u, v) = InPlane(axis, cell);
            var rect = new LilFaceRect(axis, at, u, v, random.Next(1, 3), random.Next(1, 3));
            if (IsFree(rect)) plan.Fill(axis, at, u, v, rect.SizeU, rect.SizeV, type, type != 0 && random.Next(4) == 0 ? paint : (ushort)0);
            break;
        }
      }

      // Plane and in-plane coordinates of a cell's face on its minimum side.
      static (int Plane, int U, int V) InPlane(EnDimension axis, LilPoint cell) => axis switch
      {
        EnDimension.X => (cell.X, cell.Y, cell.Z), EnDimension.Y => (cell.Y, cell.X, cell.Z), _ => (cell.Z, cell.X, cell.Y),
      };

      // Whether no live opening lies on any face of a rect.
      bool IsFree(LilFaceRect rect) => !plan.Map.Openings.Any(opening => !opening.Removed && opening.Rect.Axis == rect.Axis && opening.Rect.Plane == rect.Plane
        && opening.Rect.MinU < rect.MaxU && rect.MinU < opening.Rect.MaxU && opening.Rect.MinV < rect.MaxV && rect.MinV < opening.Rect.MaxV);

      // Put a wall with a door, window or framed or plain hole on a rect that has no opening yet; often with a floor beside it.
      void AddOpening(EnDimension axis, LilPoint cell)
      {
        if (axis == EnDimension.Z) axis = EnDimension.X;
        var (at, u, v) = InPlane(axis, cell);
        var isDoor = random.Next(2) == 0;
        var rect = new LilFaceRect(axis, at, u, v, isDoor ? random.Next(1, 3) : 1, isDoor ? 2 : 1);
        if (!IsFree(rect) || rect.MaxU > Origin.X + Size.X || rect.MaxV > Origin.Z + Size.Z) return; // X and Y have one range
        plan.Fill(axis, at, u, v, rect.SizeU, rect.SizeV, random.Next(2) == 0 ? plan.Wall : plan.ThickWall);
        if (random.Next(2) == 0) plan.Fill(EnDimension.Z, cell.Z, cell.X, cell.Y, 1, 1, random.Next(2) == 0 ? plan.Slab : plan.ThickSlab);
        if (isDoor && random.Next(2) == 0)
        {
          // Floors of two materials that meet at the door.
          var before = cell.Move(axis, -1);
          plan.Fill(EnDimension.Z, cell.Z, cell.X, cell.Y, 1, 1, plan.Slab, finishB: paint).Fill(EnDimension.Z, before.Z, before.X, before.Y, 1, 1, plan.Slab);
        }
        var kind = isDoor ? random.Next(4) == 0 ? EnOpeningKind.Arch : EnOpeningKind.Doorway : random.Next(3) == 0 ? EnOpeningKind.Hole : EnOpeningKind.Window;
        plan.Open(rect, kind, spec => spec with
        {
          Asset = isDoor && random.Next(2) == 0 ? TestCatalogs.Realizer.WideDoor : null, Front = (EnFaceSide)random.Next(2),
          Inset = isDoor ? new LilInset(0.1f, random.Next(2) == 0 ? ThemePlan.SlabThickness / 2 : 0.25f, 0.1f, 0.05f) : new LilInset(0.05f, 0.05f, 0.05f, 0.05f),
          DressingFront = kind == EnOpeningKind.Window && random.Next(2) == 0 ? DebugKeys.Curtain : null,
        });
      }
    }
  }

  #endregion
}
