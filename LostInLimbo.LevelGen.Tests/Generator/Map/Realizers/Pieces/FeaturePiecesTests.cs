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
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="FeaturePieces"/>: pieces of stairs and ladders.</summary>
public sealed class FeaturePiecesTests
{
  /// <summary>Pieces of stairs, ladders and holes.</summary>
  public sealed class FeaturePieceTests
  {
    /// <summary>Storey height of the stairs map, cells.</summary>
    private const int Storey = 3;

    /// <summary>Slab top above its plane in the stairs map, meters.</summary>
    private const float FloorTop = TestMaps.Stairs.SlabThickness / 2;

    /// <summary>Wall thickness of the ladder's wall, meters.</summary>
    private const float LadderWallThickness = 0.15f;

    /// <summary>A Straight staircase box for the 3 m storey: 5 cells long from the origin, 4 layers high.</summary>
    private static LilBox StraightBox(EnDir direction) => direction is EnDir.N or EnDir.S
      ? new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 5, 4))
      : new LilBox(new LilPoint(0, 0, 0), new LilPoint(5, 1, 4));

    /// <summary>The stairs map with one Straight staircase, realized, and the staircase's feature id.</summary>
    private static (LevelMapEditor Editor, int Stairs) StairsMap(EnDir direction)
    {
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(direction), direction));
      Realize(editor);
      return (editor, id);
    }

    [Theory]
    [InlineData(EnDir.N, 0.5f, 0f)]
    [InlineData(EnDir.S, 0.5f, 5f)]
    [InlineData(EnDir.E, 0f, 0.5f)]
    [InlineData(EnDir.W, 5f, 0.5f)]
    public void StairsPiece_PivotsAtNearEndOnLowerFloor_FacesItsDirection_ScaledToBoxAndRise(EnDir direction, float x, float y)
    {
      // Arrange/Act: A realized Straight staircase between 0.25 m slabs on planes 0 and 3.
      var (editor, id) = StairsMap(direction);
      var map = editor.Map;

      // Assert: Straight key; pivot at the middle of the near end's outer edge, at the lower floor's top; +Y along the
      // direction; scale (width, length, rise).
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      var (dx, dy) = direction.GetOffset();
      Assert.True(map.Strings[piece.AssetKey] == DebugKeys.Stairs(EnFeatureShape.Straight), $"Key {map.Strings[piece.AssetKey]}.");
      Assert.True(Near(piece.Position, new Vector3(x, y, FloorTop)), $"{direction}: pivot {piece.Position}.");
      Assert.True(Near(Vector3.Transform(Vector3.UnitY, piece.Rotation), new Vector3(dx, dy, 0)),
        $"{direction}: +Y turned to {Vector3.Transform(Vector3.UnitY, piece.Rotation)}.");
      Assert.True(Near(piece.Scale, new Vector3(1, 5, Storey)), $"{direction}: scale {piece.Scale}.");
    }

    [Theory]
    [InlineData(EnDir.N)]
    [InlineData(EnDir.E)]
    public void StairsPiece_BesideAThickWall_IsShiftedOffIt_AtFullWidth(EnDir direction)
    {
      // Arrange: A Straight staircase along the row or column at 0, with a 0.5 m wall on its min side (plane 0 across
      // the climb) along its whole length and height.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var across = direction == EnDir.N ? EnDimension.X : EnDimension.Y;
      AddWall(editor, 0.5f, new LilFaceRect(across, 0, 0, 0, 5, 4));
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(direction), direction));

      // Act: Realize.
      Realize(editor);

      // Assert: Full width; the middle moved off the wall by half its thickness, so the side against the wall starts
      // at its surface.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      var expected = direction == EnDir.N ? new Vector3(0.75f, 0, FloorTop) : new Vector3(0, 0.75f, FloorTop);
      Assert.True(Near(piece.Position, expected), $"{direction}: pivot {piece.Position}.");
      Assert.True(Near(piece.Scale, new Vector3(1, 5, Storey)), $"{direction}: scale {piece.Scale}.");
    }

    [Theory]
    [InlineData(EnDir.N)]
    [InlineData(EnDir.S)]
    [InlineData(EnDir.E)]
    [InlineData(EnDir.W)]
    public void StairsPiece_WithAnOuterBox_HasItsWidthAndMiddle(EnDir direction)
    {
      // Arrange: Stairs drawn from 0.2 to 0.9 m across their direction.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var northSouth = direction is EnDir.N or EnDir.S;
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(direction), direction) with
      {
        OuterMin = northSouth ? new Vector3(0.2f, 0f, 0f) : new Vector3(0f, 0.2f, 0f),
        OuterMax = northSouth ? new Vector3(0.9f, 5f, 4f) : new Vector3(5f, 0.9f, 4f),
      });

      // Act: Realize.
      Realize(editor);

      // Assert: 0.7 m wide, its pivot in the middle of that width at the near end.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      var near = direction is EnDir.N or EnDir.E ? 0f : 5f;
      Assert.True(Near(piece.Position, northSouth ? new Vector3(0.55f, near, FloorTop) : new Vector3(near, 0.55f, FloorTop)),
        $"{direction}: pivot {piece.Position}.");
      Assert.True(Near(piece.Scale, new Vector3(0.7f, 5, Storey)), $"{direction}: scale {piece.Scale}.");
    }

    [Fact]
    public void StairsShiftedOffAThickWall_IntoACrateBeside_AreRefused_EitherOrder()
    {
      // Arrange: A Straight staircase heading N in column x = 0, a 0.5 m wall on plane X = 0 along it (the stairs are
      // drawn 0.25 m off it, to x 0.25..1.25), and a 0.5 × 0.5 m crate on the floor of the next column (x 1.05..1.55).
      // One storey with the stairs first, one with the crate first.
      var stairsSpec = TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(EnDir.N), EnDir.N);
      var (stairsFirst, crateSpec) = ThickWallStorey();
      var (crateFirst, _) = ThickWallStorey();
      var stairs = stairsFirst.AddFeature(stairsSpec);
      crateFirst.AddEntity(crateSpec);

      // Act: The other one.
      var crateIssues = stairsFirst.FindEntityConflicts(crateSpec!);
      var stairsError = Assert.Throws<InvalidOperationException>(() => crateFirst.AddFeature(stairsSpec));

      // Assert: The crate would be drawn into by the shifted steps: refused either way, so nothing clips it.
      var issue = Assert.Single(crateIssues);
      Assert.True(issue.Code == EnIssueCode.MapEntityHitsFeature && issue.Subjects[^1] == LilIssueSubject.Feature(stairs),
        $"Crate: {issue.Code}: {issue.Message}");
      Assert.True(stairsError.Message.Contains("live entity 1", StringComparison.Ordinal), $"Stairs: {stairsError.Message}");
    }

    /// <summary>The storey with the 0.5 m wall on plane X = 0 and the crate type; the crate's spec.</summary>
    private static (LevelMapEditor Editor, LilEntitySpec Crate) ThickWallStorey()
    {
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4));
      var crateType = AddType(editor, "crate", new Vector3(-0.25f, -0.25f, 0), new Vector3(0.25f, 0.25f, 0.8f), EnOccupancy.Body);
      return (editor, new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = crateType, SpaceId = TestMaps.Stairs.Space, Position = new Vector3(1.3f, 2.5f, 0),
        Anchor = new LilPoint(1, 2, 0), Mount = EnMount.Floor, Rotation = Quaternion.Identity,
      });
    }

    [Fact]
    public void StairsPiece_BetweenTwoWalls_StaysCenteredAndClipsBoth()
    {
      // Arrange: A Straight staircase heading N in column x = 0, 0.8 m wide inside, between 0.15 m walls on planes X = 0
      // and X = 1.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.15f, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4));
      AddWall(editor, 0.15f, new LilFaceRect(EnDimension.X, 1, 0, 0, 5, 4));
      var box = StraightBox(EnDir.N);
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, box, EnDir.N) with
      {
        InnerMin = new Vector3(0.1f, 0f, 0f), InnerMax = new Vector3(0.9f, box.Size.Y, box.Size.Z),
      });

      // Act: Realize.
      Realize(editor);

      // Assert: Full width, centered in its column: no room to move, so it clips 0.075 m into each wall.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      Assert.True(Near(piece.Scale, new Vector3(1, 5, Storey)), $"Scale {piece.Scale}.");
      Assert.True(Near(piece.Position, new Vector3(0.5f, 0, FloorTop)), $"Pivot {piece.Position}.");
    }

    [Fact]
    public void Stairs_AfterASideWallIsAdded_AreRedoneLikeAFullRealization()
    {
      // Arrange: A realized Straight staircase heading N, free-standing.
      var (editor, id) = StairsMap(EnDir.N);
      var map = editor.Map;

      // Act: Put a 0.5 m wall on plane X = 1 along it, then realize.
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 1, 0, 0, 5, 4));
      Realize(editor);

      // Assert: The piece moved off the wall toward −X, as in a full realization.
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      Assert.True(MathF.Abs(piece.Position.X - 0.25f) <= Tolerance, $"Pivot {piece.Position}.");
      AssertLikeFull(map);
    }

    [Fact]
    public void Stairs_AfterAFramedWindowIsAddedToTheFarWall_InTheNextChunk_AreRedoneLikeAFullRealization()
    {
      // Arrange: A Straight staircase heading N in column X = -2, 0.8 m wide inside; a 0.5 m wall on its plane X = -2 and
      // a 0.8 m one across the free cell beside it, on plane X = 0, whose faces belong to the next chunk. Realized.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var map = editor.Map;
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, -2, 0, 0, 5, 4));
      AddWall(editor, 0.8f, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4));
      var box = new LilBox(new LilPoint(-2, 0, 0), new LilPoint(1, 5, 4));
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, box, EnDir.N) with
      {
        InnerMin = new Vector3(0.1f, 0f, 0f), InnerMax = new Vector3(0.9f, box.Size.Y, box.Size.Z),
      });
      Realize(editor);
      var before = PieceOf(map, EnPieceSource.Feature, id).Position.X;
      Assert.True(MathF.Abs(before - -1.25f) <= Tolerance, $"Stairs piece X {before} before.");

      // Act: Add a window whose frame stands 0.45 m out of the far wall, realize.
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 0, 2, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
        FrameProtrusion = 0.45f,
      });
      Realize(editor);

      // Assert: The staircase is centered between the near wall and the frame, as in a full realization.
      var after = PieceOf(map, EnPieceSource.Feature, id).Position.X;
      Assert.True(MathF.Abs(after - -1.3f) <= Tolerance, $"Stairs piece X {after} after.");
      AssertLikeFull(map);
    }

    [Fact]
    public void StairsPiece_BesideAWallThatDoesNotBlock_IsUnchanged()
    {
      // Arrange: A Straight staircase heading N with a 0.5 m railing that does not block movement on plane X = 0.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var railing = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "railing", Kind = EnBoundaryKind.Railing, Thickness = 0.5f });
      editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4), new LilFace(railing, 0, 0, 0));
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(EnDir.N), EnDir.N));

      // Act: Realize.
      Realize(editor);

      // Assert: Full width, centered in the column.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      Assert.True(Near(piece.Position, new Vector3(0.5f, 0, FloorTop)) && Near(piece.Scale, new Vector3(1, 5, Storey)),
        $"Pivot {piece.Position}, scale {piece.Scale}.");
    }

    [Fact]
    public void StairsWithoutArrivalFloor_GetNoPiece()
    {
      // Arrange: A Straight staircase heading N whose arrival floor (0, 5, 3) is removed.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(EnDir.N), EnDir.N));
      editor.SetFace(TestMaps.Stairs.Space, new LilFaceRef(new LilPoint(0, 5, Storey), EnDimension.Z), default);

      // Act: Realize.
      Realize(editor);

      // Assert: No feature piece.
      Assert.False(editor.Map.Pieces.Any(piece => piece.Source.Kind == EnPieceSource.Feature && piece.Source.Id == id), "Stairs without a rise got a piece.");
    }

    [Fact]
    public void Stairs_AfterArrivalSlabChangesInAnotherChunk_AreRedoneLikeAFullRealization()
    {
      // Arrange: A realized Straight staircase heading S from row Y = 4 down to row 0; it arrives in row Y = −1, chunk
      // (0, −1, 0), which the box does not touch.
      var (editor, id) = StairsMap(EnDir.S);
      var map = editor.Map;
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "slab.thick", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.45f,
      });

      // Act: Thicken the arrival slab, then realize.
      editor.SetFace(TestMaps.Stairs.Space, new LilFaceRef(new LilPoint(0, -1, Storey), EnDimension.Z), new LilFace(thick, 0, 0, 0));
      Realize(editor);

      // Assert: The rise grew by the extra half thickness, as in a full realization.
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      Assert.True(MathF.Abs(piece.Scale.Z - (Storey + 0.45f / 2 - FloorTop)) <= Tolerance, $"Rise {piece.Scale.Z}.");
      AssertLikeFull(map);
    }

    [Fact]
    public void Stairs_AfterLowerSlabChanges_AreRedoneLikeAFullRealization()
    {
      // Arrange: A realized Straight staircase heading N; its lower floor is the slab face under (0, 0, 0).
      var (editor, id) = StairsMap(EnDir.N);
      var map = editor.Map;
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "slab.thick", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.45f,
      });

      // Act: Thicken the lower slab, then realize.
      editor.SetFace(TestMaps.Stairs.Space, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.Z), new LilFace(thick, 0, 0, 0));
      Realize(editor);

      // Assert: The pivot rose and the rise shrank, as in a full realization.
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      Assert.True(MathF.Abs(piece.Position.Z - 0.45f / 2) <= Tolerance && MathF.Abs(piece.Scale.Z - (Storey + FloorTop - 0.45f / 2)) <= Tolerance,
        $"Pivot {piece.Position}, rise {piece.Scale.Z}.");
      AssertLikeFull(map);
    }

    [Fact]
    public void LadderPiece_StandsOnItsWallFace_FacesAwayFromIt_ReachesTheFloorAbove()
    {
      // Arrange: A wall on plane X = 0 over cell column (0, 0, 0..2) and a ladder in that column mounted on it.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall", Kind = EnBoundaryKind.Wall, Thickness = LadderWallThickness,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      });
      editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 1, Storey), new LilFace(wall, 0, 0, 0));
      var id = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, Storey)),
        Mount = EnMount.XMinus,
      });

      // Act: Realize.
      Realize(editor);
      var map = editor.Map;

      // Assert: Ladder key; pivot on the wall's room-side surface at the column's middle and the floor's top; +Y away
      // from the wall (+X); scale (1, 1, floor to the floor above).
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      Assert.True(map.Strings[piece.AssetKey] == DebugKeys.Ladder, $"Key {map.Strings[piece.AssetKey]}.");
      Assert.True(Near(piece.Position, new Vector3(LadderWallThickness / 2, 0.5f, FloorTop)), $"Pivot {piece.Position}.");
      Assert.True(Near(Vector3.Transform(Vector3.UnitY, piece.Rotation), Vector3.UnitX), $"+Y turned to {Vector3.Transform(Vector3.UnitY, piece.Rotation)}.");
      Assert.True(Near(piece.Scale, new Vector3(1, 1, Storey)), $"Scale {piece.Scale}.");
    }

    [Theory]
    [InlineData(EnMount.XMinus, 0.25f, 0.4f)]
    [InlineData(EnMount.XPlus, 0.75f, 0.4f)]
    [InlineData(EnMount.YMinus, 0.4f, 0.25f)]
    [InlineData(EnMount.YPlus, 0.4f, 0.75f)]
    public void LadderPiece_WithAnOuterBox_HasItsWidthAndDepth_OnItsWallsSurface(EnMount mount, float x, float y)
    {
      // Arrange: A 0.5 m wall on one side of column (0, 0) and a ladder on it, 0.15 m deep, 0.2..0.6 m along the wall.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var axis = mount is EnMount.XMinus or EnMount.XPlus ? EnDimension.X : EnDimension.Y;
      var plus = mount is EnMount.XPlus or EnMount.YPlus;
      AddWall(editor, 0.5f, new LilFaceRect(axis, plus ? 1 : 0, 0, 0, 1, Storey));
      var (near, far) = plus ? (0.85f, 1f) : (0f, 0.15f);
      var id = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, Storey)), Mount = mount,
        OuterMin = axis == EnDimension.X ? new Vector3(near, 0.2f, 0f) : new Vector3(0.2f, near, 0f),
        OuterMax = axis == EnDimension.X ? new Vector3(far, 0.6f, Storey) : new Vector3(0.6f, far, Storey),
      });

      // Act: Realize.
      Realize(editor);

      // Assert: Pivot on the surface at the middle of its width; scale (width, depth, height).
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      Assert.True(Near(piece.Position, new Vector3(x, y, FloorTop)), $"{mount}: pivot {piece.Position}.");
      Assert.True(Near(piece.Scale, new Vector3(0.4f, 0.15f, Storey)), $"{mount}: scale {piece.Scale}.");
      var away = (plus ? -1 : 1) * Unit(axis);
      Assert.True(Near(FacingOf(piece), away), $"{mount}: +Y turned to {FacingOf(piece)}, expected {away}, away from the wall.");
    }

    [Fact]
    public void LadderPiece_FreeStanding_PivotsAtItsMinimumYSide()
    {
      // Arrange: A free-standing ladder in column (0, 0), drawn 0.2..0.6 on X and 0.5..0.65 on Y.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var id = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, Storey)),
        OuterMin = new Vector3(0.2f, 0.5f, 0f), OuterMax = new Vector3(0.6f, 0.65f, Storey),
      });

      // Act: Realize.
      Realize(editor);

      // Assert: Unturned, so local +Y reaches from the pivot through its depth.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      Assert.True(Near(piece.Position, new Vector3(0.4f, 0.5f, FloorTop)), $"Pivot {piece.Position}.");
      Assert.True(Near(piece.Scale, new Vector3(0.4f, 0.15f, Storey)) && piece.Rotation.IsIdentity, $"Scale {piece.Scale}, rotation {piece.Rotation}.");
    }

    [Fact]
    public void HoleInASlab_GetsNoPiece_AndItsFaceNone()
    {
      // Arrange: A hole in the upper slab over cell (4, 4).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var rect = new LilFaceRect(EnDimension.Z, Storey, 4, 4, 1, 1);
      var hole = editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = TestMaps.Stairs.Space, Rect = rect, Kind = EnOpeningKind.Hole, PassableFrom = EnOpeningPass.Both,
      });

      // Act: Realize.
      Realize(editor);
      var map = editor.Map;

      // Assert: No opening piece, and no face piece covers the hole's face; the slab around it still has pieces.
      Assert.False(map.Pieces.Any(piece => piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id == hole), "The hole got a piece.");
      var faces = map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces && !IsRimStrip(map, piece)).ToList();
      Assert.False(faces.Any(piece => piece.Source.Rect!.Value == rect), "The hole's face got a piece.");
      Assert.True(faces.Count == 2 * TestMaps.Stairs.HallSize * TestMaps.Stairs.HallSize - 1, $"{faces.Count} face pieces.");
    }

    [Fact]
    public void PlaceholderMapsWithClimbs_StepByStep_EqualFullRealization()
    {
      var climbs = 0;
      foreach (var seed in Enumerable.Range(0, 30))
      {
        // Arrange/Act: A placeholder map, realized after every step of its generator.
        var world = MapRunHelpers.NewWorld();
        var generator = NewGenerator(seed, world);
        while (!generator.IsComplete())
        {
          Assert.True(generator.ExecuteStep().Outcome == Internal.Generator.EnGenerationOutcome.Success, $"Seed {seed}: a step failed.");
          generator.Realize();
        }
        if (world.Map.Features.Count == 0) continue;
        climbs++;

        // Assert: Every climb has its piece, and the pieces equal a full realization.
        foreach (var feature in world.Map.Features)
          PieceOf(world.Map, EnPieceSource.Feature, feature.Id);
        AssertLikeFull(world.Map);
      }

      // Assert: The seeds had climbs at all.
      Assert.True(climbs > 0, "No seed had a climb.");
    }
  }

  /// <summary>Which asset stands for a feature.</summary>
  public sealed class AssetTests
  {
    /// <summary>Storey height, cells.</summary>
    private const int Storey = TestMaps.Stairs.DefaultHeight;

    /// <summary>Length of the staircase, cells.</summary>
    private const int Length = 5;

    /// <summary>Keys of the other theme's assets.</summary>
    private const string OtherStairs = "test.stairs", OtherLadder = "test.ladder";

    /// <summary>A catalog whose <see cref="TestCatalogs.Realizer.Other"/> theme has a staircase and a ladder of its own.</summary>
    private static TestCatalogs.Realizer Catalog()
    {
      var catalog = new TestCatalogs.Realizer();
      catalog.Assets[OtherStairs] = catalog.Assets[DebugKeys.Stairs(EnFeatureShape.Straight)];
      catalog.Assets[OtherLadder] = catalog.Assets[DebugKeys.Ladder];
      catalog.OtherDefaults = catalog.OtherDefaults with
      {
        Features = new ThmFeatureDefaults
        {
          ByShape = new Dictionary<EnFeatureShape, string> { [EnFeatureShape.Straight] = OtherStairs },
          ByKind = new Dictionary<EnFeatureKind, string> { [EnFeatureKind.Ladder] = OtherLadder },
        },
      };
      return catalog;
    }

    /// <summary>
    /// The stairs map in <see cref="TestCatalogs.Realizer.Main"/>, but one cell of <see cref="TestCatalogs.Realizer.Other"/>, with a
    /// feature; its piece's key.
    /// </summary>
    private static string KeyWith(TestCatalogs.Realizer catalog, LilPoint otherCell, LilFeatureSpec feature)
    {
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var other = editor.AddArea(new LilAreaSpec { SpaceId = TestMaps.Stairs.Space, Theme = TestCatalogs.Realizer.Other });
      editor.FillOwners(TestMaps.Stairs.Space, new LilBox(otherCell, new LilPoint(1, 1, 1)), other);
      var id = editor.AddFeature(feature);
      Realize(editor, catalog.Create());
      return KeyOf(editor.Map, PieceOf(editor.Map, EnPieceSource.Feature, id));
    }

    /// <summary>A straight staircase from the origin's corner in a direction.</summary>
    private static LilFeatureSpec Stairs(EnDir direction) => TestMaps.Stairs.Spec(EnFeatureShape.Straight,
      new LilBox(new LilPoint(0, 0, 0), direction is EnDir.N or EnDir.S ? new LilPoint(1, Length, Storey + 1) : new LilPoint(Length, 1, Storey + 1)), direction);

    [Theory]
    [InlineData(EnDir.N, 0, 0)]
    [InlineData(EnDir.S, 0, Length - 1)]
    [InlineData(EnDir.E, 0, 0)]
    [InlineData(EnDir.W, Length - 1, 0)]
    public void Stairs_AreThoseOfTheAreaWhereOneStepsOn(EnDir direction, int x, int y)
    {
      // Act: The other theme owns the cell at the near end, or the one at the far end.
      var atFoot = KeyWith(Catalog(), new LilPoint(x, y, 0), Stairs(direction));
      var atTop = KeyWith(Catalog(), new LilPoint(Stairs(direction).Box.Size.X - 1 - x, Stairs(direction).Box.Size.Y - 1 - y, Storey), Stairs(direction));

      // Assert: Only the near end counts.
      Assert.Equal((OtherStairs, DebugKeys.Stairs(EnFeatureShape.Straight)), (atFoot, atTop));
    }

    [Fact]
    public void Ladder_IsTheKindsDefaultOfTheAreaAtItsFoot()
    {
      // Arrange: A free-standing ladder.
      var ladder = new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(3, 3, 0), new LilPoint(1, 1, Storey)),
      };

      // Act/Assert: The other theme owns its lowest cell, or the one above.
      Assert.Equal(OtherLadder, KeyWith(Catalog(), new LilPoint(3, 3, 0), ladder));
      Assert.Equal(DebugKeys.Ladder, KeyWith(Catalog(), new LilPoint(3, 3, 1), ladder));
    }

    [Fact]
    public void Feature_WithoutAFittingDefault_IsMissing()
    {
      // Arrange: Defaults that don't fit: none at all, one for another shape, one of another kind, one the catalog lacks, and one that
      // can't be stretched to the length of these stairs.
      var stairs = Stairs(EnDir.N);
      var foot = new LilPoint(0, 0, 0);
      string KeyOfDefault(string key, Func<ThmAsset, ThmAsset>? change = null)
      {
        var catalog = Catalog();
        if (change is not null) catalog.Change(key, change);
        catalog.OtherDefaults = catalog.OtherDefaults with
        {
          Features = new ThmFeatureDefaults { ByShape = new Dictionary<EnFeatureShape, string> { [EnFeatureShape.Straight] = key } },
        };
        return KeyWith(catalog, foot, stairs);
      }
      var none = Catalog();
      none.OtherDefaults = none.OtherDefaults with { Features = null };

      // Act/Assert: A stand-in each.
      Assert.Equal(DebugKeys.Missing, KeyWith(none, foot, stairs));
      Assert.Equal(DebugKeys.Missing, KeyOfDefault(DebugKeys.Stairs(EnFeatureShape.Spiral)));
      Assert.Equal(DebugKeys.Missing, KeyOfDefault(DebugKeys.Ladder));
      Assert.Equal(DebugKeys.Missing, KeyOfDefault("no.such.asset"));
      Assert.Equal(DebugKeys.Missing, KeyOfDefault(OtherStairs, asset => asset with { Stretch = EnThmAxes.X | EnThmAxes.Z }));

      // Act/Assert: A rigid one of the right length is used.
      Assert.Equal(OtherStairs, KeyOfDefault(OtherStairs, asset => asset with
      {
        Stretch = EnThmAxes.X | EnThmAxes.Z, BoxMin = new Vector3(-0.5f, 0, 0), BoxMax = new Vector3(0.5f, Length, 1),
      }));
    }

    [Theory]
    [InlineData(EnDir.N)]
    [InlineData(EnDir.E)]
    [InlineData(EnDir.S)]
    [InlineData(EnDir.W)]
    public void Model_OfAnySizeWithItsPivotAnywhere_FillsTheSameSpace(EnDir direction)
    {
      // Arrange: Stairs in the debug model, whose box is 1 m on every axis, and in one of another size with its pivot outside its box.
      var catalog = new TestCatalogs.Realizer();
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var id = editor.AddFeature(Stairs(direction));
      Realize(editor, catalog.Create());
      var own = PieceOf(editor.Map, EnPieceSource.Feature, id);
      var (min, max) = (new Vector3(-1.5f, 0.25f, -0.5f), new Vector3(-0.5f, 2.25f, 3.5f));
      var key = DebugKeys.Stairs(EnFeatureShape.Straight);
      catalog.Change(key, asset => asset with { BoxMin = min, BoxMax = max });

      // Act: Realize the same map with the other model.
      var piece = PieceOf(FullyRealized(editor.Map, catalog.Create()), EnPieceSource.Feature, id);

      // Assert: The corners of its box are where those of the debug model's are.
      Assert.Equal(key, KeyOf(editor.Map, piece));
      foreach (var share in new[] { Vector3.Zero, Vector3.One, Vector3.UnitX })
      {
        var expected = PlaceOf(own, new Vector3(-0.5f, 0f, 0f) + share);
        var actual = PlaceOf(piece, min + share * (max - min));
        Assert.True(Near(actual, expected), $"{direction}, corner {share}: {actual}, expected {expected}.");
      }

      static Vector3 PlaceOf(LilPiece piece, Vector3 point) => piece.Position + Vector3.Transform(point * piece.Scale, piece.Rotation);
    }

    [Fact]
    public void StandIn_FillsTheSpaceOfTheStairs()
    {
      // Arrange: Stairs in a theme without any.
      var catalog = new TestCatalogs.Realizer();
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var id = editor.AddFeature(Stairs(EnDir.N));
      Realize(editor, catalog.Create());
      var real = PieceOf(editor.Map, EnPieceSource.Feature, id);
      catalog.Defaults = catalog.Defaults with { Features = null };

      // Act: Realize the same map with that catalog.
      var missing = PieceOf(FullyRealized(editor.Map, catalog.Create()), EnPieceSource.Feature, id);

      // Assert: Same place and size; the debug stairs' box is 1 m on every axis.
      Assert.Equal((DebugKeys.Missing, real.Position, real.Rotation, real.Scale), (KeyOf(editor.Map, missing), missing.Position, missing.Rotation, missing.Scale));
    }
  }
}
