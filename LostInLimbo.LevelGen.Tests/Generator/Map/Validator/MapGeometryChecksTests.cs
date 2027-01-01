using System.Numerics;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Validator.MapValidatorFixtures;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Annexed;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Tests the geometry checks of map validation stage 3 (<see cref="MapGeometryChecks"/>) through
/// <see cref="MapValidator"/>: a sound editor-built map passes; each check, broken once, reports its code.
/// </summary>
public sealed class MapGeometryChecksTests
{
  /// <summary>The valid map and general behavior.</summary>
  public sealed class GeneralTests
  {
    [Fact]
    public void Validate_SoundEditorBuiltMap_HasNoIssues()
    {
      // Act: Validate the base valid map.
      var result = Validate(Annexed.Create());

      // Assert: No issues.
      IssueAssert.Clean(result);
    }

    [Fact]
    public void Validate_ManyNonCanonicalCells_CapsAtMaxIssuesPerCodePlusSummary()
    {
      // Arrange: 25 empty cells carrying a material.
      var map = Annexed.Create();
      for (var x = 0; x < 25; x++) map.Spaces[0].WriteCell(new LilPoint(x, 10, 0), new LilCell(EnCellFill.Empty, EnCellShape.Full, 1, 0));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: 20 issues and one summary without subjects.
      IssueAssert.OnlyCode(result, EnIssueCode.MapCellNotCanonical, CnfValidMapOpt.DefaultMaxIssuesPerCode + 1);
      Assert.Empty(result.Issues[^1].Subjects);
    }

    [Fact]
    public void Validate_BrokenMap_IsDeterministic()
    {
      // Arrange: A map broken in several ways.
      var map = Annexed.Create();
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
    public void Validate_WhenCanceled_ThrowsOperationCanceledException()
    {
      // Arrange: A canceled token.
      using var source = new CancellationTokenSource();
      source.Cancel();

      // Act/Assert: Throws.
      Assert.Throws<OperationCanceledException>(() => new MapValidator(Annexed.Create(), CnfValidMapOpt.Default).Validate(source.Token));
    }

    [Fact]
    public void Validate_ReferenceError_SkipsGeometryChecks()
    {
      // Arrange: A non-canonical cell and a bad entity space.
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(9, 9, 0), new LilCell(EnCellFill.Empty, EnCellShape.Full, 1, 0));
      map.Entities[0].SpaceId = 9;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Only the reference issue.
      IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Entity(1));
    }
  }

  /// <summary>Strings and table entries.</summary>
  public sealed class TableTests
  {
    [Fact]
    public void StringZeroNotEmpty_IsReported()
    {
      // Arrange: String 0 set.
      var map = Annexed.Create();
      map.Strings[0] = "x";

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapStringZeroNotEmpty, LilIssueSubject.String(0));
    }

    [Fact]
    public void StringDuplicate_NamesBothIndices()
    {
      // Arrange: A repeated string.
      var map = Annexed.Create();
      var earlier = map.Strings.IndexOf("plaster");
      map.Strings.Add("plaster");

      // Act/Assert: Reported with both.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapStringDuplicate, LilIssueSubject.String(earlier), LilIssueSubject.String(map.Strings.Count - 1));
    }

    [Fact]
    public void TableKeyInvalid_OnEntryZeroAndOtherEntry_IsReported()
    {
      // Arrange: Boundary type 0 with a key; finish 1 without.
      var map = Annexed.Create();
      map.BoundaryTypes[0].Key = map.Finishes[1].Key;
      map.Finishes[1].Key = 0;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both reported.
      IssueAssert.OnlyCode(result, EnIssueCode.MapTableKeyInvalid, 2);
      Assert.Equal([LilIssueSubject.BoundaryType(0)], result.Issues[0].Subjects);
      Assert.Equal([LilIssueSubject.Finish(1)], result.Issues[1].Subjects);
    }

    [Fact]
    public void TableKeyDuplicate_IsReported()
    {
      // Arrange: Boundary type 2 takes the key of type 1.
      var map = Annexed.Create();
      map.BoundaryTypes[Slab].Key = map.BoundaryTypes[Wall].Key;

      // Act/Assert: Reported with both.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapTableKeyDuplicate, LilIssueSubject.BoundaryType(Wall), LilIssueSubject.BoundaryType(Slab));
    }

    [Fact]
    public void TableKeyDuplicateInAnotherSpelling_IsReported()
    {
      // Arrange: Boundary type 2 takes the key of type 1 in capitals.
      var map = Annexed.Create();
      map.Strings.Add(map.Strings[map.BoundaryTypes[Wall].Key].ToUpperInvariant());
      map.BoundaryTypes[Slab].Key = map.Strings.Count - 1;

      // Act/Assert: Reported with both.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapTableKeyDuplicate, LilIssueSubject.BoundaryType(Wall), LilIssueSubject.BoundaryType(Slab));
    }

    [Fact]
    public void EntityTypeKeyInvalidOrDuplicate_IsReported()
    {
      // Arrange: Entity type 0 with a key; a second type with the key of the first.
      var map = Annexed.Create();
      map.EntityTypes[0].Key = map.Finishes[1].Key;
      var chair = map.EntityTypes[1];
      map.EntityTypes.Add(chair with { Id = 2 });

      // Act: Validate.
      var result = Validate(map);

      // Assert: The key on entry 0 and the duplicate are reported, naming entity types.
      IssueAssert.Contains(result, EnIssueCode.MapTableKeyInvalid, LilIssueSubject.EntityType(0));
      IssueAssert.Contains(result, EnIssueCode.MapTableKeyDuplicate, LilIssueSubject.EntityType(1), LilIssueSubject.EntityType(2));
    }

    /// <summary>Entity type index, box min and max, and occupancy that make a bad box.</summary>
    public static TheoryData<int, Vector3, Vector3, EnOccupancy> InvalidEntityTypeBoxes => new()
    {
      { 1, new Vector3(0.3f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 0.5f), EnOccupancy.Body },      // inverted on X
      { 1, new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 0f), EnOccupancy.Body },      // body, flat
      { 1, new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, -0.1f), EnOccupancy.Surface }, // inverted on Z
      { 1, new Vector3(float.NaN, 0f, 0f), new Vector3(0.25f, 0.25f, 0.5f), EnOccupancy.Body },      // min not finite
      { 1, new Vector3(-0.25f, -0.25f, 0f), new Vector3(float.PositiveInfinity, 0.25f, 0.5f), EnOccupancy.Body }, // max not finite
      { 1, new Vector3(-0.25f, -0.25f, 0f), new Vector3(CoordinateLimits.MaxCoordinate + 1f, 0.25f, 0.5f), EnOccupancy.Body }, // beyond the coordinate limit
      { 1, new Vector3(-0.25f, -0.25f, 0f), new Vector3(100f, 100f, 100f), EnOccupancy.Body },      // too large
      { 0, Vector3.Zero, new Vector3(0f, 0f, 0.1f), EnOccupancy.None },                               // entry 0 not zero
    };

    [Theory]
    [MemberData(nameof(InvalidEntityTypeBoxes))]
    public void EntityTypeBoxInvalid_IsReported(int index, Vector3 min, Vector3 max, EnOccupancy occupancy)
    {
      // Arrange: The box and occupancy.
      var map = Annexed.Create();
      map.EntityTypes[index].Box = new(min, max);
      map.EntityTypes[index].Occupancy = occupancy;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityTypeBoxInvalid, LilIssueSubject.EntityType(index));
    }

    /// <summary>Entity type index and inner box min and max that make a bad inner box.</summary>
    public static TheoryData<int, Vector3, Vector3> InvalidEntityTypeInnerBoxes => new()
    {
      { 1, new Vector3(float.NaN, -0.25f, 0f), new Vector3(0.25f, 0.25f, 0.5f) },                 // not finite
      { 1, new Vector3(0.1f, -0.25f, 0f), new Vector3(-0.1f, 0.25f, 0.5f) },                     // inverted on X
      { 1, new Vector3(-0.3f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 0.5f) },                    // outside the box on X
      { 0, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0.1f) },                                 // entry 0 not zero
    };

    [Theory]
    [MemberData(nameof(InvalidEntityTypeInnerBoxes))]
    public void EntityTypeInnerBoxInvalid_IsReported(int index, Vector3 innerMin, Vector3 innerMax)
    {
      // Arrange: A valid 0.5 × 0.5 × 0.5 m body box (entry 0: its zero box) with a bad inner box.
      var map = Annexed.Create();
      var entry = map.EntityTypes[index];
      if (index != 0) (entry.Box, entry.Occupancy) = (new(new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 0.5f)), EnOccupancy.Body);
      entry.InnerBox = new(innerMin, innerMax);

      // Act/Assert: Reported as a bad box.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityTypeBoxInvalid, LilIssueSubject.EntityType(index));
    }

    /// <summary>Bad map collision boxes: the entry's index and the corners.</summary>
    public static TheoryData<int, Vector3, Vector3> InvalidEntityTypeMapCollisionBoxes => new()
    {
      { 1, new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, float.NaN) },              // not finite
      { 1, new Vector3(0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 0.5f) },                    // no width
      { 1, new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 1.6f) },                   // more than 1 m above it
      { 0, Vector3.Zero, Vector3.Zero },                                                         // entry 0 has none
    };

    [Theory]
    [MemberData(nameof(InvalidEntityTypeMapCollisionBoxes))]
    public void EntityTypeMapCollisionBoxInvalid_IsReported(int index, Vector3 collisionMin, Vector3 collisionMax)
    {
      // Arrange: A valid 0.5 × 0.5 × 0.5 m body box (entry 0: its zero box) with a bad map collision box.
      var map = Annexed.Create();
      var entry = map.EntityTypes[index];
      if (index != 0)
      {
        (entry.Box, entry.Occupancy) = (new(new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 0.5f)), EnOccupancy.Body);
        entry.InnerBox = entry.Box;
      }
      entry.MapCollisions = [new(collisionMin, collisionMax)];

      // Act/Assert: Reported as a bad box.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityTypeBoxInvalid, LilIssueSubject.EntityType(index));
    }

    [Theory]
    [InlineData(1, (EnOccupancy)0x80)]
    [InlineData(0, EnOccupancy.Surface)]
    [InlineData(1, (EnOccupancy)8)]
    [InlineData(1, EnOccupancy.Exact)]
    [InlineData(1, EnOccupancy.Exact | EnOccupancy.Surface)]
    [InlineData(1, EnOccupancy.Exact | EnOccupancy.Body | EnOccupancy.Surface)]
    public void EntityTypeOccupancyInvalid_IsReported(int index, EnOccupancy occupancy)
    {
      // Arrange: The occupancy.
      var map = Annexed.Create();
      map.EntityTypes[index].Occupancy = occupancy;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityTypeOccupancyInvalid, LilIssueSubject.EntityType(index));
    }

    [Fact]
    public void EntityTypeFlatSurfaceAndPointMarker_AreValid()
    {
      // Arrange: A flat decal type and a point marker type added (no entity uses them).
      var map = Annexed.Create();
      map.Strings.Add("decal");
      map.EntityTypes.Add(new LilEntityType
      {
        Id = 2, Key = map.Strings.Count - 1, Box = new(new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0)),
        Occupancy = EnOccupancy.Surface,
      });
      map.Strings.Add("marker");
      map.EntityTypes.Add(new LilEntityType { Id = 3, Key = map.Strings.Count - 1 });

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Theory]
    [InlineData(0, EnBoundaryKind.Wall)]
    [InlineData(1, EnBoundaryKind.None)]
    [InlineData(1, (EnBoundaryKind)77)]
    public void BoundaryTypeKindInvalid_IsReported(int index, EnBoundaryKind kind)
    {
      // Arrange: The kind.
      var map = Annexed.Create();
      map.BoundaryTypes[index].Kind = kind;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported, and validation fails (other issues may follow from the bad kind).
      IssueAssert.Contains(result, EnIssueCode.MapBoundaryTypeKindInvalid, LilIssueSubject.BoundaryType(index));
      IssueAssert.Failure(result);
    }

    [Theory]
    [InlineData(0, EnBoundaryFlags.BlocksSight)]
    [InlineData(1, EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable | (EnBoundaryFlags)0x80)]
    public void BoundaryTypeFlagsInvalid_IsReported(int index, EnBoundaryFlags flags)
    {
      // Arrange: The flags.
      var map = Annexed.Create();
      map.BoundaryTypes[index].Flags = flags;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapBoundaryTypeFlagsInvalid, LilIssueSubject.BoundaryType(index));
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
      var map = Annexed.Create();
      map.BoundaryTypes[index].Thickness = thickness;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapBoundaryTypeThicknessInvalid, LilIssueSubject.BoundaryType(index));
    }
  }

  /// <summary>Floats, rotations and coordinate limits.</summary>
  public sealed class ValueTests
  {
    [Fact]
    public void FloatNotFinite_InPositionsRotationsScalesAndInsets_IsReported()
    {
      // Arrange: NaN entity position, infinite entity rotation, infinite piece position and scale, NaN inset.
      var map = Annexed.Create();
      map.Entities[0].Position = new Vector3(float.NaN, 1.5f, 0.5f);
      map.Entities[0].Rotation = new Quaternion(0, 0, float.PositiveInfinity, 1);
      map.Pieces[0].Position = new Vector3(0, 0, float.PositiveInfinity);
      map.Pieces[0].Scale = new Vector3(1, float.NegativeInfinity, 1);
      map.Openings[0].Inset = new LilInset(float.NaN, 0, 0, 0);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Five issues, no follow-up rotation length or limit issue.
      IssueAssert.OnlyCode(result, EnIssueCode.MapFloatNotFinite, 5);
      Assert.Equal(
        [LilIssueSubject.Entity(1), LilIssueSubject.Entity(1), LilIssueSubject.Piece(0), LilIssueSubject.Piece(0), LilIssueSubject.Opening(1)],
        result.Issues.Select(issue => issue.Subjects[0]));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void FloatNotFinite_InAFrameProtrusion_IsReportedOnce(float protrusion)
    {
      // Arrange: The opening's frame.
      var map = Annexed.Create();
      map.Openings[0].FrameProtrusion = protrusion;

      // Act/Assert: Only that; nothing beside the opening is judged by it.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFloatNotFinite, LilIssueSubject.Opening(1));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void FloatNotFinite_InAFrame_IsReportedOnce(float width)
    {
      // Arrange: The opening's frame.
      var map = Annexed.Create();
      map.Openings[0].Frame = new LilInset(0f, 0f, width, 0f);

      // Act/Assert: Only that.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFloatNotFinite, LilIssueSubject.Opening(1));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void FloatNotFinite_InTheDepthOfADressing_IsReportedOnce(float depth)
    {
      foreach (var isBack in new[] { false, true })
      {
        // Arrange: One side of the opening.
        var map = Annexed.Create();
        if (isBack) map.Openings[0].DressingBackDepth = depth;
        else map.Openings[0].DressingFrontDepth = depth;

        // Act/Assert: Only that; the range isn't checked too.
        IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFloatNotFinite, LilIssueSubject.Opening(1));
      }
    }

    [Fact]
    public void RotationNotUnit_IsReported()
    {
      // Arrange: A doubled entity rotation and an all-zero piece rotation.
      var map = Annexed.Create();
      map.Entities[0].Rotation = new Quaternion(0, 0, 0, 2);
      map.Pieces[0].Rotation = default;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both reported.
      IssueAssert.OnlyCode(result, EnIssueCode.MapRotationNotUnit, 2);
    }

    [Fact]
    public void RotationWithinEpsilon_IsAccepted()
    {
      // Arrange: A rotation just off unit length.
      var map = Annexed.Create();
      map.Entities[0].Rotation = new Quaternion(0, 0, 0, 1 + MapTolerances.RotationEpsilon / 2);

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void PositionOutOfLimits_IsReported()
    {
      // Arrange: Entity and piece beyond the limits.
      var map = Annexed.Create();
      map.Entities[0].Position = new Vector3(CoordinateLimits.MaxCoordinate + 1, 0, 0);
      map.Pieces[0].Position = new Vector3(0, 0, -CoordinateLimits.MaxCoordinate - 1);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both reported.
      IssueAssert.OnlyCode(result, EnIssueCode.MapPositionOutOfLimits, 2);
    }

    [Fact]
    public void GeometryOutOfLimits_IsReportedForEveryKindOfShape()
    {
      // Arrange: An empty feature box, an opening rect past the limits, a bad passage region, a bad portal
      // rect, an anchor past the limits, an empty piece source box.
      var map = Annexed.Create();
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
        [LilIssueSubject.Feature(1), LilIssueSubject.Opening(1), LilIssueSubject.Passage(1), LilIssueSubject.Portal(1), LilIssueSubject.Entity(1),
          LilIssueSubject.Piece(0)],
        result.Issues.Where(issue => issue.Code == EnIssueCode.MapGeometryOutOfLimits).Select(issue => issue.Subjects[0]));
    }

    [Fact]
    public void GeometryOutOfLimits_PortalFromEndAndPieceFaces_AreReported()
    {
      // Arrange: The other end of the portal and a piece made from faces, both past the limits.
      var map = Annexed.Create();
      var beyond = new LilFaceRect(EnDimension.X, CoordinateLimits.MaxCoordinate + 1, 0, 0, 1, 2);
      map.Portals[0].From = map.Portals[0].From with { Rect = beyond };
      map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Faces, null, beyond, 0);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both are reported, naming the field.
      var issues = result.Issues.Where(issue => issue.Code == EnIssueCode.MapGeometryOutOfLimits).ToList();
      Assert.Equal([LilIssueSubject.Portal(1), LilIssueSubject.Piece(0)], issues.Select(issue => issue.Subjects[0]));
      Assert.Contains("From.Rect", issues[0].Message);
      Assert.Contains("Source.Rect", issues[1].Message);
    }

    [Fact]
    public void RemovedObjects_AreNotChecked()
    {
      // Arrange: A removed entity with a NaN position and a non-unit rotation.
      var map = Annexed.Create();
      map.Entities.Add(new LilEntity { Id = 2, Removed = true, SpaceId = 1, Type = 1, Position = new Vector3(float.NaN), Rotation = default });

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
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
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(2, 2, 0), new LilCell(fill, shape, material, feature));

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported for that cell (feature 1 cells may add feature-box issues in a later check).
      IssueAssert.Contains(result, EnIssueCode.MapCellNotCanonical, LilIssueSubject.Cell(1, new LilPoint(2, 2, 0)));
    }

    [Fact]
    public void FeatureCellWithoutFeature_IsReported()
    {
      // Arrange: A feature cell naming no feature.
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(2, 2, 0), new LilCell(EnCellFill.Feature, EnCellShape.Full, 0, 0));

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapCellNotCanonical, LilIssueSubject.Cell(1, new LilPoint(2, 2, 0)));
    }
  }

  /// <summary>Feature cells, the feature box and faces inside a feature.</summary>
  public sealed class FeatureCellTests
  {
    [Fact]
    public void FeatureCellOutsideBox_IsReported()
    {
      // Arrange: A cell of feature 1 at (2, 2, 0), outside its box (3, 3, 0..1).
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(2, 2, 0), LilCell.OfFeature(1));

      // Act/Assert: The cell and the feature are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureCellOutsideBox, LilIssueSubject.Cell(1, new LilPoint(2, 2, 0)), LilIssueSubject.Feature(1));
    }

    [Fact]
    public void FeatureCellInAnotherSpace_IsReported()
    {
      // Arrange: A cell inside the box of feature 1, but in space 2.
      var map = Annexed.Create();
      var cell = map.Features[0].Box.Min;
      map.Spaces[1].WriteCell(cell, LilCell.OfFeature(1));

      // Act/Assert: The feature lies in space 1 only.
      IssueAssert.Contains(Validate(map), EnIssueCode.MapFeatureCellOutsideBox, LilIssueSubject.Cell(2, cell), LilIssueSubject.Feature(1));
    }

    [Fact]
    public void FeatureBoxNotFilled_NamesFeatureBoxAndFirstBadCell()
    {
      // Arrange: The top cell of the ladder emptied.
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(3, 3, 1), default);

      // Act/Assert: One issue naming the feature, its box and the cell.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureBoxNotFilled,
        LilIssueSubject.Feature(1), LilIssueSubject.Cells(1, Box(3, 3, 0, 3, 3, 1)), LilIssueSubject.Cell(1, new LilPoint(3, 3, 1)));
    }

    [Fact]
    public void FeatureInnerFaceNotEmpty_IsReported()
    {
      // Arrange: A slab between the two ladder cells.
      var map = Annexed.Create();
      var face = new LilFaceRef(new LilPoint(3, 3, 1), EnDimension.Z);
      map.Spaces[0].WriteFace(face, new LilFace(Slab, 0, 0, 0));

      // Act/Assert: The face and the feature are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureInnerFaceNotEmpty, LilIssueSubject.Face(1, face), LilIssueSubject.Feature(1));
    }

    [Fact]
    public void FaceBetweenTwoFeatures_IsAccepted()
    {
      // Arrange: A second ladder beside the first, with a wall between them.
      var editor = Annexed.CreateEditor();
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(2, 3, 0, 2, 3, 0) });
      var face = new LilFaceRef(new LilPoint(3, 3, 0), EnDimension.X);
      editor.Map.Spaces[0].WriteFace(face, new LilFace(Wall, 0, 0, 0));

      // Act/Assert: The wall lies inside neither of them.
      Assert.DoesNotContain(Validate(editor.Map).Issues, issue => issue.Code == EnIssueCode.MapFeatureInnerFaceNotEmpty);
    }
  }

  /// <summary>Boundary axes and faces next to solid cells.</summary>
  public sealed class FaceTests
  {
    /// <summary>The face between the pillar cell (0, 0, 0) and the empty cell (1, 0, 0).</summary>
    private static readonly LilFaceRef PillarEastFace = new(new LilPoint(1, 0, 0), EnDimension.X);

    /// <summary>An X face between two empty cells inside the house.</summary>
    private static readonly LilFaceRef OpenFace = new(new LilPoint(2, 2, 0), EnDimension.X);

    [Fact]
    public void SlabOnXFace_IsReported()
    {
      // Arrange: A slab on a vertical face.
      var map = Annexed.Create();
      map.Spaces[0].WriteFace(OpenFace, new LilFace(Slab, 0, 0, 0));

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFaceBoundaryAxisMismatch, LilIssueSubject.Face(1, OpenFace));
    }

    [Fact]
    public void WallOnZFace_IsReported()
    {
      // Arrange: A wall replacing a slab face.
      var map = Annexed.Create();
      var face = new LilFaceRef(new LilPoint(2, 2, 1), EnDimension.Z);
      map.Spaces[0].WriteFace(face, new LilFace(Wall, 0, 0, 0));

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFaceBoundaryAxisMismatch, LilIssueSubject.Face(1, face));
    }

    [Fact]
    public void FaceBetweenSolidsNotEmpty_IsReported()
    {
      // Arrange: A finish between the two pillar cells.
      var map = Annexed.Create();
      var face = new LilFaceRef(new LilPoint(0, 0, 1), EnDimension.Z);
      map.Spaces[0].WriteFace(face, new LilFace(0, 1, 0, 0));

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFaceBetweenSolidsNotEmpty, LilIssueSubject.Face(1, face));
    }

    [Fact]
    public void FinishOnSolidSide_IsReported()
    {
      // Arrange: A wall against the pillar, finished on the pillar's side (A).
      var map = Annexed.Create();
      map.Spaces[0].WriteFace(PillarEastFace, new LilFace(Wall, 1, 0, 0));

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFaceSolidSideFinish, LilIssueSubject.Face(1, PillarEastFace));
    }

    [Fact]
    public void FinishOnOpenSideOfSolid_IsAccepted()
    {
      // Arrange: The same wall, finished on the room's side (B).
      var map = Annexed.Create();
      map.Spaces[0].WriteFace(PillarEastFace, new LilFace(Wall, 0, 1, 0));

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void OpeningAgainstSolidWithoutPortal_IsReported()
    {
      // Arrange: A face against the pillar carrying an opening (no portal there).
      var map = Annexed.Create();
      map.Spaces[0].WriteFace(PillarEastFace, new LilFace(Wall, 0, 0, 1));

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported (the stray reference outside the opening's rect is an object-check issue too).
      IssueAssert.Contains(result, EnIssueCode.MapFaceSolidSideOpening, LilIssueSubject.Face(1, PillarEastFace), LilIssueSubject.Opening(1));
      Assert.Equal([EnIssueCode.MapFaceSolidSideOpening, EnIssueCode.MapOpeningFaceMismatch], result.Issues.Select(issue => issue.Code));
    }

    [Fact]
    public void PortalDoorwayAgainstSolid_IsAccepted()
    {
      // Arrange: The cells behind the portal doorway made solid.
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(4, 1, 0), LilCell.Solid(0));
      map.Spaces[0].WriteCell(new LilPoint(4, 1, 1), LilCell.Solid(0));
      map = Rebound(map);

      // Act/Assert: The portal end makes the opening legal.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void DoorwayAgainstSolidAfterPortalRemoved_IsReported()
    {
      // Arrange: As above, but the portal is a tombstone.
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(4, 1, 0), LilCell.Solid(0));
      map.Spaces[0].WriteCell(new LilPoint(4, 1, 1), LilCell.Solid(0));
      map.Portals[0].Removed = true;
      map = Rebound(map);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both doorway faces reported.
      IssueAssert.OnlyCode(result, EnIssueCode.MapFaceSolidSideOpening, 2);
    }

    [Fact]
    public void SeeThroughBoundaryAgainstSolid_IsReported()
    {
      // Arrange: A glass wall (blocks movement, not sight) against the pillar.
      var map = Annexed.Create();
      map.Strings.Add("glass");
      map.BoundaryTypes.Add(new LilBoundaryType
      {
        Id = 3, Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.05f, Key = map.Strings.Count - 1,
      });
      map.Spaces[0].WriteFace(PillarEastFace, new LilFace(3, 0, 0, 0));

      // Act/Assert: The face and the boundary type are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFaceSolidSideSeeThrough, LilIssueSubject.Face(1, PillarEastFace), LilIssueSubject.BoundaryType(3));
    }

    [Fact]
    public void FinishesWithoutBoundary_AreReported()
    {
      // Arrange: A finish on an open face between empty cells.
      var map = Annexed.Create();
      map.Spaces[0].WriteFace(OpenFace, new LilFace(0, 0, 1, 0));

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFaceOpenFinishes, LilIssueSubject.Face(1, OpenFace));
    }

    [Fact]
    public void DominantWithoutBoundary_IsReported()
    {
      // Arrange: An open face that names a side.
      var map = Annexed.Create();
      map.Spaces[0].WriteFace(OpenFace, new LilFace(0, 0, 0, 0) { Dominant = EnFaceSide.B });

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFaceOpenDominant, LilIssueSubject.Face(1, OpenFace));
    }

    [Fact]
    public void DominantOnAWall_IsAccepted()
    {
      // Arrange: A wall that names a side.
      var map = Annexed.Create();
      map.Spaces[0].WriteFace(OpenFace, new LilFace(Wall, 0, 0, 0) { Dominant = EnFaceSide.B });

      // Act/Assert: Nothing to report.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void CurtainBetweenEmptyCells_IsAccepted()
    {
      // Arrange: A wall that blocks nothing, finished on both sides, between empty cells.
      var map = Annexed.Create();
      map.Strings.Add("curtain");
      map.BoundaryTypes.Add(new LilBoundaryType { Id = 3, Kind = EnBoundaryKind.Wall, Thickness = 0.01f, Key = map.Strings.Count - 1 });
      map.Spaces[0].WriteFace(OpenFace, new LilFace(3, 1, 1, 0));

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void SlabOnTopPlaneAboveSolid_IsAccepted()
    {
      // Arrange: A solid cell at the top of the limits, capped by a slab on plane MaxCoordinate, whose
      // other side lies beyond the limits. The house owns the cell, so the slab has an owned cell beside it.
      var map = Annexed.Create();
      var top = new LilPoint(0, 0, CoordinateLimits.MaxCell);
      map.Spaces[0].WriteCell(top, LilCell.Solid(0));
      map.Spaces[0].WriteOwner(top, 1);
      map.Spaces[0].WriteFace(new LilFaceRef(top.Move(EnDimension.Z, 1), EnDimension.Z), new LilFace(Slab, 0, 0, 0));
      map = Rebound(map);

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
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
      // Arrange: Bounds one layer too tall (still holding the doorway, so no opening rule fires).
      var map = Annexed.Create();
      var stale = Box(0, 0, 0, 3, 3, 2);
      map.Spaces[0].Bounds = stale;

      // Act/Assert: The space, then the stored and the expected box.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapSpaceBoundsNotTight, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, stale),
        LilIssueSubject.Cells(1, HouseBounds));
    }

    [Fact]
    public void MissingBounds_NameExpectedBox()
    {
      // Arrange: No bounds.
      var map = Annexed.Create();
      map.Spaces[0].Bounds = null;

      // Act/Assert: The space and the expected box.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapSpaceBoundsNotTight, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, HouseBounds));
    }

    [Fact]
    public void TooLargeBounds_AreReported()
    {
      // Arrange: Bounds bigger than the cells in use.
      var map = Annexed.Create();
      map.Spaces[0].Bounds = Box(0, 0, 0, 9, 9, 9);

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapSpaceBoundsNotTight, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, Box(0, 0, 0, 9, 9, 9)),
        LilIssueSubject.Cells(1, HouseBounds));
    }

    [Fact]
    public void RawCellOutsideBounds_IsReported()
    {
      // Arrange: A solid cell written past the bounds without updating them.
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(10, 1, 0), LilCell.Solid(0));

      // Act/Assert: Expected bounds grow to x = 10.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapSpaceBoundsNotTight, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, HouseBounds),
        LilIssueSubject.Cells(1, Box(0, 0, 0, 10, 3, 1)));
    }

    [Fact]
    public void EntityInSpaceWithoutCells_IsReported()
    {
      // Arrange: An empty third space holding the prop (and its piece, which shares the prop's space).
      var map = Annexed.Create();
      map.Spaces.Add(new LilSpace { Id = 3 });
      map.Entities[0].SpaceId = 3;
      map.Pieces[0].SpaceId = 3;

      // Act/Assert: The entity and the space are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapSpaceWithoutBoundsReferenced, LilIssueSubject.Entity(1), LilIssueSubject.Space(3));
    }

    [Fact]
    public void OpeningAndFeatureInSpaceWithoutCells_AreReported()
    {
      // Arrange: An empty third space named by the doorway and the ladder.
      var map = Annexed.Create();
      map.Spaces.Add(new LilSpace { Id = 3 });
      map.Openings[0].SpaceId = 3;
      map.Features[0].SpaceId = 3;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both are reported with the space; what they left behind in their old space is reported too.
      IssueAssert.Contains(result, EnIssueCode.MapSpaceWithoutBoundsReferenced, LilIssueSubject.Opening(1), LilIssueSubject.Space(3));
      IssueAssert.Contains(result, EnIssueCode.MapSpaceWithoutBoundsReferenced, LilIssueSubject.Feature(1), LilIssueSubject.Space(3));
    }

    [Fact]
    public void RemovedSpaceWithOnlyAnOwner_IsReported_NamingTheGridDataOnly()
    {
      // Arrange: A removed space whose owner grid still names an area.
      var map = Annexed.Create();
      var space = new LilSpace { Id = 3, Removed = true };
      space.WriteOwner(new LilPoint(5, 5, 5), 1);
      map.Spaces.Add(space);

      // Act/Assert: Reported; it has no bounds.
      var issue = IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapRemovedSpaceNotEmpty, LilIssueSubject.Space(3));
      Assert.True(issue.Message == "Removed space 3 still holds grid data.", $"Message: {issue.Message}");
    }

    [Fact]
    public void RemovedSpaceWithStrayCell_IsReported()
    {
      // Arrange: A removed space whose grid still holds a solid cell.
      var map = Annexed.Create();
      var space = new LilSpace { Id = 3, Removed = true };
      space.WriteCell(new LilPoint(5, 5, 5), LilCell.Solid(0));
      map.Spaces.Add(space);

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapRemovedSpaceNotEmpty, LilIssueSubject.Space(3));
    }

    [Fact]
    public void RemovedSpaceWithBounds_IsReported()
    {
      // Arrange: A removed, empty space that kept its bounds.
      var map = Annexed.Create();
      map.Spaces.Add(new LilSpace { Id = 3, Removed = true, Bounds = Box(0, 0, 0, 1, 1, 1) });

      // Act/Assert: Reported; its grids are empty.
      var issue = IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapRemovedSpaceNotEmpty, LilIssueSubject.Space(3));
      Assert.True(issue.Message == "Removed space 3 has Bounds.", $"Message: {issue.Message}");
    }

    [Fact]
    public void RemovedSpaceWithCellsAndBounds_IsReportedOnce_NamingBoth()
    {
      // Arrange: A removed space that kept a cell and its bounds.
      var map = Annexed.Create();
      var space = new LilSpace { Id = 3, Removed = true, Bounds = Box(5, 5, 5, 5, 5, 5) };
      space.WriteCell(new LilPoint(5, 5, 5), LilCell.Solid(0));
      map.Spaces.Add(space);

      // Act/Assert: One issue for both.
      var issue = IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapRemovedSpaceNotEmpty, LilIssueSubject.Space(3));
      Assert.True(issue.Message.Contains("grid data and has Bounds", StringComparison.Ordinal), $"Message: {issue.Message}");
    }

    [Fact]
    public void RemovedSpaceWithOnlyDefaultChunks_IsAccepted()
    {
      // Arrange: A removed space with an allocated but all-default chunk.
      var map = Annexed.Create();
      var space = new LilSpace { Id = 3, Removed = true };
      space.WriteCell(new LilPoint(5, 5, 5), default);
      map.Spaces.Add(space);

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }
  }

  /// <summary>Stacking data of the entity type table.</summary>
  public sealed class StackingTableTests
  {
    [Fact]
    public void Validate_SurfaceOutsideTheBox_ReportsStackingInvalid()
    {
      // Arrange: The nightstand's top raised above its box.
      var map = Stacking.Create();
      map.EntityTypes[Stacking.Nightstand].Surfaces[0] = new LilEntitySurface(new Vector3(-0.25f, -0.25f, 0.6f), new Vector3(0.25f, 0.25f, 0.6f));

      // Act: Validate (the table stage gates the lamp's pose check).
      var result = Validate(map);

      // Assert: Reported on the type.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityTypeStackingInvalid, LilIssueSubject.EntityType(Stacking.Nightstand));
    }

    [Fact]
    public void Validate_SurfaceWithTwoFaces_ReportsStackingInvalid()
    {
      // Arrange: The nightstand's top offered for two faces.
      var map = Stacking.Create();
      map.EntityTypes[Stacking.Nightstand].Surfaces[0] = map.EntityTypes[Stacking.Nightstand].Surfaces[0] with { Face = EnRestFaces.Bottom | EnRestFaces.Top };

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported on the type.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityTypeStackingInvalid, LilIssueSubject.EntityType(Stacking.Nightstand));
    }

    [Fact]
    public void Validate_HoldOutsideTheBoxOrOnEntryZero_ReportsStackingInvalid()
    {
      // Arrange: Entry 0 with a hold, and one beside the lamp.
      var map = Stacking.Create();
      map.EntityTypes[0].Holds.Add(Vector3.Zero);
      map.EntityTypes[Stacking.Lamp].Holds.Add(new Vector3(0.2f, 0f, 0f));

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both reported.
      IssueAssert.OnlyCode(result, EnIssueCode.MapEntityTypeStackingInvalid, 2);
      IssueAssert.Contains(result, EnIssueCode.MapEntityTypeStackingInvalid, LilIssueSubject.EntityType(0));
      IssueAssert.Contains(result, EnIssueCode.MapEntityTypeStackingInvalid, LilIssueSubject.EntityType(Stacking.Lamp));
    }

    [Fact]
    public void Validate_EntryZeroWithRestFacesOrUndefinedBits_ReportsStackingInvalid()
    {
      // Arrange: Entry 0 with rest faces, and an undefined rest-face bit on the lamp.
      var map = Stacking.Create();
      map.EntityTypes[0].RestFaces = EnRestFaces.Bottom;
      map.EntityTypes[Stacking.Lamp].RestFaces = (EnRestFaces)0x80;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both reported.
      IssueAssert.OnlyCode(result, EnIssueCode.MapEntityTypeStackingInvalid, 2);
      IssueAssert.Contains(result, EnIssueCode.MapEntityTypeStackingInvalid, LilIssueSubject.EntityType(0));
      IssueAssert.Contains(result, EnIssueCode.MapEntityTypeStackingInvalid, LilIssueSubject.EntityType(Stacking.Lamp));
    }
  }
}
