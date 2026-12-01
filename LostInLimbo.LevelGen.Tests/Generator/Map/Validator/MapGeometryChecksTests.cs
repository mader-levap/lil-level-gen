using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Tests the geometry checks of map validation stage 3 (<see cref="MapGeometryChecks"/>) through
/// <see cref="MapValidator"/>: a sound editor-built map passes; each check, broken once, reports its code.
/// </summary>
public sealed class MapGeometryChecksTests
{
  #region Helpers

  /// <summary>Boundary type indices of <see cref="CreateValidMap"/>.</summary>
  private const ushort Wall = 1, Slab = 2;

  /// <summary>The doorway rect in the house's east wall (plane X = 4, Y 1, Z 0..1).</summary>
  private static readonly LilFaceRect DoorRect = new(EnDimension.X, 4, 1, 0, 1, 2);

  /// <summary>
  /// A valid map built through the editor. Space 1: area House owning (0..3, 0..3, 0..1); a solid pillar at
  /// (0, 0, 0..1) with finish 1; an east wall on plane X = 4 (finish 1 inside); a slab on plane Z = 1;
  /// a free-standing ladder at (3, 3, 0..1); a doorway in the wall holding a portal to space 2, where area
  /// Annex owns (0..1, 0..1, 0..1); a prop at (1, 1, 0) with a piece.
  /// </summary>
  private static LilMap CreateValidMap()
  {
    var editor = new LevelMapEditor(new LilMap(), 1);
    editor.AddSpace();
    editor.AddSpace();
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.2f });
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.2f });
    editor.AddFinish("plaster");
    var house = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    var annex = editor.AddArea(new LilAreaSpec { SpaceId = 2 });
    editor.FillOwners(1, Box(0, 0, 0, 3, 3, 1), house);
    editor.FillOwners(2, Box(0, 0, 0, 1, 1, 1), annex);
    editor.FillCells(1, Box(0, 0, 0, 0, 0, 1), LilCell.Solid(1));
    editor.FillFaces(1, new LilFaceRect(EnDimension.X, 4, 0, 0, 4, 2), new LilFace(Wall, 1, 0, 0));
    editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 1, 1, 0, 3, 4), new LilFace(Slab, 0, 0, 0));
    editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 1, 0, 1, 1, 3), new LilFace(Slab, 0, 0, 0));
    editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(3, 3, 0, 3, 3, 1) });
    editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway });
    editor.AddPortal(new LilPortalSpec
    {
      From = new LilPortalEnd(1, DoorRect, EnFaceSide.A),
      To = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, 1, 0, 0, 1, 2), EnFaceSide.B),
    });
    var prop = editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Key = "prop.chair", SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0.5f) });
    editor.Map.Pieces.Add(new LilPiece { AssetKey = editor.Intern("mesh.chair"), SpaceId = 1, Position = new Vector3(1.5f, 1.5f, 0.5f), Source = new LilPieceSource(EnPieceSource.Entity, null, null, prop) });
    return editor.Map;
  }

  /// <summary>Box from min and max corner (both inclusive).</summary>
  private static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) =>
    new(new LilPoint(x0, y0, z0), new LilPoint(x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1));

  /// <summary>Validates with the default options (cap 20).</summary>
  private static LilResult Validate(LilMap map) => new MapValidator(map, CnfValidMapOpt.Default).Validate();

  /// <summary>Asserts the result failed with exactly one issue, of the given code and subjects.</summary>
  private static void AssertSingleIssue(LilResult result, EnIssueCode code, params LilIssueSubject[] subjects)
  {
    Assert.False(result.Success);
    var issue = Assert.Single(result.Issues);
    Assert.Equal(code, issue.Code);
    Assert.Equal(subjects, issue.Subjects);
  }

  /// <summary>Asserts every issue has the given code, and there is at least one.</summary>
  private static void AssertOnlyCode(LilResult result, EnIssueCode code, int count)
  {
    Assert.Equal(count, result.Issues.Count);
    Assert.All(result.Issues, issue => Assert.Equal(code, issue.Code));
  }

  #endregion

  /// <summary>The valid map and general behaviour.</summary>
  public sealed class GeneralTests
  {
    [Fact]
    public void Validate_SoundEditorBuiltMap_HasNoIssues()
    {
      // Act: Validate the base valid map.
      var result = Validate(CreateValidMap());

      // Assert: No issues.
      Assert.Empty(result.Issues);
      Assert.True(result.Success);
    }

    [Fact]
    public void Validate_ManyNonCanonicalCells_CapsAtMaxIssuesPerCodePlusSummary()
    {
      // Arrange: 25 empty cells carrying a material.
      var map = CreateValidMap();
      for (var x = 0; x < 25; x++) map.Spaces[0].WriteCell(new LilPoint(x, 10, 0), new LilCell(EnCellFill.Empty, EnCellShape.Full, 1, 0));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: 20 issues and one summary without subjects.
      AssertOnlyCode(result, EnIssueCode.MapCellNotCanonical, CnfValidMapOpt.DefaultMaxIssuesPerCode + 1);
      Assert.Empty(result.Issues[^1].Subjects);
    }

    [Fact]
    public void Validate_BrokenMap_IsDeterministic()
    {
      // Arrange: A map broken in several ways.
      var map = CreateValidMap();
      map.Strings.Add("plaster");
      map.BoundaryTypes[1].Thickness = 2f;
      map.Entities[0].Rotation = new Quaternion(0, 0, 0, 3);
      for (var x = 0; x < 30; x++) map.Spaces[0].WriteCell(new LilPoint(x, -5, 2), new LilCell(EnCellFill.Feature, EnCellShape.Full, 0, 0));

      // Act: Validate twice.
      var first = Validate(map);
      var second = Validate(map);

      // Assert: The same issues in the same order.
      Assert.Equal(first.Issues.Select(issue => (issue.Code, issue.Message)), second.Issues.Select(issue => (issue.Code, issue.Message)));
    }

    [Fact]
    public void Validate_WhenCancelled_ThrowsOperationCanceledException()
    {
      // Arrange: A cancelled token.
      using var source = new CancellationTokenSource();
      source.Cancel();

      // Act/Assert: Throws.
      Assert.Throws<OperationCanceledException>(() => new MapValidator(CreateValidMap(), CnfValidMapOpt.Default).Validate(source.Token));
    }

    [Fact]
    public void Validate_ReferenceError_SkipsGeometryChecks()
    {
      // Arrange: A non-canonical cell and a bad entity space.
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(9, 9, 0), new LilCell(EnCellFill.Empty, EnCellShape.Full, 1, 0));
      map.Entities[0].SpaceId = 9;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Only the reference issue.
      AssertSingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Entity(1));
    }
  }

  /// <summary>Strings and table entries.</summary>
  public sealed class TableTests
  {
    [Fact]
    public void StringZeroNotEmpty_IsReported()
    {
      // Arrange: String 0 set.
      var map = CreateValidMap();
      map.Strings[0] = "x";

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapStringZeroNotEmpty, LilIssueSubject.String(0));
    }

    [Fact]
    public void StringDuplicate_NamesBothIndices()
    {
      // Arrange: A repeated string.
      var map = CreateValidMap();
      var earlier = map.Strings.IndexOf("plaster");
      map.Strings.Add("plaster");

      // Act/Assert: Reported with both.
      AssertSingleIssue(Validate(map), EnIssueCode.MapStringDuplicate, LilIssueSubject.String(earlier), LilIssueSubject.String(map.Strings.Count - 1));
    }

    [Fact]
    public void TableKeyInvalid_OnEntryZeroAndOtherEntry_IsReported()
    {
      // Arrange: Boundary type 0 with a key; finish 1 without.
      var map = CreateValidMap();
      map.BoundaryTypes[0].Key = map.Finishes[1].Key;
      map.Finishes[1].Key = 0;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both reported.
      AssertOnlyCode(result, EnIssueCode.MapTableKeyInvalid, 2);
      Assert.Equal([LilIssueSubject.BoundaryType(0)], result.Issues[0].Subjects);
      Assert.Equal([LilIssueSubject.Finish(1)], result.Issues[1].Subjects);
    }

    [Fact]
    public void TableKeyDuplicate_IsReported()
    {
      // Arrange: Boundary type 2 takes the key of type 1.
      var map = CreateValidMap();
      map.BoundaryTypes[Slab].Key = map.BoundaryTypes[Wall].Key;

      // Act/Assert: Reported with both.
      AssertSingleIssue(Validate(map), EnIssueCode.MapTableKeyDuplicate, LilIssueSubject.BoundaryType(Wall), LilIssueSubject.BoundaryType(Slab));
    }

    [Theory]
    [InlineData(0, EnBoundaryKind.Wall)]
    [InlineData(1, EnBoundaryKind.None)]
    [InlineData(1, (EnBoundaryKind)77)]
    public void BoundaryTypeKindInvalid_IsReported(int index, EnBoundaryKind kind)
    {
      // Arrange: The kind.
      var map = CreateValidMap();
      map.BoundaryTypes[index].Kind = kind;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported first (a None kind also makes later face checks moot here: none run on kinds).
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapBoundaryTypeKindInvalid && issue.Subjects.SequenceEqual([LilIssueSubject.BoundaryType(index)]));
      Assert.False(result.Success);
    }

    [Theory]
    [InlineData(0, EnBoundaryFlags.BlocksSight)]
    [InlineData(1, (EnBoundaryFlags)0x80)]
    public void BoundaryTypeFlagsInvalid_IsReported(int index, EnBoundaryFlags flags)
    {
      // Arrange: The flags.
      var map = CreateValidMap();
      map.BoundaryTypes[index].Flags = flags;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapBoundaryTypeFlagsInvalid, LilIssueSubject.BoundaryType(index));
    }

    [Theory]
    [InlineData(1, 0f)]
    [InlineData(1, 1f)]
    [InlineData(1, -0.1f)]
    [InlineData(1, float.NaN)]
    [InlineData(1, float.PositiveInfinity)]
    [InlineData(0, 0.1f)]
    [InlineData(0, float.NaN)]
    public void BoundaryTypeThicknessInvalid_IsReported(int index, float thickness)
    {
      // Arrange: The thickness.
      var map = CreateValidMap();
      map.BoundaryTypes[index].Thickness = thickness;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapBoundaryTypeThicknessInvalid, LilIssueSubject.BoundaryType(index));
    }
  }

  /// <summary>Floats, rotations and coordinate limits.</summary>
  public sealed class ValueTests
  {
    [Fact]
    public void FloatNotFinite_InPositionsRotationsScalesAndInsets_IsReported()
    {
      // Arrange: NaN entity position, infinite entity rotation, infinite piece scale, NaN inset.
      var map = CreateValidMap();
      map.Entities[0].Position = new Vector3(float.NaN, 1.5f, 0.5f);
      map.Entities[0].Rotation = new Quaternion(0, 0, float.PositiveInfinity, 1);
      map.Pieces[0].Scale = new Vector3(1, float.NegativeInfinity, 1);
      map.Openings[0].Inset = new LilInset(float.NaN, 0, 0, 0);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Four issues, no follow-up rotation length or limit issue.
      AssertOnlyCode(result, EnIssueCode.MapFloatNotFinite, 4);
      Assert.Equal(
        [LilIssueSubject.Entity(1), LilIssueSubject.Entity(1), LilIssueSubject.Piece(0), LilIssueSubject.Opening(1)],
        result.Issues.Select(issue => issue.Subjects[0]));
    }

    [Fact]
    public void RotationNotUnit_IsReported()
    {
      // Arrange: A doubled entity rotation and an all-zero piece rotation.
      var map = CreateValidMap();
      map.Entities[0].Rotation = new Quaternion(0, 0, 0, 2);
      map.Pieces[0].Rotation = default;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both reported.
      AssertOnlyCode(result, EnIssueCode.MapRotationNotUnit, 2);
    }

    [Fact]
    public void RotationWithinEpsilon_IsAccepted()
    {
      // Arrange: A rotation just off unit length.
      var map = CreateValidMap();
      map.Entities[0].Rotation = new Quaternion(0, 0, 0, 1 + MapTolerances.RotationEpsilon / 2);

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void PositionOutOfLimits_IsReported()
    {
      // Arrange: Entity and piece beyond the limits.
      var map = CreateValidMap();
      map.Entities[0].Position = new Vector3(CoordinateLimits.MaxCoordinate + 1, 0, 0);
      map.Pieces[0].Position = new Vector3(0, 0, -CoordinateLimits.MaxCoordinate - 1);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both reported.
      AssertOnlyCode(result, EnIssueCode.MapPositionOutOfLimits, 2);
    }

    [Fact]
    public void GeometryOutOfLimits_IsReportedForEveryKindOfShape()
    {
      // Arrange: An empty feature box, an opening rect past the limits, a bad passage region, a bad portal
      // rect, an anchor past the limits, an empty piece source box.
      var map = CreateValidMap();
      var beyond = CoordinateLimits.MaxCoordinate + 1;
      map.Features[0].Box = new LilBox(new LilPoint(3, 3, 0), default);
      map.Openings[0].Rect = DoorRect with { Plane = beyond };
      map.Passages.Add(new LilPassage { Id = 1, AreaA = 1, AreaB = 2, Kind = EnPassageKind.Portal, Region = new LilFaceRect(EnDimension.X, 0, 0, 0, 0, 1) });
      map.Portals[0].To = map.Portals[0].To with { Rect = new LilFaceRect((EnDimension)4, 1, 0, 0, 1, 2) };
      map.Entities[0].Anchor = new LilPoint(beyond, 0, 0);
      map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Cells, new LilBox(default, default), null, 0);

      // Act: Validate.
      var result = Validate(map);

      // Assert: One issue per shape.
      Assert.Equal(
        [LilIssueSubject.Feature(1), LilIssueSubject.Opening(1), LilIssueSubject.Passage(1), LilIssueSubject.Portal(1), LilIssueSubject.Entity(1), LilIssueSubject.Piece(0)],
        result.Issues.Where(issue => issue.Code == EnIssueCode.MapGeometryOutOfLimits).Select(issue => issue.Subjects[0]));
    }

    [Fact]
    public void RemovedObjects_AreNotChecked()
    {
      // Arrange: A removed entity with a NaN position and a non-unit rotation.
      var map = CreateValidMap();
      map.Entities.Add(new LilEntity { Id = 2, Removed = true, SpaceId = 1, Key = 1, Position = new Vector3(float.NaN), Rotation = default });

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }
  }

  /// <summary>Canonical cells.</summary>
  public sealed class CellTests
  {
    [Theory]
    [InlineData(EnCellFill.Empty, EnCellShape.Full, 1, 0)]
    [InlineData(EnCellFill.Empty, EnCellShape.Full, 0, 1)]
    [InlineData(EnCellFill.Solid, EnCellShape.Full, 0, 1)]
    [InlineData(EnCellFill.Solid, (EnCellShape)5, 0, 0)]
    [InlineData((EnCellFill)9, EnCellShape.Full, 0, 0)]
    public void CellNotCanonical_IsReported(EnCellFill fill, EnCellShape shape, ushort material, int feature)
    {
      // Arrange: The cell at (2, 2, 0).
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(2, 2, 0), new LilCell(fill, shape, material, feature));

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported for that cell (feature 1 cells may add feature-box issues in a later check).
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapCellNotCanonical && issue.Subjects.SequenceEqual([LilIssueSubject.Cell(1, new LilPoint(2, 2, 0))]));
    }

    [Fact]
    public void FeatureCellWithoutFeature_IsReported()
    {
      // Arrange: A feature cell naming no feature.
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(2, 2, 0), new LilCell(EnCellFill.Feature, EnCellShape.Full, 0, 0));

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapCellNotCanonical, LilIssueSubject.Cell(1, new LilPoint(2, 2, 0)));
    }
  }

  /// <summary>Feature cells, the feature box and faces inside a feature.</summary>
  public sealed class FeatureCellTests
  {
    [Fact]
    public void FeatureCellOutsideBox_IsReported()
    {
      // Arrange: A cell of feature 1 at (2, 2, 0), outside its box (3, 3, 0..1).
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(2, 2, 0), LilCell.OfFeature(1));

      // Act/Assert: The cell and the feature are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFeatureCellOutsideBox, LilIssueSubject.Cell(1, new LilPoint(2, 2, 0)), LilIssueSubject.Feature(1));
    }

    [Fact]
    public void FeatureBoxNotFilled_NamesFeatureBoxAndFirstBadCell()
    {
      // Arrange: The top cell of the ladder emptied.
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(3, 3, 1), default);

      // Act/Assert: One issue naming the feature, its box and the cell.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFeatureBoxNotFilled,
        LilIssueSubject.Feature(1), LilIssueSubject.Cells(1, Box(3, 3, 0, 3, 3, 1)), LilIssueSubject.Cell(1, new LilPoint(3, 3, 1)));
    }

    [Fact]
    public void FeatureInnerFaceNotEmpty_IsReported()
    {
      // Arrange: A slab between the two ladder cells.
      var map = CreateValidMap();
      var face = new LilFaceRef(new LilPoint(3, 3, 1), EnDimension.Z);
      map.Spaces[0].WriteFace(face, new LilFace(Slab, 0, 0, 0));

      // Act/Assert: The face and the feature are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFeatureInnerFaceNotEmpty, LilIssueSubject.Face(1, face), LilIssueSubject.Feature(1));
    }
  }

  /// <summary>Boundary axes and faces next to solid cells.</summary>
  public sealed class FaceTests
  {
    /// <summary>The face between the pillar cell (0, 0, 0) and the empty cell (1, 0, 0).</summary>
    private static readonly LilFaceRef PillarEastFace = new(new LilPoint(1, 0, 0), EnDimension.X);

    /// <summary>An X face between two empty cells inside the house.</summary>
    private static readonly LilFaceRef OpenFace = new(new LilPoint(2, 2, 0), EnDimension.X);

    /// <summary>Rebuilds the stored bounds after raw writes (editor construction rewrites them).</summary>
    private static LilMap Rebound(LilMap map) => new LevelMapEditor(map, 1).Map;

    [Fact]
    public void SlabOnXFace_IsReported()
    {
      // Arrange: A slab on a vertical face.
      var map = CreateValidMap();
      map.Spaces[0].WriteFace(OpenFace, new LilFace(Slab, 0, 0, 0));

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFaceBoundaryAxisMismatch, LilIssueSubject.Face(1, OpenFace));
    }

    [Fact]
    public void WallOnZFace_IsReported()
    {
      // Arrange: A wall replacing a slab face.
      var map = CreateValidMap();
      var face = new LilFaceRef(new LilPoint(2, 2, 1), EnDimension.Z);
      map.Spaces[0].WriteFace(face, new LilFace(Wall, 0, 0, 0));

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFaceBoundaryAxisMismatch, LilIssueSubject.Face(1, face));
    }

    [Fact]
    public void FaceBetweenSolidsNotEmpty_IsReported()
    {
      // Arrange: A finish between the two pillar cells.
      var map = CreateValidMap();
      var face = new LilFaceRef(new LilPoint(0, 0, 1), EnDimension.Z);
      map.Spaces[0].WriteFace(face, new LilFace(0, 1, 0, 0));

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFaceBetweenSolidsNotEmpty, LilIssueSubject.Face(1, face));
    }

    [Fact]
    public void FinishOnSolidSide_IsReported()
    {
      // Arrange: A wall against the pillar, finished on the pillar's side (A).
      var map = CreateValidMap();
      map.Spaces[0].WriteFace(PillarEastFace, new LilFace(Wall, 1, 0, 0));

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFaceSolidSideFinish, LilIssueSubject.Face(1, PillarEastFace));
    }

    [Fact]
    public void FinishOnOpenSideOfSolid_IsAccepted()
    {
      // Arrange: The same wall, finished on the room's side (B).
      var map = CreateValidMap();
      map.Spaces[0].WriteFace(PillarEastFace, new LilFace(Wall, 0, 1, 0));

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void OpeningAgainstSolidWithoutPortal_IsReported()
    {
      // Arrange: A face against the pillar carrying an opening (no portal there).
      var map = CreateValidMap();
      map.Spaces[0].WriteFace(PillarEastFace, new LilFace(Wall, 0, 0, 1));

      // Act/Assert: The face and the opening are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFaceSolidSideOpening, LilIssueSubject.Face(1, PillarEastFace), LilIssueSubject.Opening(1));
    }

    [Fact]
    public void PortalDoorwayAgainstSolid_IsAccepted()
    {
      // Arrange: The cells behind the portal doorway made solid.
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(4, 1, 0), LilCell.Solid(0));
      map.Spaces[0].WriteCell(new LilPoint(4, 1, 1), LilCell.Solid(0));
      map = Rebound(map);

      // Act/Assert: The portal end makes the opening legal.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void DoorwayAgainstSolidAfterPortalRemoved_IsReported()
    {
      // Arrange: As above, but the portal is a tombstone.
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(4, 1, 0), LilCell.Solid(0));
      map.Spaces[0].WriteCell(new LilPoint(4, 1, 1), LilCell.Solid(0));
      map.Portals[0].Removed = true;
      map = Rebound(map);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both doorway faces reported.
      AssertOnlyCode(result, EnIssueCode.MapFaceSolidSideOpening, 2);
    }

    [Fact]
    public void SeeThroughBoundaryAgainstSolid_IsReported()
    {
      // Arrange: A glass wall (blocks movement, not sight) against the pillar.
      var map = CreateValidMap();
      map.Strings.Add("glass");
      map.BoundaryTypes.Add(new LilBoundaryType { Id = 3, Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.05f, Key = map.Strings.Count - 1 });
      map.Spaces[0].WriteFace(PillarEastFace, new LilFace(3, 0, 0, 0));

      // Act/Assert: The face and the boundary type are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFaceSolidSideSeeThrough, LilIssueSubject.Face(1, PillarEastFace), LilIssueSubject.BoundaryType(3));
    }

    [Fact]
    public void FinishesWithoutBoundary_AreReported()
    {
      // Arrange: A finish on an open face between empty cells.
      var map = CreateValidMap();
      map.Spaces[0].WriteFace(OpenFace, new LilFace(0, 0, 1, 0));

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFaceOpenFinishes, LilIssueSubject.Face(1, OpenFace));
    }

    [Fact]
    public void CurtainBetweenEmptyCells_IsAccepted()
    {
      // Arrange: A wall that blocks nothing, finished on both sides, between empty cells.
      var map = CreateValidMap();
      map.Strings.Add("curtain");
      map.BoundaryTypes.Add(new LilBoundaryType { Id = 3, Kind = EnBoundaryKind.Wall, Thickness = 0.01f, Key = map.Strings.Count - 1 });
      map.Spaces[0].WriteFace(OpenFace, new LilFace(3, 1, 1, 0));

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void SlabOnTopPlaneAboveSolid_IsAccepted()
    {
      // Arrange: A solid cell at the top of the limits, capped by a slab on plane MaxCoordinate, whose
      // other side lies beyond the limits.
      var map = CreateValidMap();
      var top = new LilPoint(0, 0, CoordinateLimits.MaxCell);
      map.Spaces[0].WriteCell(top, LilCell.Solid(0));
      map.Spaces[0].WriteFace(new LilFaceRef(top.Move(EnDimension.Z, 1), EnDimension.Z), new LilFace(Slab, 0, 0, 0));
      map = Rebound(map);

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }
  }

  /// <summary>Space bounds and removed spaces.</summary>
  public sealed class BoundsTests
  {
    /// <summary>The tight bounds of space 1 in the sound map.</summary>
    private static readonly LilBox HouseBounds = Box(0, 0, 0, 3, 3, 1);

    [Fact]
    public void StaleBounds_NameStoredAndExpectedBoxes()
    {
      // Arrange: Bounds one cell short.
      var map = CreateValidMap();
      var stale = Box(0, 0, 0, 2, 3, 1);
      map.Spaces[0].Bounds = stale;

      // Act/Assert: The space, then the stored and the expected box.
      AssertSingleIssue(Validate(map), EnIssueCode.MapSpaceBoundsNotTight, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, stale), LilIssueSubject.Cells(1, HouseBounds));
    }

    [Fact]
    public void MissingBounds_NameExpectedBox()
    {
      // Arrange: No bounds.
      var map = CreateValidMap();
      map.Spaces[0].Bounds = null;

      // Act/Assert: The space and the expected box.
      AssertSingleIssue(Validate(map), EnIssueCode.MapSpaceBoundsNotTight, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, HouseBounds));
    }

    [Fact]
    public void TooLargeBounds_AreReported()
    {
      // Arrange: Bounds bigger than the cells in use.
      var map = CreateValidMap();
      map.Spaces[0].Bounds = Box(0, 0, 0, 9, 9, 9);

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapSpaceBoundsNotTight, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, Box(0, 0, 0, 9, 9, 9)), LilIssueSubject.Cells(1, HouseBounds));
    }

    [Fact]
    public void RawCellOutsideBounds_IsReported()
    {
      // Arrange: A solid cell written past the bounds without updating them.
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(10, 1, 0), LilCell.Solid(0));

      // Act/Assert: Expected bounds grow to x = 10.
      AssertSingleIssue(Validate(map), EnIssueCode.MapSpaceBoundsNotTight, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, HouseBounds), LilIssueSubject.Cells(1, Box(0, 0, 0, 10, 3, 1)));
    }

    [Fact]
    public void EntityInSpaceWithoutCells_IsReported()
    {
      // Arrange: An empty third space holding the prop.
      var map = CreateValidMap();
      map.Spaces.Add(new LilSpace { Id = 3 });
      map.Entities[0].SpaceId = 3;

      // Act/Assert: The entity and the space are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapSpaceWithoutBoundsReferenced, LilIssueSubject.Entity(1), LilIssueSubject.Space(3));
    }

    [Fact]
    public void RemovedSpaceWithStrayCell_IsReported()
    {
      // Arrange: A removed space whose grid still holds a solid cell.
      var map = CreateValidMap();
      var space = new LilSpace { Id = 3, Removed = true };
      space.WriteCell(new LilPoint(5, 5, 5), LilCell.Solid(0));
      map.Spaces.Add(space);

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapRemovedSpaceNotEmpty, LilIssueSubject.Space(3));
    }

    [Fact]
    public void RemovedSpaceWithBounds_IsReported()
    {
      // Arrange: A removed, empty space that kept its bounds.
      var map = CreateValidMap();
      map.Spaces.Add(new LilSpace { Id = 3, Removed = true, Bounds = Box(0, 0, 0, 1, 1, 1) });

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapRemovedSpaceNotEmpty, LilIssueSubject.Space(3));
    }

    [Fact]
    public void RemovedSpaceWithOnlyDefaultChunks_IsAccepted()
    {
      // Arrange: A removed space with an allocated but all-default chunk.
      var map = CreateValidMap();
      var space = new LilSpace { Id = 3, Removed = true };
      space.WriteCell(new LilPoint(5, 5, 5), default);
      map.Spaces.Add(space);

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }
  }
}
