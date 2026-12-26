using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Validator.MapValidatorFixtures;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Pins the exact messages of <see cref="MapValidator"/> issues whose text is assembled from field names (ids,
/// coordinates, table sizes), so that building names lazily cannot change what is reported. Each test breaks a
/// valid map once.
/// </summary>
public sealed class MapValidatorMessageTests
{
  #region Helpers

  /// <summary>The valid map of most tests (see <see cref="TestMaps.FullyPopulated"/>).</summary>
  private static LilMap ValidMap() => TestMaps.FullyPopulated.Create();

  /// <summary>
  /// Asserts that the issues of <paramref name="code"/> have exactly the expected messages, in order (issues of
  /// other codes are ignored, so a break may trip further rules).
  /// </summary>
  private static void AssertMessages(LilResult result, EnIssueCode code, params string[] expected)
  {
    // Assert: Issues of the code carry exactly these messages, in report order.
    var actual = result.Issues.Where(issue => issue.Code == code).Select(issue => issue.Message).ToArray();
    Assert.True(expected.SequenceEqual(actual),
      $"Messages of {code}:\nexpected:\n  {string.Join("\n  ", expected)}\nactual:\n  {string.Join("\n  ", actual)}\nall issues:\n{result.Summary()}");
  }

  #endregion

  /// <summary>Stage 2: object references and string ids.</summary>
  public sealed class ReferenceTests
  {
    [Fact]
    public void Validate_AreaSpaceMissing_NamesAreaField()
    {
      // Arrange: The kitchen names a space that does not exist.
      var map = ValidMap();
      map.Areas[TestMaps.FullyPopulated.Kitchen - 1].SpaceId = 9;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact message.
      AssertMessages(result, EnIssueCode.MapReferenceMissing, "Area 2 SpaceId 9 does not exist.");
    }

    [Fact]
    public void Validate_PortalEndInRemovedSpace_NamesPortalEndField()
    {
      // Arrange: The portal's To end lies in the removed space.
      var map = ValidMap();
      map.Portals[0].To = map.Portals[0].To with { SpaceId = TestMaps.FullyPopulated.RemovedSpace };

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact message.
      AssertMessages(result, EnIssueCode.MapReferenceRemoved, "Portal 1 To.SpaceId 2 names a removed object.");
    }

    [Fact]
    public void Validate_PieceSourceRemoved_NamesPieceByIndex()
    {
      // Arrange: Piece 2 comes from the removed window.
      var map = ValidMap();
      var removed = map.Openings.Single(opening => opening.Removed).Id;
      map.Pieces[2].Source = new LilPieceSource(EnPieceSource.Opening, null, null, removed);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact message.
      AssertMessages(result, EnIssueCode.MapReferenceRemoved, $"Piece at index 2 Source.Id {removed} names a removed object.");
    }

    [Fact]
    public void Validate_ObjectLinkEndMissing_NamesLinkEnd()
    {
      // Arrange: Link 1's B end names an entity that does not exist.
      var map = ValidMap();
      map.ObjectLinks[0].B = new LilMapObjectRef(EnMapObjectKind.Entity, 99);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact message.
      AssertMessages(result, EnIssueCode.MapReferenceMissing, "Object link 1 B 99 does not exist.");
    }

    [Fact]
    public void Validate_StringIdsOutOfRange_NameTableKeyAndAreaTag()
    {
      // Arrange: Boundary type 1's key and a new last tag of area 1 lie past the string table.
      var map = ValidMap();
      var count = map.Strings.Count;
      map.BoundaryTypes[1].Key = count;
      map.Areas[0].Tags.Add(count + 1);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact messages, table keys first.
      AssertMessages(result, EnIssueCode.MapStringIdOutOfRange,
        $"Boundary type 1 Key {count} lies outside the string table ({count} entries).",
        $"Area 1 Tags {count + 1} lies outside the string table ({count} entries).");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Validate_PieceFinishOutOfRange_NamesMaterial(int number)
    {
      // Arrange: One of piece 0's materials is past the finish table.
      var map = ValidMap();
      var bad = (ushort)map.Finishes.Count;
      map.Pieces[0].Materials =
        number switch { 0 => new LilPieceMaterials(bad, 0, 0), 1 => new LilPieceMaterials(0, bad, 0), _ => new LilPieceMaterials(0, 0, bad) };

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact message.
      AssertMessages(result, EnIssueCode.MapTableIndexOutOfRange, $"Piece at index 0 has Materials.M{number} {bad}; the finish table has {bad} entries.");
    }
  }

  /// <summary>Stage 2: table indices and ids in the grids.</summary>
  public sealed class GridReferenceTests
  {
    [Fact]
    public void Validate_CellMaterialAndFeatureBad_NameCell()
    {
      // Arrange: A solid cell with a material past the table, a feature cell naming no feature.
      var map = ValidMap();
      var finishCount = (ushort)map.Finishes.Count;
      map.Spaces[0].WriteCell(new LilPoint(5, 5, 5), LilCell.Solid(finishCount));
      map.Spaces[0].WriteCell(new LilPoint(6, 5, 5), LilCell.OfFeature(99));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact messages.
      AssertMessages(result, EnIssueCode.MapTableIndexOutOfRange,
        $"Cell (5, 5, 5) of space 1 has Material {finishCount}; the finish table has {finishCount} entries.");
      AssertMessages(result, EnIssueCode.MapGridReferenceMissing, "Cell (6, 5, 5) of space 1 Feature 99 does not exist.");
    }

    [Theory]
    [InlineData("BoundaryType")]
    [InlineData("FinishA")]
    [InlineData("FinishB")]
    [InlineData("Opening")]
    public void Validate_OneFaceEntryBad_ReportedAlone(string field)
    {
      // Arrange: A face whose only bad entry is the given one.
      var map = ValidMap();
      var boundaryCount = (ushort)map.BoundaryTypes.Count;
      var finishCount = (ushort)map.Finishes.Count;
      var face = field switch
      {
        "BoundaryType" => new LilFace(boundaryCount, 0, 0, 0),
        "FinishA" => new LilFace(0, finishCount, 0, 0),
        "FinishB" => new LilFace(0, 0, finishCount, 0),
        _ => new LilFace(0, 0, 0, 99),
      };
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(5, 5, 5), EnDimension.Y), face);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exactly that entry is reported.
      var expected = field switch
      {
        "BoundaryType" => $"Face ((5, 5, 5), Y) of space 1 has BoundaryType {boundaryCount}; the boundary type table has {boundaryCount} entries.",
        "Opening" => "Face ((5, 5, 5), Y) of space 1 Opening 99 does not exist.",
        _ => $"Face ((5, 5, 5), Y) of space 1 has {field} {finishCount}; the finish table has {finishCount} entries.",
      };
      var issue = Assert.Single(result.Issues);
      Assert.True(issue.Message == expected, $"Expected \"{expected}\", got:\n{result.Summary()}");
    }

    [Fact]
    public void Validate_FaceEntriesBad_NameFace()
    {
      // Arrange: One face with every table index past its table and a missing opening.
      var map = ValidMap();
      var boundaryCount = (ushort)map.BoundaryTypes.Count;
      var finishCount = (ushort)map.Finishes.Count;
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(5, 5, 5), EnDimension.Y), new LilFace(boundaryCount, finishCount, finishCount, 99));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact messages, in field order.
      AssertMessages(result, EnIssueCode.MapTableIndexOutOfRange,
        $"Face ((5, 5, 5), Y) of space 1 has BoundaryType {boundaryCount}; the boundary type table has {boundaryCount} entries.",
        $"Face ((5, 5, 5), Y) of space 1 has FinishA {finishCount}; the finish table has {finishCount} entries.",
        $"Face ((5, 5, 5), Y) of space 1 has FinishB {finishCount}; the finish table has {finishCount} entries.");
      AssertMessages(result, EnIssueCode.MapGridReferenceMissing, "Face ((5, 5, 5), Y) of space 1 Opening 99 does not exist.");
    }

    [Fact]
    public void Validate_FaceOpeningRemoved_NamesFaceAndOpening()
    {
      // Arrange: A face carries the removed window.
      var map = ValidMap();
      var removed = map.Openings.Single(opening => opening.Removed).Id;
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(5, 5, 5), EnDimension.Y), new LilFace(0, 0, 0, removed));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact message and subjects.
      var issue = IssueAssert.SingleIssue(result, EnIssueCode.MapGridReferenceRemoved,
        LilIssueSubject.Face(1, new LilFaceRef(new LilPoint(5, 5, 5), EnDimension.Y)), LilIssueSubject.Opening(removed));
      Assert.Equal($"Face ((5, 5, 5), Y) of space 1 Opening {removed} names a removed object.", issue.Message);
    }

    [Fact]
    public void Validate_OwnersBad_NameCell()
    {
      // Arrange: One cell owned by a missing area, a later one by the removed area.
      var map = ValidMap();
      map.Spaces[0].WriteOwner(new LilPoint(5, 5, 5), 99);
      map.Spaces[0].WriteOwner(new LilPoint(6, 5, 5), TestMaps.FullyPopulated.RemovedArea);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact messages.
      AssertMessages(result, EnIssueCode.MapGridReferenceMissing, "Owner of cell (5, 5, 5) of space 1 99 does not exist.");
      AssertMessages(result, EnIssueCode.MapGridReferenceRemoved, "Owner of cell (6, 5, 5) of space 1 5 names a removed object.");
    }
  }

  /// <summary>Stage 3: values, enums, faces, ownership and tables.</summary>
  public sealed class GeometryAndObjectTests
  {
    [Fact]
    public void Validate_FloatsBad_NameEntityAndPieceFields()
    {
      // Arrange: Entity 1's position is not finite, piece 0's rotation is not unit and its scale not finite.
      var map = ValidMap();
      var position = new Vector3(float.NaN, 0, 0);
      var rotation = new Quaternion(0, 0, 0, 2);
      var scale = new Vector3(1, float.PositiveInfinity, 1);
      map.Entities[0].Position = position;
      map.Pieces[0].Rotation = rotation;
      map.Pieces[0].Scale = scale;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact messages.
      AssertMessages(result, EnIssueCode.MapFloatNotFinite,
        Invariant($"Entity 1 Position {position} is not finite."), Invariant($"Piece 0 Scale {scale} is not finite."));
      AssertMessages(result, EnIssueCode.MapRotationNotUnit, "Piece 0 Rotation {X:0 Y:0 Z:0 W:2} has length 2; rotations are unit quaternions.");
    }

    [Fact]
    public void Validate_EnumsUndefined_NameFields()
    {
      // Arrange: The doorway's kind and first lock type, and piece 0's source kind, are undefined.
      var map = ValidMap();
      var door = map.Openings.First(opening => !opening.Removed && opening.Locks.Count > 0);
      door.Kind = (EnOpeningKind)200;
      door.Locks[0] = door.Locks[0] with { Type = (EnConditionType)201 };
      map.Pieces[0].Source = map.Pieces[0].Source with { Kind = (EnPieceSource)202 };

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact messages, in check order (openings before pieces).
      AssertMessages(result, EnIssueCode.MapEnumUndefined,
        $"Opening {door.Id} Kind 200 is not a defined EnOpeningKind.",
        $"Opening {door.Id} lock 0 Type 201 is not a defined EnConditionType.",
        "Piece 0 Source.Kind 202 is not a defined EnPieceSource.");
    }

    [Fact]
    public void Validate_AreaTagsRepeated_NamesList()
    {
      // Arrange: Area 1 repeats its last tag.
      var map = ValidMap();
      var tags = map.Areas[0].Tags;
      tags.Add(tags[^1]);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact message.
      AssertMessages(result, EnIssueCode.MapIdListNotAscending,
        $"Area 1 Tags: {tags[^1]} does not follow {tags[^1]}; the list is sorted, without repeats.");
    }

    [Fact]
    public void Validate_FaceRulesBroken_NameFace()
    {
      // Arrange: A slab on an X face of the house's wall; an open face with a finish inside the house.
      var map = TestMaps.Annexed.Create();
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(4, 0, 0), EnDimension.X), new LilFace(TestMaps.Annexed.Slab, 1, 0, 0));
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(2, 2, 0), EnDimension.Y), new LilFace(0, 1, 0, 0));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact messages.
      AssertMessages(result, EnIssueCode.MapFaceBoundaryAxisMismatch,
        "Face ((4, 0, 0), X) of space 1 has a Slab boundary (type 2), which does not fit axis X.");
      AssertMessages(result, EnIssueCode.MapFaceOpenFinishes, "Face ((2, 2, 0), Y) of space 1 has no boundary but finishes 1/0.");
    }

    [Fact]
    public void Validate_OwnersNotLiveLeaves_OneIssuePerOwnerNamingFirstCell()
    {
      // Arrange: Cells of the hall go to the expanded root (twice) and to the annex of space 3.
      var map = ValidMap();
      map.Spaces[0].WriteOwner(new LilPoint(1, 0, 0), TestMaps.FullyPopulated.Flat);
      map.Spaces[0].WriteOwner(new LilPoint(2, 0, 0), TestMaps.FullyPopulated.Flat);
      map.Spaces[0].WriteOwner(new LilPoint(3, 0, 0), TestMaps.FullyPopulated.Annex);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: One issue per owner, naming its first cell in scan order.
      AssertMessages(result, EnIssueCode.MapOwnerNotLiveLeaf,
        "Cell (1, 0, 0) of space 1 is owned by area 1, which is not a leaf.",
        "Cell (3, 0, 0) of space 1 is owned by area 6, which lies in space 3.");
    }

    [Fact]
    public void Validate_OwnerSoundInEarlierSpace_StillReportedInLaterSpace()
    {
      // Arrange: The hall (space 1) owns the last cell scanned in space 1 and a cell of space 3 scanned before the annex's cells.
      var map = ValidMap();
      map.Spaces[0].WriteOwner(new LilPoint(200, 200, 50), TestMaps.FullyPopulated.Hall);
      map.Spaces[TestMaps.FullyPopulated.AnnexSpace - 1].WriteOwner(new LilPoint(0, 0, 0), TestMaps.FullyPopulated.Hall);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Sound in space 1, reported in space 3.
      AssertMessages(result, EnIssueCode.MapOwnerNotLiveLeaf, "Cell (0, 0, 0) of space 3 is owned by area 3, which lies in space 1.");
    }

    [Fact]
    public void Validate_StringRepeated_NamesBothEntries()
    {
      // Arrange: A new last string repeats string 1.
      var map = ValidMap();
      map.Strings.Add(map.Strings[1]);
      var index = map.Strings.Count - 1;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Exact message.
      AssertMessages(result, EnIssueCode.MapStringDuplicate, $"String {index} \"{map.Strings[1]}\" repeats string 1.");
    }
  }
}
