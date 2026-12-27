using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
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
/// Tests <see cref="MapValidator"/> and the shared <see cref="MapIntegrity"/> checks: one test per
/// fundamental and reference check, each breaking the valid fully populated map once, stage gating, the issue cap,
/// cancellation and the editor's throwing entry point.
/// </summary>
public sealed class MapValidatorTests
{
  #region Helpers

  /// <summary>The valid map every test starts from: every object kind, tombstones included (see <see cref="TestMaps.FullyPopulated"/>).</summary>
  private static LilMap ValidMap() => TestMaps.FullyPopulated.Create();

  /// <summary>
  /// Asserts there is no stage 1 or 2 issue (codes below the geometry range), for changes that are sound
  /// references but break a stage 3 rule.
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
      IssueAssert.SingleIssue(result, EnIssueCode.MapNull);
    }

    [Fact]
    public void Validate_NullTopLevelList_ReportsMapListNull()
    {
      // Arrange: A map without an entity list.
      var map = ValidMap();
      map.Entities = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The list is named in the message.
      Assert.Contains("Entities", IssueAssert.SingleIssue(result, EnIssueCode.MapListNull).Message);
    }

    [Fact]
    public void Validate_NullNestedList_ReportsMapListNullOnItsObject()
    {
      // Arrange: An area without a tag list.
      var map = ValidMap();
      map.Areas[1].Tags = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The area is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapListNull, LilIssueSubject.Area(2));
    }

    [Fact]
    public void Validate_NullObjectEntry_ReportsMapEntryNull()
    {
      // Arrange: A null second area.
      var map = ValidMap();
      map.Areas[1] = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The position is the subject (id = index + 1).
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntryNull, LilIssueSubject.Area(2));
    }

    [Fact]
    public void Validate_NullString_ReportsMapEntryNull()
    {
      // Arrange: A null string.
      var map = ValidMap();
      map.Strings[1] = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The string index is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntryNull, LilIssueSubject.String(1));
    }

    [Fact]
    public void Validate_NullLock_ReportsMapEntryNullOnItsOpening()
    {
      // Arrange: An opening with a null lock.
      var map = ValidMap();
      map.Openings[0].Locks.Add(null!);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The opening is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntryNull, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void Validate_ObjectIdNotIndexPlusOne_ReportsMapIdNotDense()
    {
      // Arrange: The second area claims id 5.
      var map = ValidMap();
      map.Areas[1].Id = 5;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The expected id is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapIdNotDense, LilIssueSubject.Area(2));
    }

    [Fact]
    public void Validate_TableIdNotIndex_ReportsMapIdNotDense()
    {
      // Arrange: The finish at index 1 claims id 0.
      var map = ValidMap();
      map.Finishes[1].Id = 0;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The table index is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapIdNotDense, LilIssueSubject.Finish(1));
    }

    /// <summary>One way to break a map, and the issue it gives.</summary>
    private sealed record Fault(EnIssueCode Code, LilIssueSubject? Subject, Action<LilMap> Break);

    /// <summary>
    /// Faults of every list, entry and id the fundamentals cover, by name. The tests around this one cover areas, finishes, entity types,
    /// strings, locks and object links.
    /// </summary>
    private static readonly Dictionary<string, Fault> Faults = new()
    {
      ["no strings"] = new(EnIssueCode.MapListNull, null, map => map.Strings = null!),
      ["no spaces"] = new(EnIssueCode.MapListNull, null, map => map.Spaces = null!),
      ["no areas"] = new(EnIssueCode.MapListNull, null, map => map.Areas = null!),
      ["no boundary types"] = new(EnIssueCode.MapListNull, null, map => map.BoundaryTypes = null!),
      ["no finishes"] = new(EnIssueCode.MapListNull, null, map => map.Finishes = null!),
      ["no openings"] = new(EnIssueCode.MapListNull, null, map => map.Openings = null!),
      ["no features"] = new(EnIssueCode.MapListNull, null, map => map.Features = null!),
      ["no passages"] = new(EnIssueCode.MapListNull, null, map => map.Passages = null!),
      ["no portals"] = new(EnIssueCode.MapListNull, null, map => map.Portals = null!),
      ["no pieces"] = new(EnIssueCode.MapListNull, null, map => map.Pieces = null!),
      ["area without graph nodes"] = new(EnIssueCode.MapListNull, LilIssueSubject.Area(2), map => map.Areas[1].GraphNodeIds = null!),
      ["area without children"] = new(EnIssueCode.MapListNull, LilIssueSubject.Area(2), map => map.Areas[1].ChildIds = null!),
      ["area without POIs"] = new(EnIssueCode.MapListNull, LilIssueSubject.Area(2), map => map.Areas[1].PoiIds = null!),
      ["area without facades"] = new(EnIssueCode.MapListNull, LilIssueSubject.Area(2), map => map.Areas[1].Facades = null!),
      ["facade without bays"] = new(EnIssueCode.MapListNull, LilIssueSubject.Area(1), map => map.Areas[0].Facades[0] = map.Areas[0].Facades[0] with { Bays = null! }),
      ["opening without locks"] = new(EnIssueCode.MapListNull, LilIssueSubject.Opening(1), map => map.Openings[0].Locks = null!),
      ["passage without openings"] = new(EnIssueCode.MapListNull, LilIssueSubject.Passage(1), map => map.Passages[0].OpeningIds = null!),
      ["passage without features"] = new(EnIssueCode.MapListNull, LilIssueSubject.Passage(1), map => map.Passages[0].FeatureIds = null!),
      ["passage without portals"] = new(EnIssueCode.MapListNull, LilIssueSubject.Passage(1), map => map.Passages[0].PortalIds = null!),
      ["null space"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.Space(1), map => map.Spaces[0] = null!),
      ["null boundary type"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.BoundaryType(1), map => map.BoundaryTypes[1] = null!),
      ["null facade"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.Area(1), map => map.Areas[0].Facades[0] = null!),
      ["null finish"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.Finish(1), map => map.Finishes[1] = null!),
      ["null opening"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.Opening(1), map => map.Openings[0] = null!),
      ["null feature"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.Feature(1), map => map.Features[0] = null!),
      ["null passage"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.Passage(1), map => map.Passages[0] = null!),
      ["null portal"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.Portal(1), map => map.Portals[0] = null!),
      ["null entity"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.Entity(1), map => map.Entities[0] = null!),
      ["null piece"] = new(EnIssueCode.MapEntryNull, LilIssueSubject.Piece(0), map => map.Pieces[0] = null!),
      ["space id"] = new(EnIssueCode.MapIdNotDense, LilIssueSubject.Space(1), map => map.Spaces[0].Id = 99),
      ["boundary type id"] = new(EnIssueCode.MapIdNotDense, LilIssueSubject.BoundaryType(1), map => map.BoundaryTypes[1].Id = 99),
      ["opening id"] = new(EnIssueCode.MapIdNotDense, LilIssueSubject.Opening(1), map => map.Openings[0].Id = 99),
      ["passage id"] = new(EnIssueCode.MapIdNotDense, LilIssueSubject.Passage(1), map => map.Passages[0].Id = 99),
      ["portal id"] = new(EnIssueCode.MapIdNotDense, LilIssueSubject.Portal(1), map => map.Portals[0].Id = 99),
      ["entity id"] = new(EnIssueCode.MapIdNotDense, LilIssueSubject.Entity(1), map => map.Entities[0].Id = 99),
    };

    /// <summary>Names of <see cref="Faults"/>.</summary>
    public static TheoryData<string> FaultNames => new(Faults.Keys);

    [Theory]
    [MemberData(nameof(FaultNames))]
    public void Validate_OneFault_ReportsExactlyThatFault(string name)
    {
      // Arrange: The valid map, broken once.
      var fault = Faults[name];
      var map = ValidMap();
      fault.Break(map);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: One issue, on the object that is broken; a missing list of the map itself has none.
      IssueAssert.SingleIssue(result, fault.Code, fault.Subject is { } subject ? [subject] : []);
    }

    [Fact]
    public void Validate_NullEntityType_ReportsMapEntryNull()
    {
      // Arrange: A null entity type entry.
      var map = ValidMap();
      map.EntityTypes[1] = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The table index is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntryNull, LilIssueSubject.EntityType(1));
    }

    [Fact]
    public void Validate_EntityTypeIdNotIndex_ReportsMapIdNotDense()
    {
      // Arrange: The entity type at index 1 claims id 5.
      var map = ValidMap();
      map.EntityTypes[1].Id = 5;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The table index is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapIdNotDense, LilIssueSubject.EntityType(1));
    }

    [Fact]
    public void Validate_NullEntityTypeList_ReportsMapListNull()
    {
      // Arrange: No entity type table.
      var map = ValidMap();
      map.EntityTypes = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Reported.
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapListNull);
      IssueAssert.Failure(result);
    }

    [Theory]
    [InlineData(nameof(LilMap.BoundaryTypes), "Boundary type")]
    [InlineData(nameof(LilMap.Finishes), "Finish")]
    [InlineData(nameof(LilMap.EntityTypes), "Entity type")]
    public void Validate_TableOverMaximum_ReportsMapTableTooLarge(string table, string name)
    {
      // Arrange: A map whose table is full: entry 0 and as many as still fit, each with its index as id.
      var map = new LilMap();
      void Add(int index)
      {
        if (table == nameof(LilMap.BoundaryTypes)) map.BoundaryTypes.Add(new LilBoundaryType { Id = (ushort)index });
        else if (table == nameof(LilMap.Finishes)) map.Finishes.Add(new LilFinish { Id = (ushort)index });
        else map.EntityTypes.Add(new LilEntityType { Id = (ushort)index });
      }
      for (var index = 1; index < LilMap.MaxTableCount; index++) Add(index);

      // Act/Assert: Its size is fine.
      Assert.DoesNotContain(Validate(map).Issues, issue => issue.Code == EnIssueCode.MapTableTooLarge);

      // Act/Assert: One entry more is reported once, naming the table (its ushort id wraps, so a dense-id issue is expected too).
      Add(LilMap.MaxTableCount);
      Assert.StartsWith(name, Assert.Single(Validate(map).Issues, issue => issue.Code == EnIssueCode.MapTableTooLarge).Message);
    }

    [Theory]
    [InlineData(nameof(LilMap.Strings))]
    [InlineData(nameof(LilMap.BoundaryTypes))]
    [InlineData(nameof(LilMap.Finishes))]
    [InlineData(nameof(LilMap.EntityTypes))]
    public void Validate_EmptyTable_ReportsMapTableEmpty(string table)
    {
      // Arrange: An otherwise empty map whose table lost its reserved entry 0.
      var map = new LilMap();
      MapEdits.ClearTable(map, table);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Reported once, without subjects, before anything indexes the table.
      IssueAssert.SingleIssue(result, EnIssueCode.MapTableEmpty);
    }

    [Fact]
    public void Validate_EveryTableEmpty_ReportsEachAndNothingElse()
    {
      // Arrange: No strings, and no table entry or object that would reference one.
      var map = new LilMap();
      foreach (var table in MapEdits.Tables) MapEdits.ClearTable(map, table);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: One issue per table.
      IssueAssert.OnlyCode(result, EnIssueCode.MapTableEmpty, MapEdits.Tables.Count);
    }

    [Fact]
    public void Validate_ChunkKeyOutOfLimits_ReportsSpaceAndChunkBox()
    {
      // Arrange: An owner chunk just beyond the top key on X (only reachable through the internal grid).
      var map = ValidMap();
      var key = new LilPoint(ChunkAddressing.MaxKeyXY + 1, 0, 0);
      map.Spaces[0].Owners.GetOrCreate(key);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The space and the chunk's cells are the subjects.
      var box = new LilBox(ChunkAddressing.OriginOf(key), new LilPoint(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY, ChunkAddressing.ChunkSizeZ));
      IssueAssert.SingleIssue(result, EnIssueCode.MapChunkKeyOutOfLimits, LilIssueSubject.Space(1), LilIssueSubject.Cells(1, box));
    }

    [Fact]
    public void Validate_GeometryChunkKeyOutOfLimits_ReportsSpaceAndChunkBox()
    {
      // Arrange: A geometry chunk just beyond the top key on Y (only reachable through the internal grid).
      var map = ValidMap();
      var key = new LilPoint(0, ChunkAddressing.MaxKeyXY + 1, 0);
      map.Spaces[0].Geometry.GetOrCreate(key);

      // Act: Validate it.
      var issue = IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapChunkKeyOutOfLimits, LilIssueSubject.Space(1), LilIssueSubject.Cells(1,
        new LilBox(ChunkAddressing.OriginOf(key), new LilPoint(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY, ChunkAddressing.ChunkSizeZ))));

      // Assert: The message says which grid.
      Assert.True(issue.Message.Contains("geometry chunk", StringComparison.Ordinal), $"Message: {issue.Message}");
    }

    [Fact]
    public void Validate_ChunkAtTopKey_IsNotAFundamentalIssue()
    {
      // Arrange: A face on the top plane allocates a chunk at the top key on Z.
      var map = ValidMap();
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
    /// <summary>One field that names an object, and how to set it.</summary>
    /// <param name="Holder">The object with the field.</param>
    /// <param name="Name">The field as messages name it.</param>
    /// <param name="Target">Issue subject of the object the field names.</param>
    /// <param name="Removed">Id of a removed object of the kind the field names.</param>
    /// <param name="Set">Sets the field, leaving the rest of the map alone.</param>
    /// <param name="Optional">Whether 0 means "none".</param>
    private sealed record ReferenceField(LilIssueSubject Holder, string Name, Func<int, LilIssueSubject> Target, int Removed, Action<LilMap, int> Set, bool Optional = false);

    /// <summary>Every field of a live object that must name a live one, by name.</summary>
    private static readonly Dictionary<string, ReferenceField> References = new ReferenceField[]
    {
      new(LilIssueSubject.Area(3), "Area 3 SpaceId", LilIssueSubject.Space, 2, (map, id) => map.Areas[2].SpaceId = id),
      new(LilIssueSubject.Area(3), "Area 3 ParentId", LilIssueSubject.Area, 5, (map, id) => map.Areas[2].ParentId = id, Optional: true),
      new(LilIssueSubject.Opening(2), "Opening 2 SpaceId", LilIssueSubject.Space, 2, (map, id) => map.Openings[1].SpaceId = id),
      new(LilIssueSubject.Opening(2), "Opening 2 PassageId", LilIssueSubject.Passage, 4, (map, id) => map.Openings[1].PassageId = id, Optional: true),
      new(LilIssueSubject.Feature(2), "Feature 2 SpaceId", LilIssueSubject.Space, 2, (map, id) => map.Features[1].SpaceId = id),
      new(LilIssueSubject.Passage(2), "Passage 2 AreaA", LilIssueSubject.Area, 5, (map, id) => map.Passages[1].AreaA = id),
      new(LilIssueSubject.Passage(2), "Passage 2 AreaB", LilIssueSubject.Area, 5, (map, id) => map.Passages[1].AreaB = id),
      new(LilIssueSubject.Passage(2), "Passage 2 OpeningIds", LilIssueSubject.Opening, 4, (map, id) => map.Passages[1].OpeningIds = [id]),
      new(LilIssueSubject.Passage(2), "Passage 2 FeatureIds", LilIssueSubject.Feature, 3, (map, id) => map.Passages[1].FeatureIds = [id]),
      new(LilIssueSubject.Passage(2), "Passage 2 PortalIds", LilIssueSubject.Portal, 2, (map, id) => map.Passages[1].PortalIds = [id]),
      new(LilIssueSubject.Portal(1), "Portal 1 From.SpaceId", LilIssueSubject.Space, 2, (map, id) => map.Portals[0].From = map.Portals[0].From with { SpaceId = id }),
      new(LilIssueSubject.Portal(1), "Portal 1 To.SpaceId", LilIssueSubject.Space, 2, (map, id) => map.Portals[0].To = map.Portals[0].To with { SpaceId = id }),
      new(LilIssueSubject.Entity(1), "Entity 1 SpaceId", LilIssueSubject.Space, 2, (map, id) => map.Entities[0].SpaceId = id),
      new(LilIssueSubject.Entity(3), "Entity 3 Support", LilIssueSubject.Entity, 4, (map, id) => map.Entities[2].Support = id, Optional: true),
      new(LilIssueSubject.ObjectLink(1), "Object link 1 A", LilIssueSubject.Opening, 4, (map, id) => map.ObjectLinks[0].A = LilMapObjectRef.Opening(id)),
      new(LilIssueSubject.ObjectLink(1), "Object link 1 B", LilIssueSubject.Feature, 3, (map, id) => map.ObjectLinks[0].B = LilMapObjectRef.Feature(id)),
      new(LilIssueSubject.Piece(1), "Piece at index 1 SpaceId", LilIssueSubject.Space, 2, (map, id) => map.Pieces[1].SpaceId = id),
      new(LilIssueSubject.Piece(2), "Piece at index 2 Source.Id", LilIssueSubject.Opening, 4, (map, id) => SetSource(map, EnPieceSource.Opening, id)),
      new(LilIssueSubject.Piece(2), "Piece at index 2 Source.Id", LilIssueSubject.Feature, 3, (map, id) => SetSource(map, EnPieceSource.Feature, id)),
      new(LilIssueSubject.Piece(2), "Piece at index 2 Source.Id", LilIssueSubject.Entity, 4, (map, id) => SetSource(map, EnPieceSource.Entity, id)),
    }.ToDictionary(field => $"{field.Name} to {field.Target(field.Removed)}");

    /// <summary>Names of <see cref="References"/>.</summary>
    public static TheoryData<string> ReferenceNames => new(References.Keys);

    /// <summary>Make the third piece come from an object.</summary>
    private static void SetSource(LilMap map, EnPieceSource kind, int id) => map.Pieces[2].Source = new LilPieceSource(kind, null, null, id);

    [Theory]
    [MemberData(nameof(ReferenceNames))]
    public void Validate_FieldNamingNoLiveObject_IsReportedOnItsHolder(string name)
    {
      // Arrange: Ids that name nothing: negative, beyond every list, and 0 where the field must name something.
      var field = References[name];
      foreach (var id in field.Optional ? new[] { -1, 99 } : [-1, 99, 0])
      {
        var map = ValidMap();
        field.Set(map, id);

        // Act: Validate it.
        var issue = IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapReferenceMissing, field.Holder);

        // Assert: The message names field and id.
        Assert.True(issue.Message == Invariant($"{field.Name} {id} does not exist."), $"Id {id}: {issue.Message}");
      }

      // Arrange: A removed object.
      var withRemoved = ValidMap();
      field.Set(withRemoved, field.Removed);

      // Act: Validate it.
      var removedIssue = IssueAssert.SingleIssue(Validate(withRemoved), EnIssueCode.MapReferenceRemoved, field.Holder, field.Target(field.Removed));

      // Assert: The message names field and id.
      Assert.True(removedIssue.Message == $"{field.Name} {field.Removed} names a removed object.", $"Message: {removedIssue.Message}");
    }

    [Theory]
    [MemberData(nameof(ReferenceNames))]
    public void Validate_OptionalFieldAt0_NamesNothing(string name)
    {
      // Arrange: A field that may be empty.
      var field = References[name];
      if (!field.Optional) return;
      var map = ValidMap();
      field.Set(map, 0);

      // Act/Assert: No missing reference; an object taken out of its tree or off its support may break later rules.
      AssertNoIntegrityIssues(Validate(map));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(99)]
    public void Validate_ChildThatDoesNotExist_ReportsMapReferenceMissing(int id)
    {
      // Arrange: The kitchen lists a child that isn't there.
      var map = ValidMap();
      map.Areas[1].ChildIds = [id];

      // Act/Assert: Reported on the kitchen, naming the field.
      var issue = IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapReferenceMissing, LilIssueSubject.Area(2));
      Assert.True(issue.Message == Invariant($"Area 2 ChildIds {id} does not exist."), $"Message: {issue.Message}");
    }

    [Fact]
    public void Validate_RemovedAreaUnderARemovedParent_IsAllowed()
    {
      // Arrange: A second removed area, under the first.
      var map = ValidMap();
      map.Areas.Add(new LilMapArea { Id = 7, SpaceId = 1, ParentId = TestMaps.FullyPopulated.RemovedArea, Removed = true });

      // Act/Assert: A removed area keeps its place in the tree.
      IssueAssert.Clean(Validate(map));
    }

    /// <summary>Every string id the tests around this one leave out, by the field as messages name it.</summary>
    private static readonly Dictionary<string, (LilIssueSubject Holder, Action<LilMap, int> Set)> StringFields = new()
    {
      ["Boundary type 1 Key"] = (LilIssueSubject.BoundaryType(1), (map, id) => map.BoundaryTypes[1].Key = id),
      ["Finish 1 Key"] = (LilIssueSubject.Finish(1), (map, id) => map.Finishes[1].Key = id),
      ["Entity type 1 Key"] = (LilIssueSubject.EntityType(1), (map, id) => map.EntityTypes[1].Key = id),
      ["Area 2 Theme"] = (LilIssueSubject.Area(2), (map, id) => map.Areas[1].Theme = id),
      ["Area 2 Subtheme"] = (LilIssueSubject.Area(2), (map, id) => map.Areas[1].Subtheme = id),
      ["Area 2 Zone"] = (LilIssueSubject.Area(2), (map, id) => map.Areas[1].Zone = id),
      ["Area 2 Builder"] = (LilIssueSubject.Area(2), (map, id) => map.Areas[1].Builder = id),
      ["Piece at index 1 AssetKey"] = (LilIssueSubject.Piece(1), (map, id) => map.Pieces[1].AssetKey = id),
    };

    /// <summary>Names of <see cref="StringFields"/>.</summary>
    public static TheoryData<string> StringFieldNames => new(StringFields.Keys);

    [Theory]
    [MemberData(nameof(StringFieldNames))]
    public void Validate_StringIdOutsideTheTable_IsReportedOnItsHolder(string name)
    {
      // Arrange: The first id past either end of the string table.
      var (holder, set) = StringFields[name];
      var count = ValidMap().Strings.Count;
      foreach (var id in new[] { -1, count })
      {
        var map = ValidMap();
        set(map, id);

        // Act: Validate it.
        var issue = IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapStringIdOutOfRange, holder);

        // Assert: The message names field and id.
        Assert.True(issue.Message == Invariant($"{name} {id} lies outside the string table ({count} entries)."), $"Message: {issue.Message}");
      }
    }

    [Fact]
    public void Validate_MissingRequiredSpace_ReportsMapReferenceMissing()
    {
      // Arrange: An entity with no space.
      var map = ValidMap();
      map.Entities[0].SpaceId = 0;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The entity is the subject; the field is named.
      Assert.Contains("SpaceId", IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Entity(1)).Message);
    }

    [Fact]
    public void Validate_ReferenceBeyondList_ReportsMapReferenceMissing()
    {
      // Arrange: An entity in space 7 of a three-space map.
      var map = ValidMap();
      map.Entities[0].SpaceId = 7;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The entity is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Entity(1));
    }

    [Fact]
    public void Validate_ParentRemoved_ReportsMapReferenceRemoved()
    {
      // Arrange: The hall's parent becomes the removed area.
      var map = ValidMap();
      map.Areas[TestMaps.FullyPopulated.Hall - 1].ParentId = TestMaps.FullyPopulated.RemovedArea;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The child and the removed parent are the subjects.
      IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceRemoved, LilIssueSubject.Area(TestMaps.FullyPopulated.Hall),
        LilIssueSubject.Area(TestMaps.FullyPopulated.RemovedArea));
    }

    [Fact]
    public void Validate_RemovedChildInChildIds_IsAllowed()
    {
      // Arrange: The valid map, whose root still lists its removed child.
      var map = ValidMap();
      Assert.Contains(TestMaps.FullyPopulated.RemovedArea, map.Areas[0].ChildIds);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: No issue.
      IssueAssert.Clean(result);
    }

    [Fact]
    public void Validate_RemovedAreaWithMissingParent_ReportsMapReferenceMissing()
    {
      // Arrange: The removed area's parent does not exist.
      var map = ValidMap();
      map.Areas[TestMaps.FullyPopulated.RemovedArea - 1].ParentId = 9;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: A tombstone's parent is still checked.
      IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Area(TestMaps.FullyPopulated.RemovedArea));
    }

    [Fact]
    public void Validate_RemovedObjectWithBadReferences_IsNotChecked()
    {
      // Arrange: The removed opening moved to a missing space, on a missing passage.
      var map = ValidMap();
      var removed = map.Openings.Single(opening => opening.Removed);
      removed.SpaceId = 9;
      removed.PassageId = 9;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: References held by tombstones are not checked.
      IssueAssert.Clean(result);
    }

    [Theory]
    [InlineData("OpeningIds")]
    [InlineData("FeatureIds")]
    [InlineData("PortalIds")]
    public void Validate_PassageListNamesMissingObject_ReportsMapReferenceMissing(string list)
    {
      // Arrange: A passage list naming id 9, which does not exist.
      var map = ValidMap();
      var passage = map.Passages[0];
      (list switch { "OpeningIds" => passage.OpeningIds, "FeatureIds" => passage.FeatureIds, _ => passage.PortalIds }).Add(9);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The passage is the subject and the list is named.
      Assert.Contains(list, IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.Passage(1)).Message);
    }

    [Fact]
    public void Validate_PassageAreaRemoved_ReportsMapReferenceRemoved()
    {
      // Arrange: The passage names the removed area.
      var map = ValidMap();
      map.Passages[0].AreaB = TestMaps.FullyPopulated.RemovedArea;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The passage and the removed area are the subjects.
      IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceRemoved, LilIssueSubject.Passage(1), LilIssueSubject.Area(TestMaps.FullyPopulated.RemovedArea));
    }

    [Fact]
    public void Validate_PortalEndInRemovedSpace_ReportsMapReferenceRemoved()
    {
      // Arrange: The portal's To end lies in a removed space.
      var map = ValidMap();
      map.Portals[0].To = map.Portals[0].To with { SpaceId = TestMaps.FullyPopulated.RemovedSpace };

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The portal and the space are the subjects.
      Assert.Contains("To.SpaceId",
        IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceRemoved, LilIssueSubject.Portal(1), LilIssueSubject.Space(2)).Message);
    }

    [Fact]
    public void Validate_PieceSourceRemoved_ReportsMapReferenceRemoved()
    {
      // Arrange: The opening piece comes from the removed window.
      var map = ValidMap();
      var removed = map.Openings.Single(opening => opening.Removed).Id;
      map.Pieces[2].Source = new LilPieceSource(EnPieceSource.Opening, null, null, removed);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The piece (by index) and the opening are the subjects.
      IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceRemoved, LilIssueSubject.Piece(2), LilIssueSubject.Opening(removed));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Validate_PieceFinishOutOfRange_ReportsMapTableIndexOutOfRange(int number)
    {
      // Arrange: One of the first piece's materials is past the finish table.
      var map = ValidMap();
      var bad = (ushort)map.Finishes.Count;
      map.Pieces[0].Materials =
        number switch { 0 => new LilPieceMaterials(bad, 0, 0), 1 => new LilPieceMaterials(0, bad, 0), _ => new LilPieceMaterials(0, 0, bad) };

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The piece is the subject; the message names the material.
      Assert.Contains($"Materials.M{number}", IssueAssert.SingleIssue(result, EnIssueCode.MapTableIndexOutOfRange, LilIssueSubject.Piece(0)).Message);
    }

    [Fact]
    public void Validate_PieceSourceWithoutObject_IsNotChecked()
    {
      // Arrange: A cells-sourced piece with a stray id (whether the source matches its kind is a structural check).
      var map = ValidMap();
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
      var map = ValidMap();
      map.Areas[0].Tags.Add(map.Strings.Count);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The area is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapStringIdOutOfRange, LilIssueSubject.Area(1));
    }

    [Theory]
    [InlineData("Asset")]
    [InlineData("DressingFront")]
    [InlineData("DressingBack")]
    public void Validate_OpeningKeyOutOfRange_ReportsMapStringIdOutOfRange(string field)
    {
      // Arrange: A key of the window beyond the string table.
      var map = TestMaps.FullyPopulated.Create();
      var window = map.Openings.First(opening => opening is { Kind: EnOpeningKind.Window, Removed: false });
      typeof(LilOpening).GetProperty(field)!.SetValue(window, map.Strings.Count);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The opening is the subject, and the field is named.
      var issue = IssueAssert.SingleIssue(result, EnIssueCode.MapStringIdOutOfRange, LilIssueSubject.Opening(window.Id));
      Assert.Contains(field, issue.Message);
    }

    [Fact]
    public void Validate_TableKeyOutOfRange_ReportsMapStringIdOutOfRange()
    {
      // Arrange: A negative boundary type key.
      var map = ValidMap();
      map.BoundaryTypes[1].Key = -1;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The table entry is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapStringIdOutOfRange, LilIssueSubject.BoundaryType(1));
    }

    [Fact]
    public void Validate_EntityTypeKeyOutOfRange_ReportsMapStringIdOutOfRange()
    {
      // Arrange: An entity type key past the string table.
      var map = ValidMap();
      map.EntityTypes[1].Key = map.Strings.Count;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The table entry is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapStringIdOutOfRange, LilIssueSubject.EntityType(1));
    }

    [Fact]
    public void Validate_EntityTypeOutOfRange_ReportsMapTableIndexOutOfRange()
    {
      // Arrange: The chest points past the entity type table.
      var map = ValidMap();
      map.Entities[0].Type = (ushort)map.EntityTypes.Count;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The entity is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapTableIndexOutOfRange, LilIssueSubject.Entity(1));
    }

    [Fact]
    public void Validate_CellMaterialOutOfRange_ReportsMapTableIndexOutOfRange()
    {
      // Arrange: A solid cell with finish 2 in a two-entry table.
      var map = ValidMap();
      var cell = new LilPoint(-1, -1, -1);
      map.Spaces[0].WriteCell(cell, LilCell.Solid(2));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The cell is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapTableIndexOutOfRange, LilIssueSubject.Cell(1, cell));
    }

    [Fact]
    public void Validate_FaceIndicesOutOfRange_ReportsEachOnTheFace()
    {
      // Arrange: A face with a bad boundary type (three-entry table) and a bad finish B.
      var map = ValidMap();
      var face = new LilFaceRef(new LilPoint(3, -4, 2), EnDimension.Y);
      map.Spaces[0].WriteFace(face, new LilFace(3, 0, 5, 0));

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
      // Arrange: A cell of feature 9, which does not exist.
      var map = ValidMap();
      var cell = new LilPoint(0, 0, 0);
      map.Spaces[0].WriteCell(cell, LilCell.OfFeature(9));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The cell is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapGridReferenceMissing, LilIssueSubject.Cell(1, cell));
    }

    [Fact]
    public void Validate_CellWithBadMaterialAndFeature_ReportsBothOnTheCell()
    {
      // Arrange: A cell with a finish past the table and a negative feature id.
      var map = ValidMap();
      var cell = new LilPoint(0, 0, 0);
      map.Spaces[0].WriteCell(cell, new LilCell(EnCellFill.Feature, EnCellShape.Full, 9, -1));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: One issue for each, both on the cell.
      Assert.Equal([EnIssueCode.MapTableIndexOutOfRange, EnIssueCode.MapGridReferenceMissing], result.Issues.Select(issue => issue.Code));
      Assert.All(result.Issues, issue => Assert.Equal([LilIssueSubject.Cell(1, cell)], issue.Subjects));
    }

    [Fact]
    public void Validate_FaceOpeningRemoved_ReportsMapGridReferenceRemoved()
    {
      // Arrange: A face cut by the removed opening.
      var map = ValidMap();
      var removed = map.Openings.Single(opening => opening.Removed).Id;
      var face = new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X);
      map.Spaces[0].WriteFace(face, new LilFace(1, 0, 0, removed));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The face and the opening are the subjects.
      IssueAssert.SingleIssue(result, EnIssueCode.MapGridReferenceRemoved, LilIssueSubject.Face(1, face), LilIssueSubject.Opening(removed));
    }

    [Fact]
    public void Validate_OwnerRemoved_ReportsMapGridReferenceRemoved()
    {
      // Arrange: A cell owned by the removed area.
      var map = ValidMap();
      var cell = new LilPoint(20, -20, 5);
      map.Spaces[0].WriteOwner(cell, TestMaps.FullyPopulated.RemovedArea);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The cell and the area are the subjects.
      IssueAssert.SingleIssue(result, EnIssueCode.MapGridReferenceRemoved, LilIssueSubject.Cell(1, cell),
        LilIssueSubject.Area(TestMaps.FullyPopulated.RemovedArea));
    }

    [Fact]
    public void Validate_BadOwnerInRemovedSpace_IsReported()
    {
      // Arrange: The removed space's grid names a missing area.
      var map = ValidMap();
      map.Spaces[TestMaps.FullyPopulated.RemovedSpace - 1].WriteOwner(new LilPoint(1, 1, 1), 9);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Grids of removed spaces are checked too.
      IssueAssert.SingleIssue(result, EnIssueCode.MapGridReferenceMissing, LilIssueSubject.Cell(2, new LilPoint(1, 1, 1)));
    }
  }

  /// <summary>
  /// Object links in every stage. The fixture holds live link 1 (chest 1 – bed 2) and removed link 2 (removed entity
  /// 4 – bed 2), which is never checked.
  /// </summary>
  public sealed class ObjectLinkTests
  {
    [Fact]
    public void Validate_NullLinkList_ReportsMapListNull()
    {
      // Arrange: A map without a link list.
      var map = ValidMap();
      map.ObjectLinks = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The list is named.
      Assert.Contains("ObjectLinks", IssueAssert.SingleIssue(result, EnIssueCode.MapListNull).Message);
    }

    [Fact]
    public void Validate_NullLink_ReportsMapEntryNull()
    {
      // Arrange: A null first link.
      var map = ValidMap();
      map.ObjectLinks[0] = null!;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The position is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntryNull, LilIssueSubject.ObjectLink(1));
    }

    [Fact]
    public void Validate_LinkIdNotIndexPlusOne_ReportsMapIdNotDense()
    {
      // Arrange: The first link claims id 4.
      var map = ValidMap();
      map.ObjectLinks[0].Id = 4;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The expected id is the subject.
      IssueAssert.SingleIssue(result, EnIssueCode.MapIdNotDense, LilIssueSubject.ObjectLink(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void Validate_LinkEndMissing_ReportsMapReferenceMissing(int entityId)
    {
      // Arrange: The live link's second end names no entity.
      var map = ValidMap();
      map.ObjectLinks[0].B = LilMapObjectRef.Entity(entityId);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The link is the subject; the field is named.
      Assert.Contains("link 1 B", IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.ObjectLink(1)).Message);
    }

    [Fact]
    public void Validate_LinkEndRemoved_ReportsMapReferenceRemoved()
    {
      // Arrange: The live link's first end is the removed entity 4.
      var map = ValidMap();
      map.ObjectLinks[0].A = LilMapObjectRef.Entity(4);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The link and the removed entity are the subjects.
      Assert.Contains("link 1 A",
        IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceRemoved, LilIssueSubject.ObjectLink(1), LilIssueSubject.Entity(4)).Message);
    }

    [Theory]
    [InlineData(EnObjectLinkKind.None)]
    [InlineData((EnObjectLinkKind)77)]
    public void Validate_LinkKindNoneOrUndefined_ReportsMapEnumUndefined(EnObjectLinkKind kind)
    {
      // Arrange: The live link gets a kind that means nothing.
      var map = ValidMap();
      map.ObjectLinks[0].Kind = kind;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The link is the subject.
      AssertNoIntegrityIssues(result);
      IssueAssert.SingleIssue(result, EnIssueCode.MapEnumUndefined, LilIssueSubject.ObjectLink(1));
    }

    [Fact]
    public void Validate_SelfLink_ReportsMapObjectLinkInvalid()
    {
      // Arrange: The live link joins the chest to itself.
      var map = ValidMap();
      map.ObjectLinks[0].B = map.ObjectLinks[0].A;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The link and the entity are the subjects.
      AssertNoIntegrityIssues(result);
      IssueAssert.SingleIssue(result, EnIssueCode.MapObjectLinkInvalid, LilIssueSubject.ObjectLink(1), LilIssueSubject.Entity(1));
    }

    [Fact]
    public void Validate_DuplicateLinkInReverseOrder_ReportsMapObjectLinkInvalid()
    {
      // Arrange: Link 2 revived as bed 2 – chest 1, repeating link 1 reversed.
      var map = ValidMap();
      var second = map.ObjectLinks[1];
      (second.Removed, second.A, second.B) = (false, LilMapObjectRef.Entity(2), LilMapObjectRef.Entity(1));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The later link is reported against the earlier one.
      AssertNoIntegrityIssues(result);
      IssueAssert.SingleIssue(result, EnIssueCode.MapObjectLinkInvalid, LilIssueSubject.ObjectLink(2), LilIssueSubject.ObjectLink(1));
    }

    [Fact]
    public void Validate_LinkEndOfUnlinkableKind_ReportsMapReferenceMissing()
    {
      // Arrange: The live link's second end names kind None.
      var map = ValidMap();
      map.ObjectLinks[0].B = new LilMapObjectRef(EnMapObjectKind.None, 2);

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The link is the subject.
      Assert.Contains("cannot be linked", IssueAssert.SingleIssue(result, EnIssueCode.MapReferenceMissing, LilIssueSubject.ObjectLink(1)).Message);
    }

    [Fact]
    public void Validate_JoinedEntities_ReportsMapObjectLinkInvalid()
    {
      // Arrange: The bound chest and bed become joined, which only openings may be.
      var map = ValidMap();
      map.ObjectLinks[0].Kind = EnObjectLinkKind.Joined;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The link and both ends are the subjects.
      AssertNoIntegrityIssues(result);
      IssueAssert.SingleIssue(result, EnIssueCode.MapObjectLinkInvalid, LilIssueSubject.ObjectLink(1), LilIssueSubject.Entity(1), LilIssueSubject.Entity(2));
    }

    [Fact]
    public void Validate_JoinedOpeningsThatAreNotNeighbors_ReportsMapObjectLinkInvalid()
    {
      // Arrange: The link joins the doorway (plane X = 0) and the window (plane Y = −2).
      var map = ValidMap();
      var link = map.ObjectLinks[0];
      (link.Kind, link.A, link.B) = (EnObjectLinkKind.Joined, LilMapObjectRef.Opening(1), LilMapObjectRef.Opening(2));

      // Act: Validate it.
      var result = Validate(map);

      // Assert: The link and both openings are the subjects.
      AssertNoIntegrityIssues(result);
      IssueAssert.SingleIssue(result, EnIssueCode.MapObjectLinkInvalid, LilIssueSubject.ObjectLink(1), LilIssueSubject.Opening(1), LilIssueSubject.Opening(2));
    }

    [Fact]
    public void Validate_RemovedLinkToRemovedEntity_IsClean()
    {
      // Arrange: The fixture as built: removed link 2 names removed entity 4.
      var map = ValidMap();
      Assert.True(map.ObjectLinks[1] is { Removed: true } link && link.A == LilMapObjectRef.Entity(4) && map.Entities[3].Removed,
        "Fixture changed: link 2 no longer names removed entity 4.");

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Tombstone links are not checked.
      IssueAssert.Clean(result);
    }
  }

  /// <summary>Stage gating, the cap and determinism.</summary>
  public sealed class GatingTests
  {
    [Fact]
    public void Validate_EmptyAndValidMaps_ReportNoIssues()
    {
      // Act: Validate a new map and the valid map.
      LilResult[] results = [Validate(new LilMap()), Validate(ValidMap())];

      // Assert: No issue at all.
      Assert.All(results, result => IssueAssert.Clean(result));
    }

    [Fact]
    public void Validate_FundamentalError_SkipsReferenceStage()
    {
      // Arrange: A non-dense id and a bad reference.
      var map = ValidMap();
      map.Features[0].Id = 7;
      map.Entities[0].SpaceId = 9;

      // Act: Validate it.
      var result = Validate(map);

      // Assert: Only the stage 1 issue is reported.
      IssueAssert.SingleIssue(result, EnIssueCode.MapIdNotDense, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void Validate_WithCap_KeepsCapIssuesPlusOneSummary()
    {
      // Arrange: Five cells owned by a missing area, cap 2.
      var map = ValidMap();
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
      var map = ValidMap();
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
    public void Validate_WithCanceledToken_Throws()
    {
      // Arrange: An already canceled token.
      using var source = new CancellationTokenSource();
      source.Cancel();

      // Act/Assert: Canceled before any check.
      Assert.ThrowsAny<OperationCanceledException>(() => new MapValidator(ValidMap(), CnfValidMapOpt.Default).Validate(source.Token));
    }

    [Fact]
    public void Validate_CanceledAfterFirstStage_StopsBeforeSecond()
    {
      // Arrange: A hook that records stages and cancels after the first.
      using var source = new CancellationTokenSource();
      var stages = new List<int>();
      var validator = new MapValidator(ValidMap(), CnfValidMapOpt.Default)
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
      var map = ValidMap();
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
    public void ThrowIfBroken_ValidMap_DoesNotThrow()
    {
      // Act/Assert: The valid map passes.
      MapIntegrity.ThrowIfBroken(ValidMap(), "map");
    }

    [Fact]
    public void ThrowIfBroken_BadReference_ThrowsWithFirstIssue()
    {
      // Arrange: Two bad owners; the first in scan order is reported.
      var map = ValidMap();
      map.Spaces[0].WriteOwner(new LilPoint(1, 0, 0), 9);
      map.Spaces[0].WriteOwner(new LilPoint(0, 0, 0), 8);

      // Act: Check it.
      var exception = Assert.Throws<ArgumentException>("map", () => MapIntegrity.ThrowIfBroken(map, "map"));

      // Assert: Parameter name and the first issue's message.
      Assert.Contains("Owner of cell (0, 0, 0)", exception.Message);
      Assert.Contains("LevelMapValidation", exception.Message);
    }

    [Fact]
    public void ThrowIfBroken_FundamentalError_ReportsItInsteadOfReferences()
    {
      // Arrange: A bad reference and a null list.
      var map = ValidMap();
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
      Assert.Throws<ArgumentException>("map", () => MapIntegrity.ThrowIfBroken(null, "map"));
    }
  }

  /// <summary>The <c>Support</c> reference of entities.</summary>
  public sealed class SupportReferenceTests
  {
    [Fact]
    public void Validate_MissingSupport_ReportsMapReferenceMissingAndEditorThrows()
    {
      // Arrange: The lamp's support set to an entity that doesn't exist.
      var map = TestMaps.Stacking.Create();
      map.Entities[TestMaps.Stacking.LampId - 1].Support = 9;

      // Act/Assert: A reference error; the editor refuses to load the map.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapReferenceMissing, LilIssueSubject.Entity(TestMaps.Stacking.LampId));
      Assert.Throws<ArgumentException>("map", () => new LevelMapEditor(map, 1));
    }

    [Fact]
    public void Validate_RemovedSupport_ReportsMapReferenceRemoved()
    {
      // Arrange: The nightstand marked removed under its live lamp.
      var map = TestMaps.Stacking.Create();
      map.Entities[TestMaps.Stacking.NightstandId - 1].Removed = true;

      // Act/Assert: The removed support is named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapReferenceRemoved,
        LilIssueSubject.Entity(TestMaps.Stacking.LampId), LilIssueSubject.Entity(TestMaps.Stacking.NightstandId));
    }

    /// <summary>Ways to take something from an entity type that it must have, and the issue.</summary>
    private static readonly (string Name, Action<LilEntityType> Take, EnIssueCode Code)[] Missing =
    [
      ("surfaces", type => type.Surfaces = null!, EnIssueCode.MapListNull),
      ("box", type => type.Box = null!, EnIssueCode.MapListNull),
      ("inner box", type => type.InnerBox = null!, EnIssueCode.MapListNull),
      ("map collision boxes", type => type.MapCollisions = null!, EnIssueCode.MapListNull),
      ("one map collision box", type => type.MapCollisions = [null!], EnIssueCode.MapEntryNull),
    ];

    [Fact]
    public void Validate_EntityTypeWithoutAListOrBox_ReportsIt()
    {
      foreach (var (name, take, code) in Missing)
      {
        // Arrange: A type without it.
        var map = TestMaps.Stacking.Create();
        take(map.EntityTypes[TestMaps.Stacking.Lamp]);

        // Act/Assert: One fundamental issue.
        var issues = Validate(map).Issues;
        Assert.True(issues.Count == 1 && issues[0].Code == code && issues[0].Subjects.SequenceEqual([LilIssueSubject.EntityType(TestMaps.Stacking.Lamp)]),
          $"{name}: {string.Join("; ", issues.Select(issue => issue.Message))}");
      }
    }
  }
}
