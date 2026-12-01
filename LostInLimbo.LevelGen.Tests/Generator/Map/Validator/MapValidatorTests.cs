using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Tests <see cref="MapValidator"/> and the shared <see cref="MapIntegrity"/> checks: one test per
/// fundamental and reference check on hand-made broken maps, stage gating, the issue cap,
/// cancellation and the editor's throwing entry point.
/// </summary>
public sealed class MapValidatorTests
{
  #region Helpers

  /// <summary>Face rect used by the sound map's portal.</summary>
  private static readonly LilFaceRect PortalRect = new(EnDimension.X, 0, 0, 0, 1, 2);

  /// <summary>
  /// A small map that passes stages 1 and 2: one of every object, each referencing live objects, a
  /// string, a boundary type and a finish.
  /// </summary>
  private static LilMap SoundMap()
  {
    var map = new LilMap();
    map.Strings.Add("key"); // 1
    map.BoundaryTypes.Add(new LilBoundaryType { Id = 1, Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.2f, Key = 1 });
    map.Finishes.Add(new LilFinish { Id = 1, Key = 1 });
    map.Spaces.Add(new LilSpace { Id = 1 });
    map.Areas.Add(new LilMapArea { Id = 1, SpaceId = 1, ChildIds = [2], Tags = [1], State = EnAreaState.Expanded });
    map.Areas.Add(new LilMapArea { Id = 2, ParentId = 1, Depth = 1, SpaceId = 1 });
    map.Openings.Add(new LilOpening { Id = 1, SpaceId = 1 });
    map.Features.Add(new LilFeature { Id = 1, SpaceId = 1 });
    map.Passages.Add(new LilPassage { Id = 1, AreaA = 1, AreaB = 2, OpeningIds = [1], FeatureIds = [1], PortalIds = [1] });
    map.Portals.Add(new LilPortal { Id = 1, From = new LilPortalEnd(1, PortalRect, EnFaceSide.A), To = new LilPortalEnd(1, PortalRect, EnFaceSide.B) });
    map.Entities.Add(new LilEntity { Id = 1, SpaceId = 1, Key = 1 });
    map.Pieces.Add(new LilPiece { AssetKey = 1, SpaceId = 1, Source = new LilPieceSource(EnPieceSource.Entity, null, null, 1) });
    return map;
  }

  /// <summary>Validates with the default options (cap 20).</summary>
  private static LilResult Validate(LilMap? map) => new MapValidator(map, CnfValidMapOpt.Default).Validate();

  /// <summary>Asserts the result failed with exactly one issue, of the given code and subjects.</summary>
  private static LilIssue AssertSingleIssue(LilResult result, EnIssueCode code, params LilIssueSubject[] subjects)
  {
    Assert.False(result.Success);
    var issue = Assert.Single(result.Issues);
    Assert.Equal(code, issue.Code);
    Assert.Equal(subjects, issue.Subjects);
    return issue;
  }

  /// <summary>
  /// Asserts there is no stage 1 or 2 issue (codes below the geometry range). Stage 3 may still report
  /// what the sound map lacks (an opening without faces, a feature without cells).
  /// </summary>
  private static void AssertNoIntegrityIssues(LilResult result) =>
    Assert.DoesNotContain(result.Issues, issue => issue.Code < EnIssueCode.MapStringZeroNotEmpty);

  #endregion

  /// <summary>Stage 1: fundamentals.</summary>
  public sealed class FundamentalsTests
  {
    [Fact]
    public void Validate_NullMap_ReportsMapNull()
    {
      // Act: Validate a missing map.
      var result = Validate(null);

      // Assert: One issue without subjects.
      AssertSingleIssue(result, EnIssueCode.MapNull);
    }

    [Fact]
    public void Validate_NullTopLevelList_ReportsMapListNull()
    {
      // Arrange: A map without an entity list.
      var map = SoundMap();
      map.Entities = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The list is named in the message.
      Assert.Contains("Entities", AssertSingleIssue(result, EnIssueCode.MapListNull).Message);
    }

    [Fact]
    public void Validate_NullNestedList_ReportsMapListNullOnItsObject()
    {
      // Arrange: An area without a tag list.
      var map = SoundMap();
      map.Areas[1].Tags = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The area is the subject.
      AssertSingleIssue(result, EnIssueCode.MapListNull, LilIssueSubject.Area(2));
    }

    [Fact]
    public void Validate_NullObjectEntry_ReportsMapEntryNull()
    {
      // Arrange: A null second area.
      var map = SoundMap();
      map.Areas[1] = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The position is the subject (id = index + 1).
      AssertSingleIssue(result, EnIssueCode.MapEntryNull, LilIssueSubject.Area(2));
    }

    [Fact]
    public void Validate_NullString_ReportsMapEntryNull()
    {
      // Arrange: A null string.
      var map = SoundMap();
      map.Strings[1] = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The string index is the subject.
      AssertSingleIssue(result, EnIssueCode.MapEntryNull, LilIssueSubject.String(1));
    }

    [Fact]
    public void Validate_NullLock_ReportsMapEntryNullOnItsOpening()
    {
      // Arrange: An opening with a null lock.
      var map = SoundMap();
      map.Openings[0].Locks.Add(null!);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The opening is the subject.
      AssertSingleIssue(result, EnIssueCode.MapEntryNull, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void Validate_ObjectIdNotIndexPlusOne_ReportsMapIdNotDense()
    {
      // Arrange: The second area claims id 5.
      var map = SoundMap();
      map.Areas[1].Id = 5;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The expected id is the subject.
      AssertSingleIssue(result, EnIssueCode.MapIdNotDense, LilIssueSubject.Area(2));
    }

    [Fact]
    public void Validate_TableIdNotIndex_ReportsMapIdNotDense()
    {
      // Arrange: The finish at index 1 claims id 0.
      var map = SoundMap();
      map.Finishes[1].Id = 0;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The table index is the subject.
      AssertSingleIssue(result, EnIssueCode.MapIdNotDense, LilIssueSubject.Finish(1));
    }

    [Fact]
    public void Validate_TableOverMaximum_ReportsMapTableTooLarge()
    {
      // Arrange: One finish more than the table may hold, each with a valid id and key.
      var map = new LilMap();
      for (var index = 1; index <= LilMap.MaxTableCount; index++) map.Finishes.Add(new LilFinish { Id = (ushort)index });
      Assert.Equal(LilMap.MaxTableCount + 1, map.Finishes.Count);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Reported once, without subjects (the ushort ids wrap, so dense-id issues are expected too).
      Assert.Single(result.Issues, issue => issue.Code == EnIssueCode.MapTableTooLarge);
    }

    [Fact]
    public void Validate_ChunkKeyOutOfLimits_ReportsSpaceAndChunkBox()
    {
      // Arrange: An owner chunk just beyond the top key on X (only reachable through the internal grid).
      var map = SoundMap();
      var key = new LilPoint(ChunkAddressing.MaxKeyXY + 1, 0, 0);
      map.Spaces[0].Owners.GetOrCreate(key);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The space and the chunk's cells are the subjects.
      var box = new LilBox(ChunkAddressing.OriginOf(key), new LilPoint(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY, ChunkAddressing.ChunkSizeZ));
      AssertSingleIssue(result, EnIssueCode.MapChunkKeyOutOfLimits, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, box));
    }

    [Fact]
    public void Validate_ChunkAtTopKey_IsNotAFundamentalIssue()
    {
      // Arrange: A face on the top plane allocates a chunk at the top key on Z.
      var map = SoundMap();
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(0, 0, CoordinateLimits.MaxCoordinate), EnDimension.Z), new LilFace(1, 0, 0, 0));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The top key is within the key range.
      AssertNoIntegrityIssues(result);
    }
  }

  /// <summary>Stage 2: references.</summary>
  public sealed class ReferenceTests
  {
    [Fact]
    public void Validate_MissingRequiredSpace_ReportsMapReferenceMissing()
    {
      // Arrange: An opening with no space.
      var map = SoundMap();
      map.Openings[0].SpaceId = 0;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The opening is the subject; the field is named.
      Assert.Contains("SpaceId", AssertSingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Opening(1)).Message);
    }

    [Fact]
    public void Validate_ReferenceBeyondList_ReportsMapReferenceMissing()
    {
      // Arrange: An entity in space 7 of a one-space map.
      var map = SoundMap();
      map.Entities[0].SpaceId = 7;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The entity is the subject.
      AssertSingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Entity(1));
    }

    [Fact]
    public void Validate_ParentRemoved_ReportsMapReferenceRemoved()
    {
      // Arrange: The parent of a live area is a tombstone.
      var map = SoundMap();
      map.Areas[0].Removed = true;
      map.Passages[0].AreaA = 2; // keep the passage off the tombstone
      map.Passages[0].AreaB = 2;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The child and the removed parent are the subjects.
      AssertSingleIssue(result, EnIssueCode.MapReferenceRemoved, LilIssueSubject.Area(2), LilIssueSubject.Area(1));
    }

    [Fact]
    public void Validate_RemovedChildInChildIds_IsAllowed()
    {
      // Arrange: The child is a tombstone that its parent still lists.
      var map = SoundMap();
      map.Areas[1].Removed = true;
      map.Passages[0].AreaB = 1;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: No reference issue.
      AssertNoIntegrityIssues(result);
    }

    [Fact]
    public void Validate_RemovedAreaWithMissingParent_ReportsMapReferenceMissing()
    {
      // Arrange: A removed area whose parent does not exist.
      var map = SoundMap();
      map.Areas.Add(new LilMapArea { Id = 3, Removed = true, ParentId = 9, SpaceId = 1 });

      // Act: Validate it.
      var result = Validate(map);

      // Assert: A tombstone's parent is still checked.
      AssertSingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Area(3));
    }

    [Fact]
    public void Validate_RemovedObjectWithBadReferences_IsNotChecked()
    {
      // Arrange: A removed opening in a missing space, on a missing passage.
      var map = SoundMap();
      map.Openings.Add(new LilOpening { Id = 2, Removed = true, SpaceId = 9, PassageId = 9 });

      // Act: Validate it.
      var result = Validate(map);

      // Assert: References held by tombstones are not checked.
      AssertNoIntegrityIssues(result);
    }

    [Theory]
    [InlineData("OpeningIds")]
    [InlineData("FeatureIds")]
    [InlineData("PortalIds")]
    public void Validate_PassageListNamesMissingObject_ReportsMapReferenceMissing(string list)
    {
      // Arrange: A passage list naming id 4, which does not exist.
      var map = SoundMap();
      var passage = map.Passages[0];
      (list switch { "OpeningIds" => passage.OpeningIds, "FeatureIds" => passage.FeatureIds, _ => passage.PortalIds }).Add(4);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The passage is the subject and the list is named.
      Assert.Contains(list, AssertSingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Passage(1)).Message);
    }

    [Fact]
    public void Validate_PassageAreaRemoved_ReportsMapReferenceRemoved()
    {
      // Arrange: A second space-1 area, removed, named by the passage.
      var map = SoundMap();
      map.Areas.Add(new LilMapArea { Id = 3, Removed = true, SpaceId = 1 });
      map.Passages[0].AreaB = 3;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The passage and the removed area are the subjects.
      AssertSingleIssue(result, EnIssueCode.MapReferenceRemoved, LilIssueSubject.Passage(1), LilIssueSubject.Area(3));
    }

    [Fact]
    public void Validate_PortalEndInRemovedSpace_ReportsMapReferenceRemoved()
    {
      // Arrange: The portal's To end lies in a removed space.
      var map = SoundMap();
      map.Spaces.Add(new LilSpace { Id = 2, Removed = true });
      map.Portals[0].To = new LilPortalEnd(2, PortalRect, EnFaceSide.B);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The portal and the space are the subjects.
      Assert.Contains("To.SpaceId", AssertSingleIssue(result, EnIssueCode.MapReferenceRemoved, LilIssueSubject.Portal(1), LilIssueSubject.Space(2)).Message);
    }

    [Fact]
    public void Validate_PieceSourceRemoved_ReportsMapReferenceRemoved()
    {
      // Arrange: The entity the piece comes from is a tombstone.
      var map = SoundMap();
      map.Entities[0].Removed = true;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The piece (by index) and the entity are the subjects.
      AssertSingleIssue(result, EnIssueCode.MapReferenceRemoved, LilIssueSubject.Piece(0), LilIssueSubject.Entity(1));
    }

    [Fact]
    public void Validate_PieceSourceWithoutObject_IsNotChecked()
    {
      // Arrange: A cells-sourced piece with a stray id (whether the source matches its kind is a structural check).
      var map = SoundMap();
      map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(default), null, 9);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: No reference issue.
      AssertNoIntegrityIssues(result);
    }

    [Fact]
    public void Validate_AreaTagOutOfRange_ReportsMapStringIdOutOfRange()
    {
      // Arrange: A tag beyond the string table.
      var map = SoundMap();
      map.Areas[0].Tags.Add(2);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The area is the subject.
      AssertSingleIssue(result, EnIssueCode.MapStringIdOutOfRange, LilIssueSubject.Area(1));
    }

    [Fact]
    public void Validate_TableKeyOutOfRange_ReportsMapStringIdOutOfRange()
    {
      // Arrange: A negative boundary type key.
      var map = SoundMap();
      map.BoundaryTypes[1].Key = -1;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The table entry is the subject.
      AssertSingleIssue(result, EnIssueCode.MapStringIdOutOfRange, LilIssueSubject.BoundaryType(1));
    }

    [Fact]
    public void Validate_CellMaterialOutOfRange_ReportsMapTableIndexOutOfRange()
    {
      // Arrange: A solid cell with finish 2 in a two-entry table.
      var map = SoundMap();
      var cell = new LilPoint(-1, -1, -1);
      map.Spaces[0].WriteCell(cell, LilCell.Solid(2));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The cell is the subject.
      AssertSingleIssue(result, EnIssueCode.MapTableIndexOutOfRange, LilIssueSubject.Cell(1, cell));
    }

    [Fact]
    public void Validate_FaceIndicesOutOfRange_ReportsEachOnTheFace()
    {
      // Arrange: A face with a bad boundary type and a bad finish B.
      var map = SoundMap();
      var face = new LilFaceRef(new LilPoint(3, -4, 2), EnDimension.Y);
      map.Spaces[0].WriteFace(face, new LilFace(2, 0, 5, 0));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Two issues, both on the face.
      Assert.Equal(2, result.Issues.Count);
      Assert.All(result.Issues, issue =>
      {
        Assert.Equal(EnIssueCode.MapTableIndexOutOfRange, issue.Code);
        Assert.Equal([LilIssueSubject.Face(1, face)], issue.Subjects);
      });
    }

    [Fact]
    public void Validate_CellFeatureMissing_ReportsMapGridReferenceMissing()
    {
      // Arrange: A cell of feature 3, which does not exist.
      var map = SoundMap();
      var cell = new LilPoint(0, 0, 0);
      map.Spaces[0].WriteCell(cell, LilCell.OfFeature(3));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The cell is the subject.
      AssertSingleIssue(result, EnIssueCode.MapGridReferenceMissing, LilIssueSubject.Cell(1, cell));
    }

    [Fact]
    public void Validate_FaceOpeningRemoved_ReportsMapGridReferenceRemoved()
    {
      // Arrange: A face cut by a removed opening.
      var map = SoundMap();
      map.Openings.Add(new LilOpening { Id = 2, Removed = true, SpaceId = 1 });
      var face = new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X);
      map.Spaces[0].WriteFace(face, new LilFace(1, 0, 0, 2));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The face and the opening are the subjects.
      AssertSingleIssue(result, EnIssueCode.MapGridReferenceRemoved, LilIssueSubject.Face(1, face), LilIssueSubject.Opening(2));
    }

    [Fact]
    public void Validate_OwnerRemoved_ReportsMapGridReferenceRemoved()
    {
      // Arrange: A cell owned by a removed area.
      var map = SoundMap();
      map.Areas.Add(new LilMapArea { Id = 3, Removed = true, SpaceId = 1 });
      var cell = new LilPoint(20, -20, 5);
      map.Spaces[0].WriteOwner(cell, 3);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The cell and the area are the subjects.
      AssertSingleIssue(result, EnIssueCode.MapGridReferenceRemoved, LilIssueSubject.Cell(1, cell), LilIssueSubject.Area(3));
    }

    [Fact]
    public void Validate_BadOwnerInRemovedSpace_IsReported()
    {
      // Arrange: A removed space whose grid still names a missing area.
      var map = SoundMap();
      var removed = new LilSpace { Id = 2, Removed = true };
      removed.WriteOwner(new LilPoint(1, 1, 1), 9);
      map.Spaces.Add(removed);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Grids of removed spaces are checked too.
      AssertSingleIssue(result, EnIssueCode.MapGridReferenceMissing, LilIssueSubject.Cell(2, new LilPoint(1, 1, 1)));
    }
  }

  /// <summary>Stage gating, the cap and determinism.</summary>
  public sealed class GatingTests
  {
    [Fact]
    public void Validate_SoundMapEmptyMapAndFixture_ReportNoStage1Or2Issues()
    {
      // Act: Validate three maps that pass stages 1 and 2.
      LilResult[] results = [Validate(SoundMap()), Validate(new LilMap()), Validate(MapFixture.CreateFullyPopulated())];

      // Assert: No fundamental or reference issue; the empty map has none at all.
      Assert.All(results, AssertNoIntegrityIssues);
      Assert.Empty(results[1].Issues);
    }

    [Fact]
    public void Validate_FundamentalError_SkipsReferenceStage()
    {
      // Arrange: A non-dense id and a bad reference.
      var map = SoundMap();
      map.Features[0].Id = 7;
      map.Entities[0].SpaceId = 9;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Only the stage 1 issue is reported.
      AssertSingleIssue(result, EnIssueCode.MapIdNotDense, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void Validate_WithCap_KeepsCapIssuesPlusOneSummary()
    {
      // Arrange: Five cells owned by a missing area, cap 2.
      var map = SoundMap();
      for (var x = 0; x < 5; x++) map.Spaces[0].WriteOwner(new LilPoint(x, 0, 0), 9);
      var options = CnfValidMapOpt.Default with { MaxIssuesPerCode = 2 };

      // Act: Validate it.
      var result = new MapValidator(map, options).Validate();

      // Assert: The first two cells in scan order, then a summary without subjects.
      Assert.Equal(3, result.Issues.Count);
      Assert.Equal([LilIssueSubject.Cell(1, new LilPoint(0, 0, 0))], result.Issues[0].Subjects);
      Assert.Equal([LilIssueSubject.Cell(1, new LilPoint(1, 0, 0))], result.Issues[1].Subjects);
      Assert.Empty(result.Issues[2].Subjects);
      Assert.All(result.Issues, issue => Assert.Equal(EnIssueCode.MapGridReferenceMissing, issue.Code));
    }

    [Fact]
    public void Validate_RepeatedRuns_GiveIdenticalResults()
    {
      // Arrange: A map with issues in several codes.
      var map = SoundMap();
      map.Entities[0].SpaceId = 9;
      map.Areas[0].Tags.Add(99);
      map.Spaces[0].WriteOwner(new LilPoint(-3, 2, 1), 9);

      // Act: Validate it twice.
      var first = Validate(map);
      var second = Validate(map);

      // Assert: Same issues in the same order.
      Assert.Equal(3, first.Issues.Count);
      Assert.Equal(first, second);
    }
  }

  /// <summary>Cancellation between stages.</summary>
  public sealed class CancellationTests
  {
    [Fact]
    public void Validate_WithCancelledToken_Throws()
    {
      // Arrange: An already cancelled token.
      using var source = new CancellationTokenSource();
      source.Cancel();

      // Act/Assert: Cancelled before any check.
      Assert.ThrowsAny<OperationCanceledException>(() => new MapValidator(SoundMap(), CnfValidMapOpt.Default).Validate(source.Token));
    }

    [Fact]
    public void Validate_CancelledAfterFirstStage_StopsBeforeSecond()
    {
      // Arrange: A hook that records stages and cancels after the first.
      using var source = new CancellationTokenSource();
      var stages = new List<int>();
      var validator = new MapValidator(SoundMap(), CnfValidMapOpt.Default)
      {
        AfterStageHook = stage =>
        {
          stages.Add(stage);
          source.Cancel();
        },
      };

      // Act/Assert: The next stage observes the cancellation.
      Assert.ThrowsAny<OperationCanceledException>(() => validator.Validate(source.Token));
      Assert.Equal([1], stages);
    }

    [Fact]
    public void Validate_WithLiveToken_GivesSameResultAsNone()
    {
      // Arrange: A broken map and a live token.
      var map = SoundMap();
      map.Spaces[0].WriteOwner(new LilPoint(0, 0, 0), 9);
      using var source = new CancellationTokenSource();
      var stages = new List<int>();
      var validator = new MapValidator(map, CnfValidMapOpt.Default) { AfterStageHook = stages.Add };

      // Act: Validate with and without the token.
      var withToken = validator.Validate(source.Token);
      var withoutToken = Validate(map);

      // Assert: Same result; both stages ran.
      Assert.Equal(withoutToken, withToken);
      Assert.Equal([1, 2], stages);
    }
  }

  /// <summary><see cref="MapIntegrity.ThrowIfBroken"/>, the editor's entry point.</summary>
  public sealed class ThrowIfBrokenTests
  {
    [Fact]
    public void ThrowIfBroken_SoundMap_DoesNotThrow()
    {
      // Act/Assert: The sound map and the fixture pass.
      MapIntegrity.ThrowIfBroken(SoundMap(), "map");
      MapIntegrity.ThrowIfBroken(MapFixture.CreateFullyPopulated(), "map");
    }

    [Fact]
    public void ThrowIfBroken_BadReference_ThrowsWithFirstIssue()
    {
      // Arrange: Two bad owners; the first in scan order is reported.
      var map = SoundMap();
      map.Spaces[0].WriteOwner(new LilPoint(1, 0, 0), 9);
      map.Spaces[0].WriteOwner(new LilPoint(0, 0, 0), 8);

      // Act: Check it.
      var exception = Assert.Throws<ArgumentException>(() => MapIntegrity.ThrowIfBroken(map, "map"));

      // Assert: Parameter name and the first issue's message.
      Assert.Equal("map", exception.ParamName);
      Assert.Contains("Owner of cell (0, 0, 0)", exception.Message);
      Assert.Contains("LevelMapValidation", exception.Message);
    }

    [Fact]
    public void ThrowIfBroken_FundamentalError_ReportsItInsteadOfReferences()
    {
      // Arrange: A bad reference and a null list.
      var map = SoundMap();
      map.Entities[0].SpaceId = 9;
      map.Pieces = null!;

      // Act: Check it.
      var exception = Assert.Throws<ArgumentException>(() => MapIntegrity.ThrowIfBroken(map, "map"));

      // Assert: The fundamental issue is reported; references were not checked.
      Assert.Contains("Pieces", exception.Message);
    }

    [Fact]
    public void ThrowIfBroken_NullMap_Throws()
    {
      // Act/Assert: A missing map is broken.
      Assert.Equal("map", Assert.Throws<ArgumentException>(() => MapIntegrity.ThrowIfBroken(null, "map")).ParamName);
    }
  }
}
