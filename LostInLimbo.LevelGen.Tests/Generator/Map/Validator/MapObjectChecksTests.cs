using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Validator.MapValidatorFixtures;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Tests the object checks of map validation stage 3 (<see cref="MapObjectChecks"/>) through
/// <see cref="MapValidator"/>: each check, broken once on the valid map, reports its code.
/// </summary>
public sealed class MapObjectChecksTests
{
  /// <summary>Rebuilds the stored bounds after raw writes (editor construction rewrites them).</summary>
  private static LilMap Rebound(LilMap map) => new LevelMapEditor(map, 1).Map;

  /// <summary>Adds a boundary type with a fresh key and returns its index.</summary>
  private static ushort AddBoundaryType(LilMap map, string key, EnBoundaryKind kind, EnBoundaryFlags flags)
  {
    map.Strings.Add(key);
    var index = (ushort)map.BoundaryTypes.Count;
    map.BoundaryTypes.Add(new LilBoundaryType { Id = index, Kind = kind, Flags = flags, Thickness = 0.1f, Key = map.Strings.Count - 1 });
    return index;
  }

  /// <summary>The two faces of the doorway.</summary>
  private static readonly LilFaceRef DoorBottom = new(new LilPoint(4, 1, 0), EnDimension.X), DoorTop = new(new LilPoint(4, 1, 1), EnDimension.X);

  /// <summary>Opening values: enums, kind vs axis, locks, inset.</summary>
  public sealed class OpeningValueTests
  {
    [Fact]
    public void UndefinedKind_IsReportedOnceWithoutAxisFollowUp()
    {
      // Arrange: An undefined opening kind.
      var map = CreateValidMap();
      map.Openings[0].Kind = (EnOpeningKind)99;

      // Act/Assert: Only the enum issue.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void UndefinedPassableFrom_IsReported()
    {
      // Arrange: An undefined PassableFrom.
      var map = CreateValidMap();
      map.Openings[0].PassableFrom = (EnOpeningPass)7;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void HatchOnXFaces_IsReported()
    {
      // Arrange: The doorway turned into a hatch.
      var map = CreateValidMap();
      map.Openings[0].Kind = EnOpeningKind.Hatch;

      // Act/Assert: The opening and its rect are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapOpeningKindAxisMismatch, LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, DoorRect));
    }

    [Fact]
    public void HoleOnXFaces_IsAccepted()
    {
      // Arrange: The doorway turned into a hole (any axis; passes movement, so the portal stays usable).
      var map = CreateValidMap();
      map.Openings[0].Kind = EnOpeningKind.Hole;

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LocksUnsortedOrRepeated_AreReported(bool repeated)
    {
      // Arrange: Two locks out of order, or the same lock twice.
      var map = CreateValidMap();
      var low = new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("00000000-0000-0000-0000-000000000001") };
      var high = new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("00000000-0000-0000-0000-000000000002") };
      map.Openings[0].Locks = repeated ? [low, low] : [high, low];

      // Act/Assert: One issue for the opening.
      AssertSingleIssue(Validate(map), EnIssueCode.MapOpeningLocksNotSorted, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void SortedLocks_AreAccepted()
    {
      // Arrange: Two locks in order.
      var map = CreateValidMap();
      map.Openings[0].Locks =
      [
        new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("00000000-0000-0000-0000-000000000001") },
        new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("00000000-0000-0000-0000-000000000002") },
      ];

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void UndefinedLockType_IsReported()
    {
      // Arrange: A lock with an undefined type.
      var map = CreateValidMap();
      map.Openings[0].Locks = [new LilCondition { Type = (EnConditionType)9, RequiresPoi = Guid.NewGuid() }];

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Opening(1));
    }

    [Theory]
    [InlineData(0.6f, 0f, 0.5f, 0f)] // no clear width (rect is 1 m wide)
    [InlineData(0f, 1f, 0f, 1f)]     // no clear height (rect is 2 m high)
    [InlineData(-0.1f, 0f, 0f, 0f)]  // negative margin
    public void InvalidInset_IsReported(float minU, float minV, float maxU, float maxV)
    {
      // Arrange: The inset.
      var map = CreateValidMap();
      map.Openings[0].Inset = new LilInset(minU, minV, maxU, maxV);

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapOpeningInsetInvalid, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void InsetLeavingSmallClearArea_IsAccepted()
    {
      // Arrange: Margins that leave 0.1 m by 0.2 m.
      var map = CreateValidMap();
      map.Openings[0].Inset = new LilInset(0.45f, 0.9f, 0.45f, 0.9f);

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void RemovedOpening_IsNotChecked()
    {
      // Arrange: A removed opening with an undefined kind, a bad inset and unsorted locks.
      var map = CreateValidMap();
      var poi = Guid.NewGuid();
      map.Openings.Add(new LilOpening
      {
        Id = 2, Removed = true, SpaceId = 1, Rect = DoorRect, Kind = (EnOpeningKind)99, Inset = new LilInset(-1, 0, 0, 0),
        Locks = [new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = poi }, new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = poi }],
      });

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }
  }

  /// <summary>Opening rects: bounds and the faces they cover.</summary>
  public sealed class OpeningFaceTests
  {
    [Fact]
    public void RectOutsideSpaceBounds_IsReported()
    {
      // Arrange: A window on plane X = 5, one plane past the bounds' max edge, with its face cut raw.
      var map = CreateValidMap();
      var rect = new LilFaceRect(EnDimension.X, 5, 0, 0, 1, 1);
      map.Openings.Add(new LilOpening { Id = 2, SpaceId = 1, Rect = rect, Kind = EnOpeningKind.Window });
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(5, 0, 0), EnDimension.X), new LilFace(Wall, 0, 0, 2));

      // Act: Validate.
      var result = Validate(map);

      // Assert: The opening and its rect are the subjects (a face outside the bounds also has no owned cell beside it).
      Assert.Equal([EnIssueCode.MapOpeningOutsideSpaceBounds, EnIssueCode.MapBoundaryWithoutOwnedCell], result.Issues.Select(issue => issue.Code));
      Assert.Equal([LilIssueSubject.Opening(2), LilIssueSubject.Faces(1, rect)], result.Issues[0].Subjects);
    }

    [Fact]
    public void RectFaceNotReferencingOpening_IsReported()
    {
      // Arrange: The doorway's top face loses its opening id.
      var map = CreateValidMap();
      map.Spaces[0].WriteFace(DoorTop, new LilFace(Wall, 1, 0, 0));

      // Act: Validate.
      var result = Validate(map);

      // Assert: The opening, its rect and the face are the subjects; the portal end in the doorway is no
      // longer covered by one opening either.
      Assert.Equal([EnIssueCode.MapOpeningFaceMismatch, EnIssueCode.MapPortalEndBlocked], result.Issues.Select(issue => issue.Code));
      Assert.Equal([LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, DoorRect), LilIssueSubject.Face(1, DoorTop)], result.Issues[0].Subjects);
    }

    [Fact]
    public void FaceOutsideRectReferencingOpening_IsReported()
    {
      // Arrange: A wall face beside the doorway references it.
      var map = CreateValidMap();
      var face = new LilFaceRef(new LilPoint(4, 0, 0), EnDimension.X);
      map.Spaces[0].WriteFace(face, new LilFace(Wall, 1, 0, 1));

      // Act/Assert: The opening and the face are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapOpeningFaceMismatch, LilIssueSubject.Opening(1), LilIssueSubject.Face(1, face));
    }

    [Fact]
    public void FaceInOtherSpaceReferencingOpening_IsReported()
    {
      // Arrange: A wall face between two annex cells (space 2) references it.
      var map = CreateValidMap();
      var face = new LilFaceRef(new LilPoint(1, 0, 0), EnDimension.X);
      map.Spaces[1].WriteFace(face, new LilFace(Wall, 0, 0, 1));

      // Act/Assert: The opening and the face in space 2 are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapOpeningFaceMismatch, LilIssueSubject.Opening(1), LilIssueSubject.Face(2, face));
    }

    [Fact]
    public void RectOnNonBlockingBoundary_IsReported()
    {
      // Arrange: Both doorway faces turned into a curtain (blocks nothing).
      var map = CreateValidMap();
      var curtain = AddBoundaryType(map, "curtain", EnBoundaryKind.Wall, EnBoundaryFlags.None);
      map.Spaces[0].WriteFace(DoorBottom, new LilFace(curtain, 1, 0, 1));
      map.Spaces[0].WriteFace(DoorTop, new LilFace(curtain, 1, 0, 1));

      // Act/Assert: One issue naming the first face.
      AssertSingleIssue(Validate(map), EnIssueCode.MapOpeningFaceNotBlocking, LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, DoorRect), LilIssueSubject.Face(1, DoorBottom));
    }

    [Fact]
    public void RectWithMixedBoundaryTypes_IsReported()
    {
      // Arrange: The doorway's top face gets a second blocking wall type.
      var map = CreateValidMap();
      var brick = AddBoundaryType(map, "brick", EnBoundaryKind.Wall, EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight);
      map.Spaces[0].WriteFace(DoorTop, new LilFace(brick, 1, 0, 1));

      // Act/Assert: The opening, its rect and the differing face are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapOpeningMixedBoundaryTypes, LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, DoorRect), LilIssueSubject.Face(1, DoorTop));
    }
  }

  /// <summary>Features: enums, direction, mount and support.</summary>
  public sealed class FeatureTests
  {
    [Fact]
    public void UndefinedMount_IsReportedOnce()
    {
      // Arrange: An undefined mount.
      var map = CreateValidMap();
      map.Features[0].Mount = (EnMount)42;

      // Act/Assert: Only the enum issue.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void UndefinedKind_IsReportedOnce()
    {
      // Arrange: An undefined kind.
      var map = CreateValidMap();
      map.Features[0].Kind = (EnFeatureKind)42;

      // Act/Assert: Only the enum issue.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Feature(1));
    }

    [Theory]
    [InlineData(EnFeatureKind.Ladder, EnDir.N)]     // ladders take no direction
    [InlineData(EnFeatureKind.Stairs, null)]        // stairs need one
    [InlineData(EnFeatureKind.Ramp, EnDir.NE)]      // and it is cardinal
    public void InvalidDirection_IsReported(EnFeatureKind kind, EnDir? direction)
    {
      // Arrange: The kind and direction.
      var map = CreateValidMap();
      map.Features[0].Kind = kind;
      map.Features[0].Direction = direction;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFeatureDirectionInvalid, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void StairsWithCardinalDirection_AreAccepted()
    {
      // Arrange: Stairs going north.
      var map = CreateValidMap();
      map.Features[0].Kind = EnFeatureKind.Stairs;
      map.Features[0].Direction = EnDir.N;

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Theory]
    [InlineData(EnFeatureKind.Ladder, EnMount.Ceiling)]
    [InlineData(EnFeatureKind.Rope, EnMount.XPlus)]
    [InlineData(EnFeatureKind.Ramp, EnMount.Floor)]
    public void MountNotAllowedForKind_IsReported(EnFeatureKind kind, EnMount mount)
    {
      // Arrange: The kind and mount (ramps get their direction).
      var map = CreateValidMap();
      map.Features[0].Kind = kind;
      map.Features[0].Mount = mount;
      if (kind.NeedsDirection()) map.Features[0].Direction = EnDir.N;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFeatureMountInvalid, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void LadderOnMountableWall_IsAccepted()
    {
      // Arrange: The ladder hung on the east wall (plane X = 4).
      var map = CreateValidMap();
      map.Features[0].Mount = EnMount.XPlus;

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void LadderAgainstSolidCells_IsAccepted()
    {
      // Arrange: Solid cells north of the ladder; the ladder hangs on them.
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(3, 4, 0), LilCell.Solid(0));
      map.Spaces[0].WriteCell(new LilPoint(3, 4, 1), LilCell.Solid(0));
      map.Features[0].Mount = EnMount.YPlus;
      map = Rebound(map);

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void LadderWithoutSupport_NamesFirstBadCell()
    {
      // Arrange: The ladder hung on its open south side.
      var map = CreateValidMap();
      map.Features[0].Mount = EnMount.YMinus;

      // Act/Assert: The feature and its bottom cell are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFeatureMountUnsupported, LilIssueSubject.Feature(1), LilIssueSubject.Cell(1, new LilPoint(3, 3, 0)));
    }

    [Fact]
    public void LadderPartlySupported_NamesUnsupportedCell()
    {
      // Arrange: Only the bottom cell north of the ladder is solid.
      var map = CreateValidMap();
      map.Spaces[0].WriteCell(new LilPoint(3, 4, 0), LilCell.Solid(0));
      map.Features[0].Mount = EnMount.YPlus;
      map = Rebound(map);

      // Act/Assert: The top cell lacks support.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFeatureMountUnsupported, LilIssueSubject.Feature(1), LilIssueSubject.Cell(1, new LilPoint(3, 3, 1)));
    }

    [Fact]
    public void RopeOnOpenCeiling_IsReported()
    {
      // Arrange: The ladder turned into a rope tied to a ceiling that is not there.
      var map = CreateValidMap();
      map.Features[0].Kind = EnFeatureKind.Rope;
      map.Features[0].Mount = EnMount.Ceiling;

      // Act/Assert: The top cell is named.
      AssertSingleIssue(Validate(map), EnIssueCode.MapFeatureMountUnsupported, LilIssueSubject.Feature(1), LilIssueSubject.Cell(1, new LilPoint(3, 3, 1)));
    }

    [Fact]
    public void RopeUnderSlab_IsAccepted()
    {
      // Arrange: A rope tied to a slab (mountable) above its top cell.
      var map = CreateValidMap();
      var beam = AddBoundaryType(map, "beam", EnBoundaryKind.Slab, EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable);
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(3, 3, 2), EnDimension.Z), new LilFace(beam, 0, 0, 0));
      map.Features[0].Kind = EnFeatureKind.Rope;
      map.Features[0].Mount = EnMount.Ceiling;

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }
  }

  /// <summary>
  /// A valid map with passages, built through the editor. Space 1: area Hall (1) owns (0..1, 0..1, 0),
  /// area Room (2) owns (2..3, 0..1, 0); a wall on plane X = 2 between them with a doorway at y = 0
  /// (opening 1) realizing Door passage 1 (Hall → Room). Space 2: area Annex (3) owns (0..1, 0..1, 0), with a
  /// wall on plane X = 0 at y = 0 holding a doorway (opening 2). Portal 1 joins Room's east edge (plane X = 4,
  /// y = 0, open air, side A) to the annex doorway (side B); it and opening 2 realize Portal passage 2
  /// (Room → Annex), whose Region is the portal's end in space 1.
  /// </summary>
  private static LilMap CreatePassageMap()
  {
    var editor = new LevelMapEditor(new LilMap(), 1);
    editor.AddSpace();
    editor.AddSpace();
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.2f });
    var hall = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    var room = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    var annex = editor.AddArea(new LilAreaSpec { SpaceId = 2 });
    editor.FillOwners(1, Box(0, 0, 0, 1, 1, 0), hall);
    editor.FillOwners(1, Box(2, 0, 0, 3, 1, 0), room);
    editor.FillOwners(2, Box(0, 0, 0, 1, 1, 0), annex);
    editor.FillFaces(1, new LilFaceRect(EnDimension.X, 2, 0, 0, 2, 1), new LilFace(wall, 0, 0, 0));
    editor.FillFaces(2, AnnexDoor, new LilFace(wall, 0, 0, 0));

    var door = editor.AddPassage(new LilPassageSpec { AreaA = hall, AreaB = room, Kind = EnPassageKind.Door, Direction = EnPassageDirection.Bidirectional });
    editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = HallDoor, Kind = EnOpeningKind.Doorway, PassageId = door });
    editor.MarkPassageRealized(door);

    var portalPassage = editor.AddPassage(new LilPassageSpec { AreaA = room, AreaB = annex, Kind = EnPassageKind.Portal, Direction = EnPassageDirection.Bidirectional, Region = RoomPortalRect });
    editor.AddOpening(new LilOpeningSpec { SpaceId = 2, Rect = AnnexDoor, Kind = EnOpeningKind.Doorway, PassageId = portalPassage });
    editor.AddPortal(new LilPortalSpec
    {
      From = new LilPortalEnd(1, RoomPortalRect, EnFaceSide.A),
      To = new LilPortalEnd(2, AnnexDoor, EnFaceSide.B),
      PassageId = portalPassage,
    });
    editor.MarkPassageRealized(portalPassage);
    return editor.Map;
  }

  /// <summary>The doorway between Hall and Room (plane X = 2, y = 0).</summary>
  private static readonly LilFaceRect HallDoor = new(EnDimension.X, 2, 0, 0, 1, 1);

  /// <summary>The portal end on Room's east edge (plane X = 4, y = 0).</summary>
  private static readonly LilFaceRect RoomPortalRect = new(EnDimension.X, 4, 0, 0, 1, 1);

  /// <summary>The annex doorway holding the portal's To end (space 2, plane X = 0, y = 0).</summary>
  private static readonly LilFaceRect AnnexDoor = new(EnDimension.X, 0, 0, 0, 1, 1);

  /// <summary>Passages: enums, direction, secrecy, opening sides, realization, links and opening places.</summary>
  public sealed class PassageTests
  {
    [Fact]
    public void PassageMap_HasNoIssues()
    {
      // Act: Validate the passage map.
      var result = Validate(CreatePassageMap());

      // Assert: No issues.
      Assert.Empty(result.Issues);
    }

    [Fact]
    public void UndefinedKind_IsReportedOnce()
    {
      // Arrange: An undefined passage kind.
      var map = CreatePassageMap();
      map.Passages[0].Kind = (EnPassageKind)50;

      // Act/Assert: Only the enum issue (no direction or realization follow-up).
      AssertSingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Passage(1));
    }

    [Fact]
    public void DirectionNotAllowedForKind_IsReported()
    {
      // Arrange: A Door passage turned into a bidirectional drop (drops are one-way); planned, so not realized.
      var map = CreatePassageMap();
      map.Passages[0].Kind = EnPassageKind.Drop;
      map.Passages[0].State = EnPassageState.Planned;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPassageDirectionInvalid, LilIssueSubject.Passage(1));
    }

    [Fact]
    public void SecretPassageWithVisibleOpening_IsReported()
    {
      // Arrange: The door passage made secret; its doorway is not.
      var map = CreatePassageMap();
      map.Passages[0].Secret = true;

      // Act/Assert: The passage and the opening are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPassageSecretOpeningVisible, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1));
    }

    [Fact]
    public void BidirectionalPassageWithOneSidedOpening_IsReported()
    {
      // Arrange: The doorway passable from side A only.
      var map = CreatePassageMap();
      map.Openings[0].PassableFrom = EnOpeningPass.FromSideA;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPassageOpeningWrongSide, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1));
    }

    [Theory]
    [InlineData(EnOpeningPass.Both, true)]       // one-way needs one side
    [InlineData(EnOpeningPass.FromSideB, true)]  // side B is Room (AreaB)
    [InlineData(EnOpeningPass.FromSideA, false)] // side A is Hall (AreaA): fine
    public void OneWayDoorOpeningSide_IsChecked(EnOpeningPass passableFrom, bool reported)
    {
      // Arrange: The door passage made one-way.
      var map = CreatePassageMap();
      map.Passages[0].Direction = EnPassageDirection.OneWay;
      map.Openings[0].PassableFrom = passableFrom;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported only for the wrong side.
      if (reported) AssertSingleIssue(result, EnIssueCode.MapPassageOpeningWrongSide, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1));
      else Assert.Empty(result.Issues);
    }

    [Theory]
    [InlineData(EnOpeningPass.Both, true)]       // one-way needs one side
    [InlineData(EnOpeningPass.FromSideB, true)]  // side B is Room (AreaB)
    [InlineData(EnOpeningPass.FromSideA, false)] // side A is Hall (AreaA): fine
    public void OneWayDropOpeningSide_IsChecked(EnOpeningPass passableFrom, bool reported)
    {
      // Arrange: The door passage turned into a planned one-way drop (planned, so realization is not judged).
      var map = CreatePassageMap();
      map.Passages[0].Kind = EnPassageKind.Drop;
      map.Passages[0].Direction = EnPassageDirection.OneWay;
      map.Passages[0].State = EnPassageState.Planned;
      map.Openings[0].PassableFrom = passableFrom;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported only for the wrong side, as for one-way doors and vents.
      if (reported) AssertSingleIssue(result, EnIssueCode.MapPassageOpeningWrongSide, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1));
      else Assert.Empty(result.Issues);
    }

    [Fact]
    public void RealizedPassageWithWrongElements_IsReported()
    {
      // Arrange: The realized door passage's doorway turned into a window.
      var map = CreatePassageMap();
      map.Openings[0].Kind = EnOpeningKind.Window;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPassageRealizationMismatch, LilIssueSubject.Passage(1));
    }

    [Fact]
    public void PlannedPassageWithWrongElements_IsAccepted()
    {
      // Arrange: As above, but the passage is only planned.
      var map = CreatePassageMap();
      map.Openings[0].Kind = EnOpeningKind.Window;
      map.Passages[0].State = EnPassageState.Planned;

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void OpeningNamingPassageThatDoesNotListIt_IsReported()
    {
      // Arrange: The door passage forgets its opening (now planned, so realization is not judged).
      var map = CreatePassageMap();
      map.Passages[0].OpeningIds.Clear();
      map.Passages[0].State = EnPassageState.Planned;

      // Act/Assert: The opening and the passage are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPassageLinkMismatch, LilIssueSubject.Opening(1), LilIssueSubject.Passage(1));
    }

    [Fact]
    public void PassageListingOpeningOfAnotherPassage_IsReported()
    {
      // Arrange: The portal passage also lists the door's opening.
      var map = CreatePassageMap();
      map.Passages[1].OpeningIds.Insert(0, 1);

      // Act: Validate.
      var result = Validate(map);

      // Assert: The wrong PassageId and the double listing are both reported.
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPassageLinkMismatch
        && issue.Subjects.SequenceEqual([LilIssueSubject.Passage(2), LilIssueSubject.Opening(1)]));
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPassageLinkMismatch
        && issue.Subjects.SequenceEqual([LilIssueSubject.Opening(1), LilIssueSubject.Passage(1), LilIssueSubject.Passage(2)]));
    }

    [Fact]
    public void PortalListedByTwoPassages_IsReported()
    {
      // Arrange: The door passage also lists the portal.
      var map = CreatePassageMap();
      map.Passages[0].PortalIds.Add(1);

      // Act: Validate.
      var result = Validate(map);

      // Assert: The double listing is reported.
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPassageLinkMismatch
        && issue.Subjects.SequenceEqual([LilIssueSubject.Portal(1), LilIssueSubject.Passage(1), LilIssueSubject.Passage(2)]));
    }

    [Fact]
    public void OpeningNotBetweenItsAreas_NamesFace()
    {
      // Arrange: Hall's cell at the doorway handed to Room, so both sides lie in Room.
      var map = CreatePassageMap();
      map.Spaces[0].WriteOwner(new LilPoint(1, 0, 0), 2);

      // Act: Validate.
      var result = Validate(map);

      // Assert: The face is named (the stale area bounds are a later check).
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPassageOpeningOutsideAreas
        && issue.Subjects.SequenceEqual([LilIssueSubject.Passage(1), LilIssueSubject.Opening(1), LilIssueSubject.Face(1, new LilFaceRef(new LilPoint(2, 0, 0), EnDimension.X))]));
    }

    [Fact]
    public void OpeningBetweenAreasEitherWayRound_IsAccepted()
    {
      // Arrange: AreaA and AreaB of the door passage swapped.
      var map = CreatePassageMap();
      (map.Passages[0].AreaA, map.Passages[0].AreaB) = (2, 1);

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void OpeningAtPortalEndWithWrongAreas_IsReported()
    {
      // Arrange: The portal passage now runs from Hall instead of Room.
      var map = CreatePassageMap();
      map.Passages[1].AreaA = 1;
      map.Passages[1].Region = null;

      // Act: Validate.
      var result = Validate(map);

      // Assert: The annex doorway (at the portal's To end) is reported.
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPassageOpeningOutsideAreas
        && issue.Subjects.SequenceEqual([LilIssueSubject.Passage(2), LilIssueSubject.Opening(2), LilIssueSubject.Faces(2, AnnexDoor)]));
    }

    [Fact]
    public void OpeningOutsideRegionInAreaASpace_IsReported()
    {
      // Arrange: The door passage gets a Region elsewhere on the wall.
      var map = CreatePassageMap();
      map.Passages[0].Region = new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 1);

      // Act/Assert: The passage, the opening and its rect are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPassageOpeningOutsideRegion, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, HallDoor));
    }
  }

  /// <summary>Portals: enums, sizes, passable ends, cells on each side, shared faces, passage agreement.</summary>
  public sealed class PortalTests
  {
    [Fact]
    public void UndefinedTurn_IsReportedOnce()
    {
      // Arrange: An undefined turn.
      var map = CreatePassageMap();
      map.Portals[0].Turn = (EnQuarterTurn)9;

      // Act/Assert: Only the enum issue (no size follow-up).
      AssertSingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Portal(1));
    }

    [Fact]
    public void EndSizesNotMatchingUnderTurn_AreReported()
    {
      // Arrange: Both ends 2 wide and 1 high, with a quarter turn (needs 1 wide and 2 high on To).
      var map = CreateValidMap();
      var from = new LilFaceRect(EnDimension.X, 4, 0, 0, 2, 1);
      var to = new LilFaceRect(EnDimension.Y, 1, 0, 0, 2, 1);
      map.Portals[0].From = new LilPortalEnd(1, from, EnFaceSide.A);
      map.Portals[0].To = new LilPortalEnd(2, to, EnFaceSide.B);
      map.Portals[0].Turn = EnQuarterTurn.R90;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported with both rects (the moved From end also lands on the wall without an opening).
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPortalEndSizeMismatch
        && issue.Subjects.SequenceEqual([LilIssueSubject.Portal(1), LilIssueSubject.Faces(1, from), LilIssueSubject.Faces(2, to)]));
    }

    [Fact]
    public void EndOnWallWithoutOpening_IsReported()
    {
      // Arrange: The Room end moved onto the Hall/Room wall at y = 1 (blocking, no opening).
      var map = CreatePassageMap();
      var rect = new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 1);
      map.Portals[0].From = new LilPortalEnd(1, rect, EnFaceSide.B);
      map.Passages[1].Region = rect;

      // Act/Assert: The portal and the end's rect are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPortalEndBlocked, LilIssueSubject.Portal(1), LilIssueSubject.Faces(1, rect));
    }

    [Fact]
    public void EndOpeningNotPassableFromItsSide_IsReported()
    {
      // Arrange: The annex doorway passable only from side A; the To end is on side B.
      var map = CreatePassageMap();
      map.Openings[1].PassableFrom = EnOpeningPass.FromSideA;

      // Act: Validate.
      var result = Validate(map);

      // Assert: The end is blocked (the bidirectional passage's side rule fires too).
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPortalEndBlocked
        && issue.Subjects.SequenceEqual([LilIssueSubject.Portal(1), LilIssueSubject.Faces(2, AnnexDoor)]));
    }

    [Fact]
    public void UnownedCellOnEndSide_IsReported()
    {
      // Arrange: Room's cell in front of the portal loses its owner.
      var map = Rebound(WithOwner(CreatePassageMap(), new LilPoint(3, 0, 0), 0));

      // Act: Validate.
      var result = Validate(map);

      // Assert: The portal and the cell are the subjects.
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPortalEndCellInvalid
        && issue.Subjects.SequenceEqual([LilIssueSubject.Portal(1), LilIssueSubject.Cell(1, new LilPoint(3, 0, 0))]));
    }

    [Fact]
    public void SolidCellOnEndSide_IsReported()
    {
      // Arrange: Room's cell in front of the portal made solid.
      var map = CreatePassageMap();
      map.Spaces[0].WriteCell(new LilPoint(3, 0, 0), LilCell.Solid(0));

      // Act: Validate.
      var result = Validate(map);

      // Assert: The portal and the cell are the subjects.
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPortalEndCellInvalid
        && issue.Subjects.SequenceEqual([LilIssueSubject.Portal(1), LilIssueSubject.Cell(1, new LilPoint(3, 0, 0))]));
    }

    [Fact]
    public void TwoPortalsSharingAFaceSide_AreReported()
    {
      // Arrange: A second portal reusing portal 1's ends.
      var map = CreatePassageMap();
      map.Portals.Add(map.Portals[0] with { Id = 2 });

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both of portal 2's ends are reported against portal 1.
      Assert.Equal(2, result.Issues.Count(issue => issue.Code == EnIssueCode.MapPortalEndFaceShared));
      Assert.Contains(result.Issues, issue => issue.Code == EnIssueCode.MapPortalEndFaceShared
        && issue.Subjects.SequenceEqual([LilIssueSubject.Portal(1), LilIssueSubject.Portal(2), LilIssueSubject.Face(1, new LilFaceRef(new LilPoint(4, 0, 0), EnDimension.X))]));
    }

    [Fact]
    public void PortalEndsOnOppositeSidesOfOneFace_AreAccepted()
    {
      // Arrange: A second portal using the same face of Room's edge from side B (the cell beyond, owned).
      var map = CreatePassageMap();
      map.Spaces[0].WriteOwner(new LilPoint(4, 0, 0), 2);
      map.Portals.Add(new LilPortal { Id = 2, From = new LilPortalEnd(1, RoomPortalRect, EnFaceSide.B), To = new LilPortalEnd(1, HallDoor with { Plane = 1 }, EnFaceSide.A) });
      map = Rebound(map);

      // Act/Assert: No portal face issue.
      Assert.DoesNotContain(Validate(map).Issues, issue => issue.Code == EnIssueCode.MapPortalEndFaceShared);
    }

    [Fact]
    public void PortalDirectionDifferentFromPassage_IsReported()
    {
      // Arrange: The portal made one-way; its passage is bidirectional.
      var map = CreatePassageMap();
      map.Portals[0].Direction = EnPassageDirection.OneWay;

      // Act/Assert: The portal and the passage are the subjects.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPortalDirectionMismatch, LilIssueSubject.Portal(1), LilIssueSubject.Passage(2));
    }

    [Fact]
    public void OneWayPortalWithEndsOnWrongAreas_IsReported()
    {
      // Arrange: Portal and passage one-way, but the passage runs Annex → Room (From lies in Room).
      var map = CreatePassageMap();
      map.Portals[0].Direction = EnPassageDirection.OneWay;
      map.Passages[1].Direction = EnPassageDirection.OneWay;
      (map.Passages[1].AreaA, map.Passages[1].AreaB) = (3, 2);
      map.Passages[1].Region = null;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPortalDirectionMismatch, LilIssueSubject.Portal(1), LilIssueSubject.Passage(2));
    }

    [Fact]
    public void OneWayPortalFromAreaAToAreaB_IsAccepted()
    {
      // Arrange: Portal and passage one-way, Room → Annex.
      var map = CreatePassageMap();
      map.Portals[0].Direction = EnPassageDirection.OneWay;
      map.Passages[1].Direction = EnPassageDirection.OneWay;

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    /// <summary>Writes one owner entry raw and returns the map.</summary>
    private static LilMap WithOwner(LilMap map, LilPoint cell, int owner)
    {
      map.Spaces[0].WriteOwner(cell, owner);
      return map;
    }
  }

  /// <summary>Graph node ids in ascending order.</summary>
  private static readonly Guid G1 = new("00000000-0000-0000-0000-000000000001"), G2 = new("00000000-0000-0000-0000-000000000002"), G3 = new("00000000-0000-0000-0000-000000000003");

  /// <summary>
  /// A valid map with an area tree, built through the editor. Space 1: Storey (1, theme "castle", tag
  /// "storey", nodes {G1, G2}, expanded) with children Hall (2, subtheme "keep", node G1, planned) owning
  /// (0..1, 0..1, 0) and Room (3, node G2, finalized) owning (2..3, 0..1, 0); a mountable wall on plane X = 2.
  /// Entities: a POI chest (1) at (0, 0, 0) and a torch (2) anchored at (1, 1, 0), mounted on the wall (XPlus).
  /// Pieces: 0 from the torch, 1 from the hall's cells, 2 from the wall's faces.
  /// </summary>
  private static LilMap CreateTreeMap()
  {
    var editor = new LevelMapEditor(new LilMap(), 1);
    editor.AddSpace();
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.2f });
    var storey = editor.AddArea(new LilAreaSpec { SpaceId = 1, Theme = "castle", Tags = ["storey"], GraphNodeIds = [G1, G2] });
    var hall = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = storey, Subtheme = "keep", GraphNodeIds = [G1] });
    var room = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = storey, GraphNodeIds = [G2] });
    editor.FillOwners(1, Box(0, 0, 0, 1, 1, 0), hall);
    editor.FillOwners(1, Box(2, 0, 0, 3, 1, 0), room);
    editor.FinalizeArea(room);
    editor.FillFaces(1, WallRect, new LilFace(wall, 0, 0, 0));
    editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Poi, Key = "poi.chest", SpaceId = 1, Anchor = new LilPoint(0, 0, 0), Position = new Vector3(0.5f, 0.5f, 0.5f), PoiId = Guid.NewGuid() });
    var torch = editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Key = "prop.torch", SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Mount = EnMount.XPlus, Position = new Vector3(2f, 1.5f, 0.5f) });
    var mesh = editor.Intern("mesh");
    editor.Map.Pieces.Add(new LilPiece { AssetKey = mesh, SpaceId = 1, Source = new LilPieceSource(EnPieceSource.Entity, null, null, torch) });
    editor.Map.Pieces.Add(new LilPiece { AssetKey = mesh, SpaceId = 1, Source = new LilPieceSource(EnPieceSource.Cells, Box(0, 0, 0, 1, 1, 0), null, 0) });
    editor.Map.Pieces.Add(new LilPiece { AssetKey = mesh, SpaceId = 1, Source = new LilPieceSource(EnPieceSource.Faces, null, WallRect, 0) });
    return editor.Map;
  }

  /// <summary>The wall between Hall and Room (plane X = 2, y 0..1, z 0).</summary>
  private static readonly LilFaceRect WallRect = new(EnDimension.X, 2, 0, 0, 2, 1);

  /// <summary>Adds an area raw (no bookkeeping) and returns it.</summary>
  private static LilMapArea AddRawArea(LilMap map, int parentId, int depth, bool removed = false)
  {
    var area = new LilMapArea { Id = map.Areas.Count + 1, SpaceId = 1, ParentId = parentId, Depth = depth, Removed = removed };
    map.Areas.Add(area);
    return area;
  }

  /// <summary>Asserts the result holds an issue of the code with exactly these subjects.</summary>
  private static void AssertHasIssue(LilResult result, EnIssueCode code, params LilIssueSubject[] subjects) =>
    Assert.Contains(result.Issues, issue => issue.Code == code && issue.Subjects.SequenceEqual(subjects));

  /// <summary>The area tree: links, cycles, depth, roles and states, graph node ids, theme path, bounds.</summary>
  public sealed class AreaTreeTests
  {
    [Fact]
    public void TreeMap_HasNoIssues()
    {
      // Act: Validate the tree map.
      var result = Validate(CreateTreeMap());

      // Assert: No issues.
      Assert.Empty(result.Issues);
    }

    [Fact]
    public void UndefinedState_IsReportedOnce()
    {
      // Arrange: An undefined state on the room.
      var map = CreateTreeMap();
      map.Areas[2].State = (EnAreaState)9;

      // Act/Assert: Only the enum issue.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Area(3));
    }

    [Fact]
    public void ChildWithOtherParent_IsReported()
    {
      // Arrange: The storey also lists a root area.
      var map = CreateTreeMap();
      AddRawArea(map, parentId: 0, depth: 0);
      map.Areas[0].ChildIds.Add(4);

      // Act/Assert: The storey and the stray child are named.
      AssertHasIssue(Validate(map), EnIssueCode.MapAreaTreeInvalid, LilIssueSubject.Area(1), LilIssueSubject.Area(4));
    }

    [Fact]
    public void ParentNotListingChild_IsReported()
    {
      // Arrange: A child of the storey that the storey does not list.
      var map = CreateTreeMap();
      AddRawArea(map, parentId: 1, depth: 1);

      // Act/Assert: The child and the parent are named.
      AssertHasIssue(Validate(map), EnIssueCode.MapAreaTreeInvalid, LilIssueSubject.Area(4), LilIssueSubject.Area(1));
    }

    [Fact]
    public void ParentCycle_IsReportedForEveryAreaOnIt_WithoutHanging()
    {
      // Arrange: Storey and room parent each other (consistently listed).
      var map = CreateTreeMap();
      map.Areas[0].ParentId = 3;
      map.Areas[2].ChildIds.Add(1);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both areas on the cycle are reported.
      AssertHasIssue(result, EnIssueCode.MapAreaTreeInvalid, LilIssueSubject.Area(1));
      AssertHasIssue(result, EnIssueCode.MapAreaTreeInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void WrongDepth_IsReported()
    {
      // Arrange: The hall's depth off.
      var map = CreateTreeMap();
      map.Areas[1].Depth = 5;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaDepthMismatch, LilIssueSubject.Area(2));
    }

    [Fact]
    public void PlannedAreaWithChildren_IsReported()
    {
      // Arrange: The storey back to planned while it has children.
      var map = CreateTreeMap();
      map.Areas[0].State = EnAreaState.Planned;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaStateInvalid, LilIssueSubject.Area(1));
    }

    [Fact]
    public void ExpandedAreaWithoutChildren_IsReported()
    {
      // Arrange: The room marked expanded, without children.
      var map = CreateTreeMap();
      map.Areas[2].State = EnAreaState.Expanded;

      // Act/Assert: The state is reported (its node list is then not the empty union either).
      AssertHasIssue(Validate(map), EnIssueCode.MapAreaStateInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void ReservedAreaWithChildren_IsReported()
    {
      // Arrange: The storey made reserved (its node list then breaks the reserved rule too).
      var map = CreateTreeMap();
      map.Areas[0].Role = EnAreaRole.Reserved;

      // Act: Validate.
      var result = Validate(map);

      // Assert: The leaf rule and the node rule are reported.
      AssertHasIssue(result, EnIssueCode.MapAreaStateInvalid, LilIssueSubject.Area(1));
      AssertHasIssue(result, EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(1));
    }

    [Fact]
    public void FinalizedAreaWithTwoNodes_IsReported()
    {
      // Arrange: The finalized room lists two nodes (the storey's union follows, so only the limit breaks).
      var map = CreateTreeMap();
      map.Areas[2].GraphNodeIds = [G2, G3];
      map.Areas[0].GraphNodeIds = [G1, G2, G3];

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void PlannedLeafWithSeveralNodes_IsAccepted()
    {
      // Arrange: The planned hall's contract names two nodes; the storey lists the union.
      var map = CreateTreeMap();
      map.Areas[1].GraphNodeIds = [G1, G3];
      map.Areas[0].GraphNodeIds = [G1, G2, G3];

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsortedOrEmptyNodeIds_AreReported(bool empty)
    {
      // Arrange: The storey's ids reversed, or with an empty id.
      var map = CreateTreeMap();
      map.Areas[0].GraphNodeIds = empty ? [Guid.Empty, G1, G2] : [G2, G1];

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(1));
    }

    [Fact]
    public void ReservedAreaWithNodes_IsReported()
    {
      // Arrange: The room (a finalized leaf) made reserved, keeping its node.
      var map = CreateTreeMap();
      map.Areas[2].Role = EnAreaRole.Reserved;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void ExpandedAreaNotListingChildrensUnion_IsReported()
    {
      // Arrange: The storey forgets the room's node.
      var map = CreateTreeMap();
      map.Areas[0].GraphNodeIds = [G1];

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(1));
    }

    [Fact]
    public void ZoneWithoutSubtheme_IsReported()
    {
      // Arrange: The room sets a zone; nothing above it sets a subtheme.
      var map = CreateTreeMap();
      map.Strings.Add("attic");
      map.Areas[2].Zone = map.Strings.Count - 1;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaThemePathInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void SubthemeWithoutTheme_IsReported()
    {
      // Arrange: The storey drops its theme; the hall keeps its subtheme.
      var map = CreateTreeMap();
      map.Areas[0].Theme = 0;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaThemePathInvalid, LilIssueSubject.Area(2));
    }

    [Fact]
    public void StaleLeafBounds_NameStoredAndExpectedBoxes()
    {
      // Arrange: The hall's bounds one cell short.
      var map = CreateTreeMap();
      var stale = Box(0, 0, 0, 0, 1, 0);
      map.Areas[1].Bounds = stale;

      // Act/Assert: The area, then the stored and expected boxes.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaBoundsNotTight, LilIssueSubject.Area(2), LilIssueSubject.Cells(1, stale), LilIssueSubject.Cells(1, Box(0, 0, 0, 1, 1, 0)));
    }

    [Fact]
    public void MissingParentBounds_AreReported()
    {
      // Arrange: The storey (owning nothing itself) loses the bounds its children give it.
      var map = CreateTreeMap();
      map.Areas[0].Bounds = null;

      // Act/Assert: The expected box spans both children.
      AssertSingleIssue(Validate(map), EnIssueCode.MapAreaBoundsNotTight, LilIssueSubject.Area(1), LilIssueSubject.Cells(1, Box(0, 0, 0, 3, 1, 0)));
    }

    [Fact]
    public void LeafWithoutCells_IsAWarningOnly()
    {
      // Arrange: A new planned child of the storey with no cells.
      var editor = new LevelMapEditor(CreateTreeMap(), 1);
      var empty = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = 1 });

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: One warning; validation still succeeds.
      Assert.True(result.Success);
      var issue = Assert.Single(result.Issues);
      Assert.Equal(EnIssueSeverity.Warning, issue.Severity);
      Assert.Equal(EnIssueCode.MapLeafWithoutCells, issue.Code);
      Assert.Equal([LilIssueSubject.Area(empty)], issue.Subjects);
    }

    [Fact]
    public void ChildInAnotherSpace_IsAccepted()
    {
      // Arrange: A child of the storey in a second space (bigger on the inside), owning cells there.
      var editor = new LevelMapEditor(CreateTreeMap(), 1);
      var inside = editor.AddSpace();
      var child = editor.AddArea(new LilAreaSpec { SpaceId = inside, ParentId = 1 });
      editor.FillOwners(inside, Box(10, 10, 0, 12, 12, 0), child);

      // Act/Assert: No issue; the storey's bounds stay in space 1.
      Assert.Empty(Validate(editor.Map).Issues);
      Assert.Equal(Box(0, 0, 0, 3, 1, 0), editor.Map.Areas[0].Bounds);
    }

    [Fact]
    public void RemovedAreaListingLiveChild_IsReported()
    {
      // Arrange: A removed area that still lists the hall.
      var map = CreateTreeMap();
      AddRawArea(map, parentId: 0, depth: 0, removed: true).ChildIds.Add(2);

      // Act/Assert: The removed area and the hall are named.
      AssertSingleIssue(Validate(map), EnIssueCode.MapRemovedAreaInvalid, LilIssueSubject.Area(4), LilIssueSubject.Area(2));
    }

    [Fact]
    public void RemovedAreaWithBounds_IsReported()
    {
      // Arrange: A removed area that kept its bounds.
      var map = CreateTreeMap();
      AddRawArea(map, parentId: 0, depth: 0, removed: true).Bounds = Box(0, 0, 0, 0, 0, 0);

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapRemovedAreaInvalid, LilIssueSubject.Area(4));
    }
  }

  /// <summary>Ownership: owners are live leaves of the space; boundaries have an owned cell beside them.</summary>
  public sealed class OwnershipTests
  {
    [Fact]
    public void CellOwnedByExpandedArea_IsReported()
    {
      // Arrange: One hall cell handed to the storey (bounds unchanged: the hall keeps its corners).
      var map = CreateTreeMap();
      map.Spaces[0].WriteOwner(new LilPoint(0, 1, 0), 1);

      // Act/Assert: The storey and the cell are named.
      AssertSingleIssue(Validate(map), EnIssueCode.MapOwnerNotLiveLeaf, LilIssueSubject.Area(1), LilIssueSubject.Cell(1, new LilPoint(0, 1, 0)));
    }

    [Fact]
    public void CellOwnedByAreaOfAnotherSpace_IsReported()
    {
      // Arrange: An area of space 2 owning a cell of space 1.
      var editor = new LevelMapEditor(CreateTreeMap(), 1);
      var other = editor.AddArea(new LilAreaSpec { SpaceId = editor.AddSpace() });
      editor.Map.Spaces[0].WriteOwner(new LilPoint(0, 1, 0), other);

      // Act/Assert: The owner and the cell are named.
      AssertHasIssue(Validate(editor.Map), EnIssueCode.MapOwnerNotLiveLeaf, LilIssueSubject.Area(other), LilIssueSubject.Cell(1, new LilPoint(0, 1, 0)));
    }

    [Fact]
    public void BoundaryWithoutOwnedCell_IsReported()
    {
      // Arrange: A wall face far from any owned cell.
      var map = CreateTreeMap();
      var face = new LilFaceRef(new LilPoint(10, 10, 0), EnDimension.X);
      map.Spaces[0].WriteFace(face, new LilFace(1, 0, 0, 0));

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapBoundaryWithoutOwnedCell, LilIssueSubject.Face(1, face));
    }

    [Fact]
    public void BoundaryWithOwnedCellOnOneSide_IsAccepted()
    {
      // Arrange: A wall on the hall's outer face (plane X = 0; the cell beyond is unowned).
      var map = CreateTreeMap();
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X), new LilFace(1, 0, 0, 0));

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }
  }

  /// <summary>Entities: anchor, position, key, POI link, mount plane and support.</summary>
  public sealed class EntityTests
  {
    [Fact]
    public void MissingKey_IsReported()
    {
      // Arrange: The chest loses its key.
      var map = CreateTreeMap();
      map.Entities[0].Key = 0;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEntityKeyMissing, LilIssueSubject.Entity(1));
    }

    [Theory]
    [InlineData(0, "null")]   // POI without id
    [InlineData(0, "empty")]  // POI with empty id
    [InlineData(1, "set")]    // prop with id
    public void PoiLinkMismatch_IsReported(int index, string poiId)
    {
      // Arrange: The PoiId.
      var map = CreateTreeMap();
      map.Entities[index].PoiId = poiId switch { "null" => null, "empty" => Guid.Empty, _ => Guid.NewGuid() };

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEntityPoiMismatch, LilIssueSubject.Entity(index + 1));
    }

    [Fact]
    public void DuplicatePoi_IsReported()
    {
      // Arrange: The torch turned into a POI realizing the chest's POI.
      var map = CreateTreeMap();
      map.Entities[1].Kind = EnEntityKind.Poi;
      map.Entities[1].PoiId = map.Entities[0].PoiId;

      // Act/Assert: Both entities are named.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEntityPoiDuplicate, LilIssueSubject.Entity(1), LilIssueSubject.Entity(2));
    }

    [Fact]
    public void PositionOutsideAnchor_IsReported()
    {
      // Arrange: The chest's position two cells away from its anchor.
      var map = CreateTreeMap();
      map.Entities[0].Position = new Vector3(2.5f, 0.5f, 0.5f);

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEntityPositionOutsideAnchor, LilIssueSubject.Entity(1));
    }

    [Fact]
    public void PositionOnAnchorEdgeWithinEpsilon_IsAccepted()
    {
      // Arrange: The chest's position just past the anchor's max corner, within the epsilon.
      var map = CreateTreeMap();
      map.Entities[0].Position = new Vector3(1 + MapTolerances.PositionEpsilon / 2, 0.5f, 0.5f);

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Fact]
    public void AnchorOutsideSpaceBounds_IsReported()
    {
      // Arrange: The chest moved far outside the space.
      var map = CreateTreeMap();
      map.Entities[0].Anchor = new LilPoint(10, 10, 0);
      map.Entities[0].Position = new Vector3(10.5f, 10.5f, 0.5f);

      // Act/Assert: The entity and its anchor are named.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEntityAnchorInvalid, LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(10, 10, 0)));
    }

    [Fact]
    public void SolidAnchor_IsReported()
    {
      // Arrange: The chest's cell made solid.
      var map = CreateTreeMap();
      map.Spaces[0].WriteCell(new LilPoint(0, 0, 0), LilCell.Solid(0));

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEntityAnchorInvalid, LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(0, 0, 0)));
    }

    [Fact]
    public void UnownedAnchor_IsReported()
    {
      // Arrange: The chest's cell freed (the hall keeps its other corners, so bounds are unchanged).
      var map = CreateTreeMap();
      map.Spaces[0].WriteOwner(new LilPoint(0, 0, 0), 0);

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEntityAnchorInvalid, LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(0, 0, 0)));
    }

    [Fact]
    public void MountedEntityOffPlane_IsReported()
    {
      // Arrange: The torch pulled 10 cm off the wall.
      var map = CreateTreeMap();
      map.Entities[1].Position = new Vector3(1.9f, 1.5f, 0.5f);

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEntityMountOffPlane, LilIssueSubject.Entity(2));
    }

    [Fact]
    public void MountedEntityWithoutSupport_IsReported()
    {
      // Arrange: The torch hung on the open north face of its cell.
      var map = CreateTreeMap();
      map.Entities[1].Mount = EnMount.YPlus;
      map.Entities[1].Position = new Vector3(1.5f, 2f, 0.5f);

      // Act/Assert: The entity and its anchor are named.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEntityMountUnsupported, LilIssueSubject.Entity(2), LilIssueSubject.Cell(1, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void UndefinedMount_IsReportedOnce()
    {
      // Arrange: An undefined mount on the torch.
      var map = CreateTreeMap();
      map.Entities[1].Mount = (EnMount)30;

      // Act/Assert: Only the enum issue.
      AssertSingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Entity(2));
    }
  }

  /// <summary>Pieces: source shape and space, values.</summary>
  public sealed class PieceTests
  {
    [Theory]
    [InlineData(1, "noBox")]     // Cells without a box
    [InlineData(2, "box")]       // Faces with a box as well
    [InlineData(0, "rect")]      // Entity with a rect
    [InlineData(1, "id")]        // Cells with an id
    public void SourceShapeNotFittingKind_IsReported(int index, string change)
    {
      // Arrange: Break one piece's source.
      var map = CreateTreeMap();
      var source = map.Pieces[index].Source;
      map.Pieces[index].Source = change switch
      {
        "noBox" => source with { Box = null },
        "box" => source with { Box = Box(0, 0, 0, 0, 0, 0) },
        "rect" => source with { Rect = WallRect },
        _ => source with { Id = 1 },
      };

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPieceSourceInvalid, LilIssueSubject.Piece(index));
    }

    [Fact]
    public void SourceObjectInAnotherSpace_IsReported()
    {
      // Arrange: The torch's piece moved to a second (empty) space.
      var map = CreateTreeMap();
      map.Spaces.Add(new LilSpace { Id = 2 });
      map.Pieces[0].SpaceId = 2;

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPieceSourceInvalid, LilIssueSubject.Piece(0));
    }

    [Fact]
    public void NoneSourceWithNothingSet_IsAccepted()
    {
      // Arrange: A transition piece tied to no element.
      var map = CreateTreeMap();
      map.Pieces.Add(new LilPiece { AssetKey = map.Pieces[0].AssetKey, SpaceId = 1 });

      // Act/Assert: No issue.
      Assert.Empty(Validate(map).Issues);
    }

    [Theory]
    [InlineData("asset")]
    [InlineData("variant")]
    [InlineData("scale")]
    public void InvalidValues_AreReported(string change)
    {
      // Arrange: Break one value of the torch's piece.
      var map = CreateTreeMap();
      var piece = map.Pieces[0];
      switch (change)
      {
        case "asset": piece.AssetKey = 0; break;
        case "variant": piece.Variant = -1; break;
        default: piece.Scale = new Vector3(1, 0, 1); break;
      }

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapPieceValueInvalid, LilIssueSubject.Piece(0));
    }
  }

  /// <summary>Id lists inside objects are strictly ascending.</summary>
  public sealed class OrderingTests
  {
    [Fact]
    public void UnsortedChildIds_AreReported()
    {
      // Arrange: The storey lists its children backwards.
      var map = CreateTreeMap();
      map.Areas[0].ChildIds = [3, 2];

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapIdListNotAscending, LilIssueSubject.Area(1));
    }

    [Fact]
    public void RepeatedTag_IsReported()
    {
      // Arrange: The storey's tag twice.
      var map = CreateTreeMap();
      map.Areas[0].Tags.Add(map.Areas[0].Tags[0]);

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapIdListNotAscending, LilIssueSubject.Area(1));
    }

    [Fact]
    public void RepeatedPassageElement_IsReported()
    {
      // Arrange: The portal passage lists its opening twice.
      var map = CreatePassageMap();
      map.Passages[1].OpeningIds.Add(2);

      // Act/Assert: Reported.
      AssertSingleIssue(Validate(map), EnIssueCode.MapIdListNotAscending, LilIssueSubject.Passage(2));
    }
  }
}
