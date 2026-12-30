using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Tests.Helpers;
using LostInLimbo.LevelGen.Tests.Generator.Graph;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Validator.MapValidatorFixtures;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Annexed;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Passages;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Storey;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Tests the object checks of map validation stage 3 (<see cref="MapObjectChecks"/>) through
/// <see cref="MapValidator"/>: each check, broken once on the valid map, reports its code.
/// </summary>
public sealed class MapObjectChecksTests
{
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

  /// <summary>Opening values: enums, kind vs axis, locks, inset, frame.</summary>
  public sealed class OpeningValueTests
  {
    [Fact]
    public void UndefinedKind_IsReportedOnceWithoutAxisFollowUp()
    {
      // Arrange: An undefined opening kind.
      var map = Annexed.Create();
      map.Openings[0].Kind = (EnOpeningKind)99;

      // Act/Assert: Only the enum issue.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void UndefinedFront_IsReported()
    {
      // Arrange: An undefined Front.
      var map = Annexed.Create();
      map.Openings[0].Front = (EnFaceSide)2;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Opening(1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DressingOnASecretOpening_IsReported(bool front)
    {
      // Arrange: The secret doorway of the full map with a dressing on one side.
      var map = FullyPopulated.Create();
      var door = map.Openings.Single(opening => opening is { Secret: true, Removed: false });
      if (front) door.DressingFront = 1;
      else door.DressingBack = 1;

      // Act/Assert: Reported; its window has dressings too, but isn't secret.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOpeningDressingInvalid, LilIssueSubject.Opening(door.Id));
    }

    [Fact]
    public void UndefinedPassableFrom_IsReported()
    {
      // Arrange: An undefined PassableFrom.
      var map = Annexed.Create();
      map.Openings[0].PassableFrom = (EnOpeningPass)7;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void HatchOnXFaces_IsReported()
    {
      // Arrange: The doorway turned into a hatch.
      var map = Annexed.Create();
      map.Openings[0].Kind = EnOpeningKind.Hatch;

      // Act/Assert: The opening and its rect are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOpeningKindAxisMismatch, LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, DoorRect));
    }

    [Fact]
    public void HoleOnXFaces_IsAccepted()
    {
      // Arrange: The doorway turned into a hole (any axis; passes movement, so the portal stays usable).
      var map = Annexed.Create();
      map.Openings[0].Kind = EnOpeningKind.Hole;

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LocksUnsortedOrRepeated_AreReported(bool repeated)
    {
      // Arrange: Two locks out of order, or the same lock twice.
      var map = Annexed.Create();
      var low = new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("00000000-0000-0000-0000-000000000001") };
      var high = new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("00000000-0000-0000-0000-000000000002") };
      map.Openings[0].Locks = repeated ? [low, low] : [high, low];

      // Act/Assert: One issue for the opening.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOpeningLocksNotSorted, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void SortedLocks_AreAccepted()
    {
      // Arrange: Two locks in order.
      var map = Annexed.Create();
      map.Openings[0].Locks =
      [
        new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("00000000-0000-0000-0000-000000000001") },
        new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("00000000-0000-0000-0000-000000000002") },
      ];

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void UndefinedLockType_IsReported()
    {
      // Arrange: A lock with an undefined type.
      var map = Annexed.Create();
      map.Openings[0].Locks = [new LilCondition { Type = (EnConditionType)9, RequiresPoi = GraphTestCreate.Id(1) }];

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Opening(1));
    }

    [Theory]
    [InlineData(0.6f, 0f, 0.5f, 0f)] // no clear width (rect is 1 m wide)
    [InlineData(0f, 1f, 0f, 1f)]     // no clear height (rect is 2 m high)
    [InlineData(-0.1f, 0f, 0f, 0f)]  // negative margin
    public void InvalidInset_IsReported(float minU, float minV, float maxU, float maxV)
    {
      // Arrange: The inset.
      var map = Annexed.Create();
      map.Openings[0].Inset = new LilInset(minU, minV, maxU, maxV);

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOpeningInsetInvalid, LilIssueSubject.Opening(1));
    }

    [Theory]
    [InlineData(-0.01f, false)]
    [InlineData(0.5f, false)]
    [InlineData(0f, true)]
    [InlineData(0.499f, true)]
    public void FrameProtrusion_OutsideItsRange_IsReported(float protrusion, bool valid)
    {
      // Arrange: How far the doorway's frame stands out.
      var map = Annexed.Create();
      map.Openings[0].FrameProtrusion = protrusion;

      // Act: Validate the map.
      var result = Validate(map);

      // Assert: Clean within [0, 0.5) m, otherwise one issue naming the opening.
      if (valid) IssueAssert.Clean(result);
      else IssueAssert.SingleIssue(result, EnIssueCode.MapOpeningFrameInvalid, LilIssueSubject.Opening(1));
    }

    [Theory]
    [InlineData(0.1f, 0.05f, 0.1f, 0.05f, true)] // as wide as the inset
    [InlineData(0f, 0f, 0f, 0f, true)]
    [InlineData(0.11f, 0f, 0f, 0f, false)]
    [InlineData(0f, 0.06f, 0f, 0f, false)]
    [InlineData(0f, 0f, 0.11f, 0f, false)]
    [InlineData(0f, 0f, 0f, 0.06f, false)]
    [InlineData(-0.01f, 0f, 0f, 0f, false)]
    public void FrameWiderThanItsInset_IsReported(float minU, float minV, float maxU, float maxV, bool valid)
    {
      // Arrange: The doorway with an inset and a frame.
      var map = Annexed.Create();
      (map.Openings[0].Inset, map.Openings[0].Frame) = (new LilInset(0.1f, 0.05f, 0.1f, 0.05f), new LilInset(minU, minV, maxU, maxV));

      // Act: Validate the map.
      var result = Validate(map);

      // Assert: Clean when every side fits, otherwise one issue naming the opening.
      if (valid) IssueAssert.Clean(result);
      else IssueAssert.SingleIssue(result, EnIssueCode.MapOpeningFrameInvalid, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void InsetLeavingSmallClearArea_IsAValidInsetButTooSmallADoorway()
    {
      // Arrange: Margins that leave 0.1 m by 0.2 m.
      var map = Annexed.Create();
      map.Openings[0].Inset = new LilInset(0.45f, 0.9f, 0.45f, 0.9f);

      // Act/Assert: The inset itself is accepted (no MapOpeningInsetInvalid); the doorway is too small to walk through.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOpeningTooSmall, LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, DoorRect));
    }

    [Theory]
    [InlineData(-0.01f, true, false)]
    [InlineData(0.5f, true, false)]
    [InlineData(0f, true, true)]
    [InlineData(0.499f, true, true)]
    [InlineData(0.1f, false, false)]
    [InlineData(0f, false, true)]
    public void DressingDepth_OutsideItsRangeOrWithoutADressing_IsReported(float depth, bool isDressed, bool valid)
    {
      foreach (var isBack in new[] { false, true })
      {
        // Arrange: The depth on one side of the doorway; the side without a dressing isn't helped by one on the other.
        var map = Annexed.Create();
        map.Strings.Add("test.dressing");
        var (dressed, bare) = (map.Strings.Count - 1, 0);
        var (own, other) = isDressed ? (dressed, bare) : (bare, dressed);
        var opening = map.Openings[0];
        if (isBack) (opening.DressingBackDepth, opening.DressingBack, opening.DressingFront) = (depth, own, other);
        else (opening.DressingFrontDepth, opening.DressingFront, opening.DressingBack) = (depth, own, other);

        // Act: Validate the map.
        var result = Validate(map);

        // Assert: Clean within [0, 0.5) m and with a dressing; otherwise one issue naming the opening.
        if (valid) IssueAssert.Clean(result);
        else IssueAssert.SingleIssue(result, EnIssueCode.MapOpeningDressingInvalid, LilIssueSubject.Opening(1));
      }
    }

    /// <summary>Doorways and arches that can be passed, locked or hidden in different ways, by name, and whether they are valid.</summary>
    private static readonly Dictionary<string, (Action<LilOpening> Change, bool Valid)> Passes = new()
    {
      ["arch"] = (opening => opening.Kind = EnOpeningKind.Arch, true),
      ["one-way arch"] = (opening => (opening.Kind, opening.PassableFrom) = (EnOpeningKind.Arch, EnOpeningPass.FromSideA), false),
      ["arch nobody can pass"] = (opening => (opening.Kind, opening.PassableFrom) = (EnOpeningKind.Arch, EnOpeningPass.None), false),
      ["locked arch"] = (opening => (opening.Kind, opening.Locks) = (EnOpeningKind.Arch, [Lock()]), false),
      ["secret arch"] = (opening => (opening.Kind, opening.Secret) = (EnOpeningKind.Arch, true), false),
      ["doorway nobody can pass"] = (opening => opening.PassableFrom = EnOpeningPass.None, true),
      ["locked doorway nobody can pass"] = (opening => (opening.PassableFrom, opening.Locks) = (EnOpeningPass.None, [Lock()]), false),
      ["locked one-way doorway"] = (opening => (opening.PassableFrom, opening.Locks) = (EnOpeningPass.FromSideB, [Lock()]), true),
    };

    /// <summary>A lock.</summary>
    private static LilCondition Lock() => new() { Type = EnConditionType.ReqSolution, RequiresPoi = GraphTestCreate.Id(1) };

    /// <summary>Names of <see cref="Passes"/>.</summary>
    public static TheoryData<string> PassNames => new(Passes.Keys);

    [Theory]
    [MemberData(nameof(PassNames))]
    public void PassLocksAndSecrecy_ThatDontGoTogether_AreReported(string name)
    {
      // Arrange: The doorway between hall and room, now without a passage.
      var (change, valid) = Passes[name];
      var map = Passages.Create();
      map.Passages[0].Removed = true;
      map.Openings[0].PassageId = 0;
      change(map.Openings[0]);

      // Act: Validate the map.
      var result = Validate(map);

      // Assert: At most one issue, on the opening.
      if (valid) IssueAssert.Clean(result);
      else IssueAssert.SingleIssue(result, EnIssueCode.MapOpeningPassInvalid, LilIssueSubject.Opening(1));
    }

    [Fact]
    public void RemovedOpening_IsNotChecked()
    {
      // Arrange: A removed opening with an undefined kind, a bad inset and a repeated lock.
      var map = Annexed.Create();
      var poi = GraphTestCreate.Id(1);
      map.Openings.Add(new LilOpening
      {
        Id = 2, Removed = true, SpaceId = 1, Rect = DoorRect, Kind = (EnOpeningKind)99, Inset = new LilInset(-1, 0, 0, 0),
        Locks = [new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = poi },
          new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = poi }],
      });

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }
  }

  /// <summary>Opening rects: bounds and the faces they cover.</summary>
  public sealed class OpeningFaceTests
  {
    [Fact]
    public void RectOutsideSpaceBounds_IsReported()
    {
      // Arrange: A window on plane X = 5, one plane past the bounds' max edge, with its face cut raw.
      var map = Annexed.Create();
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
      var map = Annexed.Create();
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
      var map = Annexed.Create();
      var face = new LilFaceRef(new LilPoint(4, 0, 0), EnDimension.X);
      map.Spaces[0].WriteFace(face, new LilFace(Wall, 1, 0, 1));

      // Act/Assert: The opening and the face are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOpeningFaceMismatch, LilIssueSubject.Opening(1), LilIssueSubject.Face(1, face));
    }

    [Fact]
    public void FaceInOtherSpaceReferencingOpening_IsReported()
    {
      // Arrange: A wall face between two annex cells (space 2) references it.
      var map = Annexed.Create();
      var face = new LilFaceRef(new LilPoint(1, 0, 0), EnDimension.X);
      map.Spaces[1].WriteFace(face, new LilFace(Wall, 0, 0, 1));

      // Act/Assert: The opening and the face in space 2 are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOpeningFaceMismatch, LilIssueSubject.Opening(1), LilIssueSubject.Face(2, face));
    }

    [Fact]
    public void RectOnNonBlockingBoundary_IsReported()
    {
      // Arrange: Both doorway faces turned into a curtain (blocks nothing).
      var map = Annexed.Create();
      var curtain = AddBoundaryType(map, "curtain", EnBoundaryKind.Wall, EnBoundaryFlags.None);
      map.Spaces[0].WriteFace(DoorBottom, new LilFace(curtain, 1, 0, 1));
      map.Spaces[0].WriteFace(DoorTop, new LilFace(curtain, 1, 0, 1));

      // Act/Assert: One issue naming the first face.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOpeningFaceNotBlocking, LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, DoorRect),
        LilIssueSubject.Face(1, DoorBottom));
    }

    [Fact]
    public void RectWithMixedBoundaryTypes_IsReported()
    {
      // Arrange: The doorway's top face gets a second blocking wall type.
      var map = Annexed.Create();
      var brick = AddBoundaryType(map, "brick", EnBoundaryKind.Wall, EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight);
      map.Spaces[0].WriteFace(DoorTop, new LilFace(brick, 1, 0, 1));

      // Act/Assert: The opening, its rect and the differing face are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOpeningMixedBoundaryTypes, LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, DoorRect),
        LilIssueSubject.Face(1, DoorTop));
    }
  }

  /// <summary>Opening insets against what perpendicular boundaries cover of their rects (a warning).</summary>
  public sealed class OpeningInsetCoverTests
  {
    /// <summary>A window in the south-west corner of <see cref="OneRoom"/>: plane Y = 0, x 0, z 1, beside the 0.2 m west wall.</summary>
    private static readonly LilFaceRect CornerWindow = new(EnDimension.Y, 0, 0, 1, 1, 1);

    /// <summary><see cref="OneRoom"/> with the corner window of an inset added (opening 3).</summary>
    private static LevelMapEditor WithCornerWindow(LilInset inset)
    {
      var editor = OneRoom.CreateEditor();
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = CornerWindow, Kind = EnOpeningKind.Window, Inset = inset });
      return editor;
    }

    [Fact]
    public void CornerWindow_InsetBelowHalfTheWall_IsAWarningOnly()
    {
      // Arrange: A 0.05 m inset at the corner, where the west wall covers 0.1 m.
      var editor = WithCornerWindow(new LilInset(0.05f, 0.05f, 0.05f, 0.05f));

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: One warning naming the opening and its rect; validation still succeeds.
      IssueAssert.Success(result);
      var issue = Assert.Single(result.Issues);
      Assert.True(issue is { IsError: false, Code: EnIssueCode.MapOpeningInsetCovered }, $"Issue: {issue.Severity} {issue.Code}.");
      Assert.Equal([LilIssueSubject.Opening(3), LilIssueSubject.Faces(1, CornerWindow)], issue.Subjects);
      var edges = issue.Message[(issue.Message.LastIndexOf(": ", StringComparison.Ordinal) + 2)..];
      Assert.True(edges.StartsWith("MinU", StringComparison.Ordinal) && !edges.Contains("MaxU", StringComparison.Ordinal) && !edges.Contains('V'),
        $"Message: {issue.Message}");
    }

    [Fact]
    public void CornerWindow_InsetPastTheWall_IsClean()
    {
      // Arrange: Half the wall plus a frame on the corner side.
      var editor = WithCornerWindow(new LilInset(0.15f, 0.05f, 0.05f, 0.05f));

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(editor.Map));
    }

    [Fact]
    public void WindowInTheUpperCorner_IsCheckedAtItsOtherTwoEdges()
    {
      // Arrange: A window beside the east wall and under the ceiling, no inset.
      var editor = OneRoom.CreateEditor();
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 3, 2, 1, 1), Kind = EnOpeningKind.Window });

      // Act: Validate.
      var issue = Assert.Single(Validate(editor.Map).Issues);

      // Assert: A warning naming exactly those edges.
      Assert.Equal(EnIssueCode.MapOpeningInsetCovered, issue.Code);
      var edges = issue.Message[(issue.Message.LastIndexOf(": ", StringComparison.Ordinal) + 2)..];
      Assert.True(edges.StartsWith("MaxU", StringComparison.Ordinal) && edges.Contains("MaxV", StringComparison.Ordinal) && !edges.Contains("Min", StringComparison.Ordinal),
        $"Message: {issue.Message}");
    }

    [Fact]
    public void WindowOnTheFloorRow_IsCheckedAtItsBottom()
    {
      // Arrange: A window on plane Y = 0, x 2, z 0 (the 0.25 m floor slab under it), no inset.
      var editor = OneRoom.CreateEditor();
      var rect = new LilFaceRect(EnDimension.Y, 0, 2, 0, 1, 1);
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = rect, Kind = EnOpeningKind.Window });

      // Act/Assert: A warning naming its bottom edge.
      var result = Validate(editor.Map);
      var issue = Assert.Single(result.Issues);
      Assert.True(issue.Code == EnIssueCode.MapOpeningInsetCovered && issue.Message.Contains("MinV", StringComparison.Ordinal),
        $"Issue: {issue.Code}: {issue.Message}");
    }

    [Fact]
    public void DoorwayBottom_BelowTheFloorTop_IsNotChecked()
    {
      // Arrange: OneRoom's doorway stands on the 0.25 m slab with a zero inset (threshold below the floor top).
      var map = OneRoom.Create();

      // Act/Assert: No issue: the threshold has its own rule.
      Assert.True(map.Openings[0] is { Kind: EnOpeningKind.Doorway, Inset.MinV: 0f }, "The fixture changed.");
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void HoleBesideAWall_IsNotChecked()
    {
      // Arrange: A hole in the floor slab at the corner cell (0, 0), beside two walls, with no inset.
      var editor = OneRoom.CreateEditor();
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Z, 0, 0, 0, 1, 1), Kind = EnOpeningKind.Hole });

      // Act/Assert: No inset warning: a hole has no frame.
      Assert.DoesNotContain(Validate(editor.Map).Issues, issue => issue.Code == EnIssueCode.MapOpeningInsetCovered);
    }

    [Fact]
    public void RemovedOpening_IsNotChecked()
    {
      // Arrange: The corner window with no inset, removed.
      var editor = WithCornerWindow(default);
      editor.RemoveOpening(3);

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(editor.Map));
    }
  }

  /// <summary>Features: enums, direction, mount and support.</summary>
  public sealed class FeatureTests
  {
    [Fact]
    public void UndefinedMount_IsReportedOnce()
    {
      // Arrange: An undefined mount.
      var map = Annexed.Create();
      map.Features[0].Mount = (EnMount)42;

      // Act/Assert: Only the enum issue.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void UndefinedKind_IsReportedOnce()
    {
      // Arrange: An undefined kind.
      var map = Annexed.Create();
      map.Features[0].Kind = (EnFeatureKind)42;

      // Act/Assert: Only the enum issue.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Feature(1));
    }

    [Theory]
    [InlineData(EnFeatureKind.Ladder, EnDir.N)]     // ladders take no direction
    [InlineData(EnFeatureKind.Stairs, null)]        // stairs need one
    [InlineData(EnFeatureKind.Ramp, EnDir.NE)]      // and it is cardinal
    public void InvalidDirection_IsReported(EnFeatureKind kind, EnDir? direction)
    {
      // Arrange: The kind and direction.
      var map = Annexed.Create();
      map.Features[0].Kind = kind;
      map.Features[0].Direction = direction;
      if (kind == EnFeatureKind.Stairs) map.Features[0].Shape = EnFeatureShape.Straight;

      // Act/Assert: Reported (the rise is not checked without a direction).
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureDirectionInvalid, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void StairsWithCardinalDirection_AreAccepted()
    {
      // Arrange: Straight stairs going north (with no floor below, so only their rise is reported).
      var map = Annexed.Create();
      map.Features[0].Kind = EnFeatureKind.Stairs;
      map.Features[0].Direction = EnDir.N;
      map.Features[0].Shape = EnFeatureShape.Straight;

      // Act/Assert: No direction or shape issue.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureRiseUnfit, LilIssueSubject.Feature(1));
    }

    [Theory]
    [InlineData(EnFeatureKind.Ladder, EnMount.Ceiling)]
    [InlineData(EnFeatureKind.Rope, EnMount.XPlus)]
    [InlineData(EnFeatureKind.Ramp, EnMount.Floor)]
    public void MountNotAllowedForKind_IsReported(EnFeatureKind kind, EnMount mount)
    {
      // Arrange: The kind and mount (ramps get their direction).
      var map = Annexed.Create();
      map.Features[0].Kind = kind;
      map.Features[0].Mount = mount;
      if (kind.NeedsDirection()) map.Features[0].Direction = EnDir.N;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureMountInvalid, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void LadderOnMountableWall_IsAccepted()
    {
      // Arrange: The ladder hung on the east wall (plane X = 4).
      var map = Annexed.Create();
      map.Features[0].Mount = EnMount.XPlus;

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void LadderAgainstSolidCells_IsAccepted()
    {
      // Arrange: Solid cells north of the ladder; the ladder hangs on them.
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(3, 4, 0), LilCell.Solid(0));
      map.Spaces[0].WriteCell(new LilPoint(3, 4, 1), LilCell.Solid(0));
      map.Features[0].Mount = EnMount.YPlus;
      map = Rebound(map);

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void LadderWithoutSupport_NamesFirstBadCell()
    {
      // Arrange: The ladder hung on its open south side.
      var map = Annexed.Create();
      map.Features[0].Mount = EnMount.YMinus;

      // Act/Assert: The feature and its bottom cell are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureMountUnsupported, LilIssueSubject.Feature(1),
        LilIssueSubject.Cell(1, new LilPoint(3, 3, 0)));
    }

    [Fact]
    public void LadderPartlySupported_NamesUnsupportedCell()
    {
      // Arrange: Only the bottom cell north of the ladder is solid.
      var map = Annexed.Create();
      map.Spaces[0].WriteCell(new LilPoint(3, 4, 0), LilCell.Solid(0));
      map.Features[0].Mount = EnMount.YPlus;
      map = Rebound(map);

      // Act/Assert: The top cell lacks support.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureMountUnsupported, LilIssueSubject.Feature(1),
        LilIssueSubject.Cell(1, new LilPoint(3, 3, 1)));
    }

    [Fact]
    public void RopeOnOpenCeiling_IsReported()
    {
      // Arrange: The ladder turned into a rope tied to a ceiling that is not there.
      var map = Annexed.Create();
      map.Features[0].Kind = EnFeatureKind.Rope;
      map.Features[0].Mount = EnMount.Ceiling;

      // Act/Assert: The top cell is named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureMountUnsupported, LilIssueSubject.Feature(1),
        LilIssueSubject.Cell(1, new LilPoint(3, 3, 1)));
    }

    [Fact]
    public void RopeUnderSlab_IsAccepted()
    {
      // Arrange: A rope tied to a slab (mountable) above its top cell.
      var map = Annexed.Create();
      var beam = AddBoundaryType(map, "beam", EnBoundaryKind.Slab, EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable);
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(3, 3, 2), EnDimension.Z), new LilFace(beam, 0, 0, 0));
      map.Features[0].Kind = EnFeatureKind.Rope;
      map.Features[0].Mount = EnMount.Ceiling;

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }
  }

  /// <summary>Stairs and ladders: shapes, inner and outer boxes, walking widths and rises.</summary>
  public sealed class StairsTests
  {
    /// <summary>The 3 m stairs storey with a straight flight 1 wide, 5 long unless given, and 4 high, climbing north from (2, 2, 0) (feature 1).</summary>
    private static LevelMapEditor WithStraight(int length = 5)
    {
      var editor = TestMaps.Stairs.CreateEditor(3);
      editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, length, 4)), EnDir.N));
      return editor;
    }

    /// <summary>The issues of the two stairs codes, in order.</summary>
    private static EnIssueCode[] StairsCodes(LilResult result) => result.Issues
      .Where(issue => issue.Code is EnIssueCode.MapFeatureShapeInvalid or EnIssueCode.MapFeatureRiseUnfit).Select(issue => issue.Code).ToArray();

    [Fact]
    public void Validate_StraightThatFits_HasNoStairsIssue()
    {
      // Act/Assert: The designed box between 0.25 m slabs.
      Assert.True(StairsCodes(Validate(WithStraight().Map)).Length == 0, "A fitting staircase is reported.");
    }

    [Theory]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.None)]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Spiral)]
    [InlineData(EnFeatureKind.Ramp, EnFeatureShape.Straight)]
    public void Validate_RawUnsuitedShape_ReportsShapeInvalidOnly(EnFeatureKind kind, EnFeatureShape shape)
    {
      // Arrange: The staircase's kind or shape written raw (a 1 × 5 spiral is not 2 × 2).
      var map = WithStraight().Map;
      map.Features[0].Kind = kind;
      map.Features[0].Shape = shape;

      // Act/Assert: Its shape is reported, and its rise is not checked.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureShapeInvalid, LilIssueSubject.Feature(1));
    }

    [Theory]
    [InlineData(float.NaN, 0f)]
    [InlineData(0.9f, 0.1f)]
    [InlineData(-0.1f, 1f)]
    [InlineData(0f, 1.1f)]
    public void Validate_RawBadInnerBox_ReportsFeatureInnerInvalid(float minX, float maxX)
    {
      // Arrange: The staircase's inner box written raw: not finite, inverted, or outside [0, box size] on X.
      var map = WithStraight().Map;
      var feature = map.Features[0];
      feature.InnerMin = feature.InnerMin with { X = minX };
      feature.InnerMax = feature.InnerMax with { X = maxX };

      // Act/Assert: Reported, once.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureInnerInvalid, LilIssueSubject.Feature(1));
    }

    [Theory]
    [InlineData(float.NaN, 1f)]
    [InlineData(0.9f, 0.1f)]
    [InlineData(-0.1f, 1f)]
    [InlineData(0f, 1.1f)]
    public void Validate_RawBadOuterBox_ReportsFeatureOuterInvalidOnly(float minX, float maxX)
    {
      // Arrange: The staircase's outer box written raw: not finite, inverted, or outside [0, box size] on X.
      var map = WithStraight().Map;
      var feature = map.Features[0];
      feature.OuterMin = feature.OuterMin with { X = minX };
      feature.OuterMax = feature.OuterMax with { X = maxX };

      // Act/Assert: Reported once; the inner box isn't judged against it.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureOuterInvalid, LilIssueSubject.Feature(1));
    }

    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    public void Validate_RawFlatOuterBox_ReportsFeatureOuterInvalidOnly(EnDimension axis)
    {
      // Arrange: A free-standing sized ladder, made flat on one axis raw (both boxes).
      var editor = TestMaps.Stairs.CreateEditor(3);
      editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, 1, 3)),
        OuterMin = new Vector3(0.3f, 0.3f, 0f), OuterMax = new Vector3(0.7f, 0.5f, 3f),
      });
      var feature = editor.Map.Features[0];
      feature.OuterMax = axis == EnDimension.X ? feature.OuterMax with { X = feature.OuterMin.X } : feature.OuterMax with { Y = feature.OuterMin.Y };
      (feature.InnerMin, feature.InnerMax) = (feature.OuterMin, feature.OuterMax);

      // Act/Assert: A feature has a volume.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapFeatureOuterInvalid, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void Validate_RawOuterBoxReachingTheNextFlight_IsNotTestedForOverlaps()
    {
      // Arrange: A second flight beside the first, whose outer box is then written raw 0.5 m into the second's cells.
      var editor = WithStraight();
      editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, new LilBox(new LilPoint(3, 2, 0), new LilPoint(1, 5, 4)), EnDir.N));
      editor.Map.Features[0].OuterMax = editor.Map.Features[0].OuterMax with { X = 1.5f };

      // Act/Assert: Only its box is reported, not a hit between the two.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapFeatureOuterInvalid, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void Validate_RawInnerBoxPastTheOuterBox_ReportsFeatureInnerInvalid()
    {
      // Arrange: The staircase narrowed raw, its inner box left as wide as its box.
      var map = WithStraight().Map;
      map.Features[0].OuterMax = map.Features[0].OuterMax with { X = 0.8f };

      // Act/Assert: The inner box reaches past the narrowed outer box: one issue naming the staircase.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapFeatureInnerInvalid, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void Validate_LadderWithAnUndefinedMount_ReportsEnumUndefinedOnly()
    {
      // Arrange: A free-standing sized ladder, its mount written raw.
      var editor = TestMaps.Stairs.CreateEditor(3);
      editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, 1, 3)),
        OuterMin = new Vector3(0.3f, 0.3f, 0f), OuterMax = new Vector3(0.7f, 0.5f, 3f),
      });
      editor.Map.Features[0].Mount = (EnMount)20;

      // Act/Assert: Only the enum issue.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Feature(1));
    }

    [Theory]
    [InlineData(0.6f, 0.6f, false)]
    [InlineData(0.59f, 0.6f, true)]
    [InlineData(0.59f, 0.5f, false)]
    [InlineData(0.59f, 0f, false)]
    [InlineData(0.9f, 1f, true)]
    public void Validate_StairsNarrowerThanTheWalkingWidth_ReportsWidthTooSmall(float width, float minWalkWidth, bool reported)
    {
      // Arrange: The free-standing straight staircase, of a width.
      var editor = TestMaps.Stairs.CreateEditor(3);
      editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, 5, 4)), EnDir.N) with
      {
        OuterMax = new Vector3(width, 5f, 4f),
      });

      // Act: Validate with the given walking width.
      var result = new MapValidator(editor.Map, CnfValidMapOpt.Default with { Enabled = true, MinWalkWidth = minWalkWidth }).Validate();

      // Assert: An error naming the stairs, only below the option.
      if (reported) IssueAssert.SingleIssue(result, EnIssueCode.MapFeatureWidthTooSmall, LilIssueSubject.Feature(1));
      else IssueAssert.Clean(result);
    }

    [Theory]
    [InlineData(0.3f, 0.3f, false)] // 0.7 m between the surfaces
    [InlineData(0.5f, 0.25f, false)] // 0.625 m
    [InlineData(0.5f, 0.35f, true)] // 0.575 m
    [InlineData(0.35f, 0.5f, true)]
    public void Validate_StairsClippingIntoWalls_AreMeasuredBetweenTheSurfaces(float west, float east, bool reported)
    {
      // Arrange: 1 m stairs, 0.5 m wide inside, in a 1 m corridor between two walls.
      var editor = TestMaps.Stairs.CreateEditor(3);
      foreach (var (plane, thickness) in new[] { (2, west), (3, east) })
      {
        var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
        {
          Key = $"wall.{plane}", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = thickness,
        });
        editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.X, plane, 2, 0, 5, 4), new LilFace(wall, 0, 0, 0));
      }
      editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, 5, 4)), EnDir.N) with
      {
        InnerMin = new Vector3(0.25f, 0f, 0f), InnerMax = new Vector3(0.75f, 5f, 4f),
      });

      // Act: The width reports.
      var reports = Validate(editor.Map).Issues.Where(issue => issue.Code == EnIssueCode.MapFeatureWidthTooSmall).ToList();

      // Assert: Reported only where less than 0.6 m is left between the walls' surfaces.
      Assert.True(reports.Count == (reported ? 1 : 0), $"Walls {west} and {east}: {reports.Count} report(s).");
    }

    [Theory]
    [InlineData(1.2f, false)]
    [InlineData(1.1f, true)]
    public void Validate_UTurn_SharesItsWidthBetweenTwoFlights(float width, bool reported)
    {
      // Arrange: A U-turn in a 2 × 4 box, narrowed.
      var editor = TestMaps.Stairs.CreateEditor(3);
      editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.UTurn, new LilBox(new LilPoint(2, 2, 0), new LilPoint(2, 4, 3)), EnDir.N) with
      {
        OuterMax = new Vector3(width, 4f, 3f),
      });

      // Act: The width reports.
      var reports = Validate(editor.Map).Issues.Where(issue => issue.Code == EnIssueCode.MapFeatureWidthTooSmall).ToList();

      // Assert: 0.6 m per flight passes, 0.55 m doesn't.
      Assert.True(reports.Count == (reported ? 1 : 0), $"{width} m: {reports.Count} report(s).");
    }

    [Fact]
    public void Validate_RawUndefinedShape_ReportsEnumUndefined()
    {
      // Arrange: An undefined shape.
      var map = WithStraight().Map;
      map.Features[0].Shape = (EnFeatureShape)9;

      // Act/Assert: Only the enum issue.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void Validate_StraightOneCellShort_ReportsRiseUnfit()
    {
      // Act/Assert: 17 risers need 5 cells; it has 4.
      IssueAssert.SingleIssue(Validate(WithStraight(4).Map), EnIssueCode.MapFeatureRiseUnfit, LilIssueSubject.Feature(1));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Validate_StairsBetweenFloorsOfABadThickness_ReportsOnlyTheThickness(float thickness)
    {
      // Arrange: A staircase that fits; then a slab thickness that leaves no finite rise.
      var map = WithStraight(5).Map;
      map.BoundaryTypes[TestMaps.Stairs.Slab].Thickness = thickness;

      // Act: Must not throw.
      var codes = Validate(map).Issues.Select(issue => issue.Code).ToArray();

      // Assert: The thickness is reported, the rise is not.
      Assert.True(codes.Contains(EnIssueCode.MapBoundaryTypeThicknessInvalid), $"Thickness {thickness}: not reported ({string.Join(", ", codes)}).");
      Assert.True(!codes.Contains(EnIssueCode.MapFeatureRiseUnfit), $"Thickness {thickness}: the rise is reported too.");
    }

    [Fact]
    public void Validate_ArrivalFloorRemovedLater_ReportsRiseUnfit()
    {
      // Arrange: The upper floor under the arrival cell (2, 7, 3) cleared after the stairs.
      var editor = WithStraight();
      editor.SetFace(TestMaps.Stairs.Space, new LilFaceRef(new LilPoint(2, 7, 3), EnDimension.Z), default);

      // Act/Assert: No floor where it arrives.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapFeatureRiseUnfit, LilIssueSubject.Feature(1));
    }

    [Fact]
    public void Validate_ArrivalSlabMadeThickerLater_ReportsRiseUnfit()
    {
      // Arrange: A 0.8 m slab under the arrival cell, written after the stairs: the rise grows to 3.275 m, 19 risers need 6 cells.
      var editor = WithStraight();
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "slab.thick", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.8f,
      });
      editor.SetFace(TestMaps.Stairs.Space, new LilFaceRef(new LilPoint(2, 7, 3), EnDimension.Z), new LilFace(thick, 0, 0, 0));

      // Act/Assert: Too short now.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapFeatureRiseUnfit, LilIssueSubject.Feature(1));
    }
  }

  /// <summary>Passages: enums, direction, secrecy, opening sides, realization, links and opening places.</summary>
  public sealed class PassageTests
  {
    [Fact]
    public void PassageMap_HasNoIssues()
    {
      // Act: Validate the passage map.
      var result = Validate(Passages.Create());

      // Assert: No issues.
      IssueAssert.Clean(result);
    }

    [Fact]
    public void UndefinedKind_IsReportedOnce()
    {
      // Arrange: An undefined passage kind.
      var map = Passages.Create();
      map.Passages[0].Kind = (EnPassageKind)50;

      // Act/Assert: Only the enum issue (no direction or realization follow-up).
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Passage(1));
    }

    [Fact]
    public void UndefinedPassageState_IsReportedOnce()
    {
      // Arrange: An undefined passage state.
      var map = Passages.Create();
      map.Passages[0].State = (EnPassageState)50;

      // Act/Assert: Only the enum issue.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Passage(1));
    }

    [Fact]
    public void DirectionNotAllowedForKind_IsReported()
    {
      // Arrange: A Door passage turned into a bidirectional drop (drops are one-way); planned, so not realized.
      var map = Passages.Create();
      map.Passages[0].Kind = EnPassageKind.Drop;
      map.Passages[0].State = EnPassageState.Planned;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPassageDirectionInvalid, LilIssueSubject.Passage(1));
    }

    [Fact]
    public void SecretPassageWithVisibleOpening_IsReported()
    {
      // Arrange: The door passage made secret; its doorway is not.
      var map = Passages.Create();
      map.Passages[0].Secret = true;

      // Act/Assert: The passage and the opening are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPassageSecretOpeningVisible, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1));
    }

    [Fact]
    public void BidirectionalPassageWithOneSidedOpening_IsReported()
    {
      // Arrange: The doorway passable from side A only.
      var map = Passages.Create();
      map.Openings[0].PassableFrom = EnOpeningPass.FromSideA;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPassageOpeningWrongSide, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1));
    }

    [Theory]
    [InlineData(EnOpeningPass.Both, true)]       // one-way needs one side
    [InlineData(EnOpeningPass.FromSideB, true)]  // side B is Room (AreaB)
    [InlineData(EnOpeningPass.FromSideA, false)] // side A is Hall (AreaA): fine
    public void OneWayDoorOpeningSide_IsChecked(EnOpeningPass passableFrom, bool reported)
    {
      // Arrange: The door passage made one-way.
      var map = Passages.Create();
      map.Passages[0].Direction = EnPassageDirection.OneWay;
      map.Openings[0].PassableFrom = passableFrom;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported only for the wrong side.
      if (reported) IssueAssert.SingleIssue(result, EnIssueCode.MapPassageOpeningWrongSide, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1));
      else IssueAssert.Clean(result);
    }

    [Theory]
    [InlineData(EnOpeningPass.Both, true)]       // one-way needs one side
    [InlineData(EnOpeningPass.FromSideB, true)]  // side B is Room (AreaB)
    [InlineData(EnOpeningPass.FromSideA, false)] // side A is Hall (AreaA): fine
    public void OneWayDropOpeningSide_IsChecked(EnOpeningPass passableFrom, bool reported)
    {
      // Arrange: The door passage turned into a planned one-way drop (planned, so realization is not judged).
      var map = Passages.Create();
      map.Passages[0].Kind = EnPassageKind.Drop;
      map.Passages[0].Direction = EnPassageDirection.OneWay;
      map.Passages[0].State = EnPassageState.Planned;
      map.Openings[0].PassableFrom = passableFrom;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported only for the wrong side, as for one-way doors and vents.
      if (reported) IssueAssert.SingleIssue(result, EnIssueCode.MapPassageOpeningWrongSide, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1));
      else IssueAssert.Clean(result);
    }

    [Fact]
    public void RealizedPassageWithWrongElements_IsReported()
    {
      // Arrange: The realized door passage's doorway turned into a window.
      var map = Passages.Create();
      map.Openings[0].Kind = EnOpeningKind.Window;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPassageRealizationMismatch, LilIssueSubject.Passage(1));
    }

    [Theory]
    [InlineData(0, EnPassageDirection.Bidirectional)]
    [InlineData(0, EnPassageDirection.OneWay)]
    [InlineData(1, EnPassageDirection.Bidirectional)]
    [InlineData(1, EnPassageDirection.OneWay)]
    public void OpeningNobodyCanPass_InAPassage_IsReported(int index, EnPassageDirection direction)
    {
      // Arrange: The door passage or the portal passage, with a doorway nobody can pass.
      var map = Passages.Create();
      map.Passages[index].Direction = direction;
      map.Openings[index].PassableFrom = EnOpeningPass.None;
      if (index == 1) map.Portals[0].Direction = direction;

      // Act/Assert: The passage and the opening are named.
      IssueAssert.Contains(Validate(map), EnIssueCode.MapPassageOpeningWrongSide, LilIssueSubject.Passage(index + 1), LilIssueSubject.Opening(index + 1));
    }

    [Theory]
    [InlineData(true, true, EnPassageState.Planned, false, true)]
    [InlineData(false, true, EnPassageState.Planned, false, false)]  // still being built
    [InlineData(true, false, EnPassageState.Planned, false, false)]  // optional
    [InlineData(true, true, EnPassageState.Realized, false, false)]
    [InlineData(true, true, EnPassageState.Planned, true, false)]    // removed
    public void RequiredPassageNeverBuilt_IsReportedOnceTheMapIsFinished(bool isFinished, bool required, EnPassageState state, bool removed, bool reported)
    {
      // Arrange: The door passage.
      var map = Passages.Create();
      (map.Passages[0].Required, map.Passages[0].State, map.Passages[0].Removed) = (required, state, removed);
      if (removed) map.Openings[0].PassageId = 0;

      // Act: Validate the map.
      var result = new MapValidator(map, CnfValidMapOpt.Default, isFinished: isFinished).Validate();

      // Assert: The passage and both of its areas are named.
      if (reported)
        IssueAssert.SingleIssue(result, EnIssueCode.MapPassageRequiredNotRealized, LilIssueSubject.Passage(1), LilIssueSubject.Area(1), LilIssueSubject.Area(2));
      else IssueAssert.Clean(result);
    }

    [Fact]
    public void RealizedOpenPassage_FilledSolidLater_IsReported()
    {
      // Arrange: An open passage between Hall and Room, realized through a removed wall face at y = 1 (its Region; the doorway at y = 0 is another passage's).
      var editor = Passages.CreateEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(2, 1, 0), EnDimension.X), default);
      var passage = editor.AddPassage(new LilPassageSpec
      {
        AreaA = 1, AreaB = 2, Kind = EnPassageKind.Open, Direction = EnPassageDirection.Bidirectional, Region = new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 1),
      });
      editor.MarkPassageRealized(passage);
      IssueAssert.Clean(Validate(editor.Map));

      // Act: Fill the cells on both sides of that face with rock.
      editor.FillCells(1, Box(1, 1, 0, 2, 1, 0), LilCell.Solid());

      // Assert: No longer realized; nothing else is wrong.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapPassageRealizationMismatch, LilIssueSubject.Passage(passage));
    }

    [Fact]
    public void RealizedOpenPassage_WithOnlyAnotherPassagesDoorway_IsReported()
    {
      // Arrange: Hall and Room joined only by the door passage's doorway; an open passage between them set to Realized by hand.
      var editor = Passages.CreateEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = 1, AreaB = 2, Kind = EnPassageKind.Open, Direction = EnPassageDirection.Bidirectional });
      editor.Map.Passages[passage - 1].State = EnPassageState.Realized;

      // Act/Assert: Only the open passage is reported.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapPassageRealizationMismatch, LilIssueSubject.Passage(passage));
    }

    [Fact]
    public void PlannedPassageWithWrongElements_IsAccepted()
    {
      // Arrange: The door passage's doorway turned into a window, but the passage is only planned.
      var map = Passages.Create();
      map.Openings[0].Kind = EnOpeningKind.Window;
      map.Passages[0].State = EnPassageState.Planned;

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void OpeningNamingPassageThatDoesNotListIt_IsReported()
    {
      // Arrange: The door passage forgets its opening (now planned, so realization is not judged).
      var map = Passages.Create();
      map.Passages[0].OpeningIds.Clear();
      map.Passages[0].State = EnPassageState.Planned;

      // Act/Assert: The opening and the passage are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPassageLinkMismatch, LilIssueSubject.Opening(1), LilIssueSubject.Passage(1));
    }

    [Fact]
    public void PassageListingOpeningOfAnotherPassage_IsReported()
    {
      // Arrange: The portal passage also lists the door's opening.
      var map = Passages.Create();
      map.Passages[1].OpeningIds.Insert(0, 1);

      // Act: Validate.
      var result = Validate(map);

      // Assert: The wrong PassageId and the double listing are both reported.
      IssueAssert.Contains(result, EnIssueCode.MapPassageLinkMismatch, LilIssueSubject.Passage(2), LilIssueSubject.Opening(1));
      IssueAssert.Contains(result, EnIssueCode.MapPassageLinkMismatch, LilIssueSubject.Opening(1), LilIssueSubject.Passage(1), LilIssueSubject.Passage(2));
    }

    [Fact]
    public void PortalListedByTwoPassages_IsReported()
    {
      // Arrange: The door passage also lists the portal.
      var map = Passages.Create();
      map.Passages[0].PortalIds.Add(1);

      // Act: Validate.
      var result = Validate(map);

      // Assert: The double listing is reported.
      IssueAssert.Contains(result, EnIssueCode.MapPassageLinkMismatch, LilIssueSubject.Portal(1), LilIssueSubject.Passage(1), LilIssueSubject.Passage(2));
    }

    [Fact]
    public void FeatureListedByTwoPassages_IsReported()
    {
      // Arrange: A ladder in Room, listed by both passages.
      var editor = Passages.CreateEditor();
      var ladder = editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(3, 1, 0, 3, 1, 0) });
      var map = editor.Map;
      map.Passages[0].FeatureIds.Add(ladder);
      map.Passages[1].FeatureIds.Add(ladder);

      // Act: Validate.
      var result = Validate(map);

      // Assert: The double listing is reported.
      IssueAssert.Contains(result, EnIssueCode.MapPassageLinkMismatch, LilIssueSubject.Feature(ladder), LilIssueSubject.Passage(1), LilIssueSubject.Passage(2));
    }

    [Fact]
    public void OpeningNotBetweenItsAreas_NamesFace()
    {
      // Arrange: Hall's cell at the doorway handed to Room, so both sides lie in Room.
      var map = Passages.Create();
      map.Spaces[0].WriteOwner(new LilPoint(1, 0, 0), 2);

      // Act: Validate.
      var result = Validate(map);

      // Assert: The face is named (the stale area bounds are a later check).
      IssueAssert.Contains(result, EnIssueCode.MapPassageOpeningOutsideAreas, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1),
        LilIssueSubject.Face(1, new LilFaceRef(new LilPoint(2, 0, 0), EnDimension.X)));
    }

    [Fact]
    public void OpeningBetweenAreasEitherWayRound_IsAccepted()
    {
      // Arrange: AreaA and AreaB of the door passage swapped.
      var map = Passages.Create();
      (map.Passages[0].AreaA, map.Passages[0].AreaB) = (2, 1);

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void OpeningAtPortalEndWithWrongAreas_IsReported()
    {
      // Arrange: The portal passage now runs from Hall instead of Room.
      var map = Passages.Create();
      map.Passages[1].AreaA = 1;
      map.Passages[1].Region = null;

      // Act: Validate.
      var result = Validate(map);

      // Assert: The annex doorway (at the portal's To end) is reported.
      IssueAssert.Contains(result, EnIssueCode.MapPassageOpeningOutsideAreas, LilIssueSubject.Passage(2), LilIssueSubject.Opening(2),
        LilIssueSubject.Faces(2, AnnexDoor));
    }

    [Fact]
    public void OpeningAtPortalEndWithOnlyItsOwnSideRight_IsReported()
    {
      // Arrange: The portal passage runs Annex → Hall: the annex doorway's side is right, the far end lies in Room.
      var map = Passages.Create();
      (map.Passages[1].AreaA, map.Passages[1].AreaB) = (3, 1);
      map.Passages[1].Region = null;

      // Act: Validate.
      var result = Validate(map);

      // Assert: One right side isn't enough.
      IssueAssert.Contains(result, EnIssueCode.MapPassageOpeningOutsideAreas, LilIssueSubject.Passage(2), LilIssueSubject.Opening(2),
        LilIssueSubject.Faces(2, AnnexDoor));
    }

    [Fact]
    public void OpeningAtThePortalsFromEnd_IsAccepted()
    {
      // Arrange: The portal turned round, so the annex doorway holds its From end.
      var map = Passages.Create();
      (map.Portals[0].From, map.Portals[0].To) = (map.Portals[0].To, map.Portals[0].From);

      // Act/Assert: The doorway is still judged across the portal, not as an opening between two cells of its own space.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void OpeningOutsideRegionInAreaASpace_IsReported()
    {
      // Arrange: The door passage gets a Region elsewhere on the wall.
      var map = Passages.Create();
      map.Passages[0].Region = new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 1);

      // Act/Assert: The passage, the opening and its rect are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPassageOpeningOutsideRegion, LilIssueSubject.Passage(1), LilIssueSubject.Opening(1),
        LilIssueSubject.Faces(1, HallDoor));
    }
  }

  /// <summary>Portals: enums, sizes, passable ends, cells on each side, shared faces, passage agreement.</summary>
  public sealed class PortalTests
  {
    [Fact]
    public void UndefinedTurn_IsReportedOnce()
    {
      // Arrange: An undefined turn.
      var map = Passages.Create();
      map.Portals[0].Turn = (EnQuarterTurn)9;

      // Act/Assert: Only the enum issue (no size follow-up).
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Portal(1));
    }

    [Fact]
    public void UndefinedDirection_IsReported()
    {
      // Arrange: An undefined direction, the same on the passage, so the two agree.
      var map = Passages.Create();
      map.Portals[0].Direction = (EnPassageDirection)9;
      map.Passages[1].Direction = (EnPassageDirection)9;

      // Act/Assert: The portal is reported for itself, beside its passage.
      IssueAssert.Contains(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Portal(1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UndefinedSide_IsReported_AndTheEndsCellsAreNotJudged(bool from)
    {
      // Arrange: A one-way portal, right but for an undefined side of one end.
      var map = Passages.Create();
      var portal = map.Portals[0];
      portal.Direction = map.Passages[1].Direction = EnPassageDirection.OneWay;
      if (from) portal.From = portal.From with { Side = (EnFaceSide)9 };
      else portal.To = portal.To with { Side = (EnFaceSide)9 };

      // Act: Validate.
      var result = Validate(map);

      // Assert: The side is reported; which cells lie on it is unknown, so no rule about them fires.
      IssueAssert.Contains(result, EnIssueCode.MapEnumUndefined, LilIssueSubject.Portal(1));
      Assert.DoesNotContain(result.Issues, issue => issue.Code is EnIssueCode.MapPortalDirectionMismatch or EnIssueCode.MapPortalEndCellInvalid);
    }

    [Fact]
    public void EndSizesNotMatchingUnderTurn_AreReported()
    {
      // Arrange: Both ends 2 wide and 1 high, with a quarter turn (needs 1 wide and 2 high on To).
      var map = Annexed.Create();
      var from = new LilFaceRect(EnDimension.X, 4, 0, 0, 2, 1);
      var to = new LilFaceRect(EnDimension.Y, 1, 0, 0, 2, 1);
      map.Portals[0].From = new LilPortalEnd(1, from, EnFaceSide.A);
      map.Portals[0].To = new LilPortalEnd(2, to, EnFaceSide.B);
      map.Portals[0].Turn = EnQuarterTurn.R90;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reported with both rects (the moved From end also lands on the wall without an opening).
      IssueAssert.Contains(result, EnIssueCode.MapPortalEndSizeMismatch, LilIssueSubject.Portal(1), LilIssueSubject.Faces(1, from),
        LilIssueSubject.Faces(2, to));
    }

    [Fact]
    public void EndOnWallWithoutOpening_IsReported()
    {
      // Arrange: The Room end moved onto the Hall/Room wall at y = 1 (blocking, no opening).
      var map = Passages.Create();
      var rect = new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 1);
      map.Portals[0].From = new LilPortalEnd(1, rect, EnFaceSide.B);
      map.Passages[1].Region = rect;

      // Act/Assert: The portal and the end's rect are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPortalEndBlocked, LilIssueSubject.Portal(1), LilIssueSubject.Faces(1, rect));
    }

    [Fact]
    public void EndOpeningNotPassableFromItsSide_IsReported()
    {
      // Arrange: The annex doorway passable only from side A; the To end is on side B.
      var map = Passages.Create();
      map.Openings[1].PassableFrom = EnOpeningPass.FromSideA;

      // Act: Validate.
      var result = Validate(map);

      // Assert: The end is blocked (the bidirectional passage's side rule fires too).
      IssueAssert.Contains(result, EnIssueCode.MapPortalEndBlocked, LilIssueSubject.Portal(1), LilIssueSubject.Faces(2, AnnexDoor));
    }

    [Fact]
    public void UnownedCellOnEndSide_IsReported()
    {
      // Arrange: Room's cell in front of the portal loses its owner.
      var map = Rebound(WithOwner(Passages.Create(), new LilPoint(3, 0, 0), 0));

      // Act: Validate.
      var result = Validate(map);

      // Assert: The portal and the cell are the subjects.
      IssueAssert.Contains(result, EnIssueCode.MapPortalEndCellInvalid, LilIssueSubject.Portal(1), LilIssueSubject.Cell(1, new LilPoint(3, 0, 0)));
    }

    [Fact]
    public void SolidCellOnEndSide_IsReported()
    {
      // Arrange: Room's cell in front of the portal made solid.
      var map = Passages.Create();
      map.Spaces[0].WriteCell(new LilPoint(3, 0, 0), LilCell.Solid(0));

      // Act: Validate.
      var result = Validate(map);

      // Assert: The portal and the cell are the subjects.
      IssueAssert.Contains(result, EnIssueCode.MapPortalEndCellInvalid, LilIssueSubject.Portal(1), LilIssueSubject.Cell(1, new LilPoint(3, 0, 0)));
    }

    [Fact]
    public void TwoPortalsSharingAFaceSide_AreReported()
    {
      // Arrange: A second portal reusing portal 1's ends.
      var map = Passages.Create();
      map.Portals.Add(map.Portals[0] with { Id = 2 });

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both of portal 2's ends are reported against portal 1.
      Assert.Equal(2, result.Issues.Count(issue => issue.Code == EnIssueCode.MapPortalEndFaceShared));
      IssueAssert.Contains(result, EnIssueCode.MapPortalEndFaceShared, LilIssueSubject.Portal(1), LilIssueSubject.Portal(2),
        LilIssueSubject.Face(1, new LilFaceRef(new LilPoint(4, 0, 0), EnDimension.X)));
    }

    [Fact]
    public void PortalWithBothEndsOnOneFaceSide_IsReportedOnce_NamingItOnce()
    {
      // Arrange: Portal 1 leads back to where it starts.
      var map = Passages.Create();
      map.Portals[0].To = map.Portals[0].From;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Its second end is reported; the portal isn't listed twice.
      var issue = Assert.Single(result.Issues, issue => issue.Code == EnIssueCode.MapPortalEndFaceShared);
      Assert.Equal([LilIssueSubject.Portal(1), LilIssueSubject.Face(1, new LilFaceRef(new LilPoint(4, 0, 0), EnDimension.X))], issue.Subjects);
    }

    [Fact]
    public void PortalEndsOnOppositeSidesOfOneFace_AreAccepted()
    {
      // Arrange: A second portal using the same face of Room's edge from side B (the cell beyond, owned).
      var map = Passages.Create();
      map.Spaces[0].WriteOwner(new LilPoint(4, 0, 0), 2);
      map.Portals.Add(new LilPortal
      {
        Id = 2, From = new LilPortalEnd(1, RoomPortalRect, EnFaceSide.B), To = new LilPortalEnd(1, HallDoor with { Plane = 1 }, EnFaceSide.A),
      });
      map = Rebound(map);

      // Act/Assert: No portal face issue.
      Assert.DoesNotContain(Validate(map).Issues, issue => issue.Code == EnIssueCode.MapPortalEndFaceShared);
    }

    [Fact]
    public void PortalDirectionDifferentFromPassage_IsReported()
    {
      // Arrange: The portal made one-way; its passage is bidirectional.
      var map = Passages.Create();
      map.Portals[0].Direction = EnPassageDirection.OneWay;

      // Act/Assert: The portal and the passage are the subjects.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPortalDirectionMismatch, LilIssueSubject.Portal(1), LilIssueSubject.Passage(2));
    }

    [Fact]
    public void OneWayPortalWithEndsOnWrongAreas_IsReported()
    {
      // Arrange: Portal and passage one-way, but the passage runs Annex → Room (From lies in Room).
      var map = Passages.Create();
      map.Portals[0].Direction = EnPassageDirection.OneWay;
      map.Passages[1].Direction = EnPassageDirection.OneWay;
      (map.Passages[1].AreaA, map.Passages[1].AreaB) = (3, 2);
      map.Passages[1].Region = null;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPortalDirectionMismatch, LilIssueSubject.Portal(1), LilIssueSubject.Passage(2));
    }

    [Fact]
    public void OneWayPortalWithOnlyItsToEndOnAWrongArea_IsReported()
    {
      // Arrange: Portal and passage one-way from Room, but to the hall instead of the annex.
      var map = Passages.Create();
      map.Portals[0].Direction = EnPassageDirection.OneWay;
      map.Passages[1].Direction = EnPassageDirection.OneWay;
      map.Passages[1].AreaB = 1;

      // Act/Assert: The message names the end that is wrong.
      var issue = Assert.Single(Validate(map).Issues, issue => issue.Code == EnIssueCode.MapPortalDirectionMismatch);
      Assert.True(issue.Message.Contains("To's side is not all under AreaB 1", StringComparison.Ordinal), $"Message: {issue.Message}");
    }

    [Fact]
    public void OneWayPortalFromAreaAToAreaB_IsAccepted()
    {
      // Arrange: Portal and passage one-way, Room → Annex.
      var map = Passages.Create();
      map.Portals[0].Direction = EnPassageDirection.OneWay;
      map.Passages[1].Direction = EnPassageDirection.OneWay;

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    /// <summary>Writes one owner entry raw and returns the map.</summary>
    private static LilMap WithOwner(LilMap map, LilPoint cell, int owner)
    {
      map.Spaces[0].WriteOwner(cell, owner);
      return map;
    }
  }

  /// <summary>Adds an area raw (no bookkeeping) and returns it.</summary>
  private static LilMapArea AddRawArea(LilMap map, int parentId, int depth, bool removed = false)
  {
    var area = new LilMapArea { Id = map.Areas.Count + 1, SpaceId = 1, ParentId = parentId, Depth = depth, Removed = removed };
    map.Areas.Add(area);
    return area;
  }

  /// <summary>The area tree: links, cycles, depth, roles and states, graph node ids, theme path, tags, bounds.</summary>
  public sealed class AreaTreeTests
  {
    [Fact]
    public void TreeMap_HasNoIssues()
    {
      // Act: Validate the tree map.
      var result = Validate(Storey.Create());

      // Assert: No issues.
      IssueAssert.Clean(result);
    }

    [Fact]
    public void UndefinedState_IsReportedOnce()
    {
      // Arrange: An undefined state on the room.
      var map = Storey.Create();
      map.Areas[2].State = (EnAreaState)9;

      // Act/Assert: Only the enum issue.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Area(3));
    }

    [Fact]
    public void UndefinedRole_IsReportedOnce()
    {
      // Arrange: An undefined role on the room.
      var map = Storey.Create();
      map.Areas[2].Role = (EnAreaRole)9;

      // Act/Assert: Only the enum issue.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Area(3));
    }

    [Fact]
    public void ChildWithOtherParent_IsReported()
    {
      // Arrange: The storey also lists a root area.
      var map = Storey.Create();
      AddRawArea(map, parentId: 0, depth: 0);
      map.Areas[0].ChildIds.Add(4);

      // Act/Assert: The storey and the stray child are named.
      IssueAssert.Contains(Validate(map), EnIssueCode.MapAreaTreeInvalid, LilIssueSubject.Area(1), LilIssueSubject.Area(4));
    }

    [Fact]
    public void ParentNotListingChild_IsReported()
    {
      // Arrange: A child of the storey that the storey does not list.
      var map = Storey.Create();
      AddRawArea(map, parentId: 1, depth: 1);

      // Act/Assert: The child and the parent are named.
      IssueAssert.Contains(Validate(map), EnIssueCode.MapAreaTreeInvalid, LilIssueSubject.Area(4), LilIssueSubject.Area(1));
    }

    [Fact]
    public void ParentCycle_IsReportedForEveryAreaOnIt_WithoutHanging()
    {
      // Arrange: Storey and room parent each other (consistently listed).
      var map = Storey.Create();
      map.Areas[0].ParentId = 3;
      map.Areas[2].ChildIds.Add(1);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both areas on the cycle are reported.
      IssueAssert.Contains(result, EnIssueCode.MapAreaTreeInvalid, LilIssueSubject.Area(1));
      IssueAssert.Contains(result, EnIssueCode.MapAreaTreeInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void WrongDepth_IsReported()
    {
      // Arrange: The hall's depth off.
      var map = Storey.Create();
      map.Areas[1].Depth = 5;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaDepthMismatch, LilIssueSubject.Area(2));
    }

    [Fact]
    public void PlannedAreaWithChildren_IsReported()
    {
      // Arrange: The storey back to planned while it has children.
      var map = Storey.Create();
      map.Areas[0].State = EnAreaState.Planned;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaStateInvalid, LilIssueSubject.Area(1));
    }

    [Fact]
    public void BuildingAreaWithChildren_IsReported()
    {
      // Arrange: The storey marked building at stage 1 while it has children.
      var map = Storey.Create();
      map.Areas[0].State = EnAreaState.Building;
      map.Areas[0].Stage = 1;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaStateInvalid, LilIssueSubject.Area(1));
    }

    [Theory]
    [InlineData(EnAreaState.Building, 0)]
    [InlineData(EnAreaState.Building, -1)]
    [InlineData(EnAreaState.Planned, 1)]
    [InlineData(EnAreaState.Finalized, 2)]
    public void StageNotMatchingState_IsReported(EnAreaState state, int stage)
    {
      // Arrange: The hall (a leaf) at a state and a stage that disagree.
      var map = Storey.Create();
      map.Areas[1].State = state;
      map.Areas[1].Stage = stage;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaStateInvalid, LilIssueSubject.Area(2));
    }

    [Fact]
    public void BuildingLeafWithSeveralNodes_IsAccepted()
    {
      // Arrange: The hall building at stage 3, with a two-node contract; the storey lists the union.
      var map = Storey.Create();
      map.Areas[1].State = EnAreaState.Building;
      map.Areas[1].Stage = 3;
      map.Areas[1].GraphNodeIds = [G1, G3];
      map.Areas[0].GraphNodeIds = [G1, G2, G3];

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void ExpandedAreaWithoutChildren_IsReported()
    {
      // Arrange: The room marked expanded, without children.
      var map = Storey.Create();
      map.Areas[2].State = EnAreaState.Expanded;

      // Act/Assert: The state is reported (its node list is then not the empty union either).
      IssueAssert.Contains(Validate(map), EnIssueCode.MapAreaStateInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void ReservedAreaWithChildren_IsReported()
    {
      // Arrange: The storey made reserved (its node list then breaks the reserved rule too).
      var map = Storey.Create();
      map.Areas[0].Role = EnAreaRole.Reserved;

      // Act: Validate.
      var result = Validate(map);

      // Assert: The leaf rule and the node rule are reported.
      IssueAssert.Contains(result, EnIssueCode.MapAreaStateInvalid, LilIssueSubject.Area(1));
      IssueAssert.Contains(result, EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(1));
    }

    [Fact]
    public void FinalizedAreaWithTwoNodes_IsReported()
    {
      // Arrange: The finalized room lists two nodes (the storey's union follows, so only the limit breaks).
      var map = Storey.Create();
      map.Areas[2].GraphNodeIds = [G2, G3];
      map.Areas[0].GraphNodeIds = [G1, G2, G3];

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void PlannedLeafWithSeveralNodes_IsAccepted()
    {
      // Arrange: The planned hall's contract names two nodes; the storey lists the union.
      var map = Storey.Create();
      map.Areas[1].GraphNodeIds = [G1, G3];
      map.Areas[0].GraphNodeIds = [G1, G2, G3];

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    /// <summary>POI lists of storey, hall and room, by name, and which area is reported (0 = none).</summary>
    private static readonly Dictionary<string, (Guid[] Storey, Guid[] Hall, Guid[] Room, int Reported)> PoiLists = new()
    {
      ["handed down"] = ([G1, G2, G3], [G1, G3], [G2], 0),
      ["unsorted"] = ([G2, G1], [G1], [G2], 1),
      ["repeated"] = ([G1, G2], [G1, G1], [G2], 2),
      ["empty id"] = ([G1], [G1], [Guid.Empty], 3),
      ["not handed down"] = ([G1, G2], [G1], [], 1),
      ["not of the parent"] = ([G1], [G1], [G2], 1),
      ["in two children"] = ([G1], [G1], [G1], 1),
    };

    /// <summary>Names of <see cref="PoiLists"/>.</summary>
    public static TheoryData<string> PoiListNames => new(PoiLists.Keys);

    [Theory]
    [MemberData(nameof(PoiListNames))]
    public void PoiLists_ThatBreakTheRules_AreReported(string name)
    {
      // Arrange: The storey, its hall and its room with these POIs; none has an entity.
      var (storey, hall, room, reported) = PoiLists[name];
      var map = Storey.Create();
      (map.Areas[0].PoiIds, map.Areas[1].PoiIds, map.Areas[2].PoiIds) = ([.. storey], [.. hall], [.. room]);

      // Act: Validate the map.
      var result = Validate(map);

      // Assert: The area whose list is wrong is named; a parent may differ from it as a result.
      if (reported == 0) IssueAssert.Clean(result);
      else IssueAssert.Contains(result, EnIssueCode.MapAreaPoiIdsInvalid, LilIssueSubject.Area(reported));
      Assert.All(result.Issues, issue => Assert.Equal(EnIssueCode.MapAreaPoiIdsInvalid, issue.Code));
    }

    [Fact]
    public void PoisOfARemovedChild_DontCount()
    {
      // Arrange: A removed child of the storey still lists a POI that the hall has now.
      var map = Storey.Create();
      AddRawArea(map, parentId: 1, depth: 1);
      map.Areas[0].ChildIds.Add(4);
      (map.Areas[3].Removed, map.Areas[3].PoiIds) = (true, [G1, G2]);
      (map.Areas[0].PoiIds, map.Areas[1].PoiIds) = ([G1], [G1]);

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void ReservedAreaWithPois_IsReported()
    {
      // Arrange: The hall, reserved and without a node, lists a POI, and so does the storey.
      var map = Storey.Create();
      map.Areas[1].Role = EnAreaRole.Reserved;
      (map.Areas[0].GraphNodeIds, map.Areas[1].GraphNodeIds) = ([G2], []);
      IssueAssert.Clean(Validate(map));
      (map.Areas[0].PoiIds, map.Areas[1].PoiIds) = ([G1], [G1]);

      // Act/Assert: Only the reserved area is reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaPoiIdsInvalid, LilIssueSubject.Area(2));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(0, false)]
    public void PoiEntity_StandsInTheLeafThatListsItsPoi(int leaf, bool reported)
    {
      // Arrange: The chest's POI (it stands in the hall, area 2) handed to one leaf, or to none.
      var map = Storey.Create();
      if (leaf != 0) (map.Areas[0].PoiIds, map.Areas[leaf - 1].PoiIds) = ([ChestPoi], [ChestPoi]);

      // Act: Validate the map.
      var result = Validate(map);

      // Assert: Reported in the wrong leaf, naming the right one.
      if (reported) IssueAssert.SingleIssue(result, EnIssueCode.MapEntityPoiOutsideArea, LilIssueSubject.Entity(1), LilIssueSubject.Area(leaf));
      else IssueAssert.Clean(result);
    }

    [Theory]
    [InlineData(EnDimension.Y, 0, false)]
    [InlineData(EnDimension.Y, 2, true)] // undefined front
    [InlineData(EnDimension.Z, 0, true)] // a floor
    public void Facade_ThatIsNoWallOrHasNoFront_IsReported(EnDimension axis, byte front, bool reported)
    {
      // Arrange: A facade of the storey.
      var map = Storey.Create();
      map.Areas[0].Facades.Add(new LilFacade { Rect = new LilFaceRect(axis, 0, 0, 0, 4, 3), Front = (EnFaceSide)front, Bays = [2, 2] });

      // Act: Validate the map.
      var result = Validate(map);

      // Assert: At most one issue, naming the area.
      if (reported) IssueAssert.SingleIssue(result, EnIssueCode.MapAreaFacadesInvalid, LilIssueSubject.Area(1));
      else IssueAssert.Clean(result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsortedOrEmptyNodeIds_AreReported(bool empty)
    {
      // Arrange: The storey's ids reversed, or with an empty id.
      var map = Storey.Create();
      map.Areas[0].GraphNodeIds = empty ? [Guid.Empty, G1, G2] : [G2, G1];

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(1));
    }

    [Fact]
    public void ReservedAreaWithNodes_IsReported()
    {
      // Arrange: The room (a finalized leaf) made reserved, keeping its node.
      var map = Storey.Create();
      map.Areas[2].Role = EnAreaRole.Reserved;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void ExpandedAreaNotListingChildrensUnion_IsReported()
    {
      // Arrange: The storey forgets the room's node.
      var map = Storey.Create();
      map.Areas[0].GraphNodeIds = [G1];

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaGraphNodeIdsInvalid, LilIssueSubject.Area(1));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void BadDegeneration_IsReported(float degeneration)
    {
      // Arrange: One map with it, and one with an area with it.
      var (map, area) = (Storey.Create(), Storey.Create());
      map.Degeneration = degeneration;
      area.Areas[1].Degeneration = degeneration;

      // Act/Assert: Reported; only the area can be named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapDegenerationInvalid);
      IssueAssert.SingleIssue(Validate(area), EnIssueCode.MapDegenerationInvalid, LilIssueSubject.Area(2));
    }

    [Fact]
    public void DegenerationOf0_AndOfARemovedArea_IsAccepted()
    {
      // Arrange: 0 in an area, a large value in the map, and a bad one in a removed area.
      var map = FullyPopulated.Create();
      map.Degeneration = 1000f;
      map.Areas[0].Degeneration = 0f;
      map.Areas.First(area => area.Removed).Degeneration = -1f;

      // Act/Assert: Nothing to report.
      IssueAssert.Clean(Validate(map));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.1f)]
    [InlineData(float.NaN)]
    public void BadWear_IsReported(float wear)
    {
      // Arrange: One map with it, and one with an area with it.
      var (map, area) = (Storey.Create(), Storey.Create());
      map.Wear = wear;
      area.Areas[1].Wear = wear;

      // Act/Assert: Reported; only the area can be named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapWearInvalid);
      IssueAssert.SingleIssue(Validate(area), EnIssueCode.MapWearInvalid, LilIssueSubject.Area(2));
    }

    [Fact]
    public void WearAtItsLimits_AndOfARemovedArea_IsAccepted()
    {
      // Arrange: 0 in an area, 1 in the map, and a bad one in a removed area.
      var map = FullyPopulated.Create();
      map.Wear = 1f;
      map.Areas[0].Wear = 0f;
      map.Areas.First(area => area.Removed).Wear = -1f;

      // Act/Assert: Nothing to report.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void ZoneWithoutTheme_IsReported()
    {
      // Arrange: No area has a theme or subtheme; the room sets a zone.
      var map = Storey.Create();
      foreach (var area in map.Areas) (area.Theme, area.Subtheme) = (0, 0);
      map.Strings.Add("attic");
      map.Areas[2].Zone = map.Strings.Count - 1;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaThemePathInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void ZoneWithoutSubtheme_IsAccepted()
    {
      // Arrange: The room sets a zone right under the storey's theme; a theme may have no subthemes.
      var map = Storey.Create();
      foreach (var area in map.Areas) area.Subtheme = 0;
      map.Strings.Add("attic");
      map.Areas[2].Zone = map.Strings.Count - 1;

      // Act/Assert: Nothing to report.
      IssueAssert.Clean(Validate(map));
    }

    [Theory]
    [InlineData("hall")] // no namespace
    [InlineData("x.hall")] // unknown namespace
    [InlineData("t.table")] // asset-only namespace
    public void TagNotAnAreaTag_IsReported(string tag)
    {
      // Arrange: The room carries a tag areas may not carry; a new string has the highest id, so the list stays sorted.
      var map = Storey.Create();
      map.Strings.Add(tag);
      map.Areas[2].Tags.Add(map.Strings.Count - 1);

      // Act/Assert: Reported on the room.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaTagInvalid, LilIssueSubject.Area(3));
    }

    [Fact]
    public void SubthemeWithoutTheme_IsReported()
    {
      // Arrange: The storey drops its theme; the hall keeps its subtheme.
      var map = Storey.Create();
      map.Areas[0].Theme = 0;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaThemePathInvalid, LilIssueSubject.Area(2));
    }

    [Fact]
    public void StaleLeafBounds_NameStoredAndExpectedBoxes()
    {
      // Arrange: The hall's bounds one cell short.
      var map = Storey.Create();
      var stale = Box(0, 0, 0, 0, 1, 0);
      map.Areas[1].Bounds = stale;

      // Act/Assert: The area, then the stored and expected boxes.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaBoundsNotTight, LilIssueSubject.Area(2), LilIssueSubject.Cells(1, stale),
        LilIssueSubject.Cells(1, Box(0, 0, 0, 1, 1, 0)));
    }

    [Fact]
    public void MissingParentBounds_AreReported()
    {
      // Arrange: The storey (owning nothing itself) loses the bounds its children give it.
      var map = Storey.Create();
      map.Areas[0].Bounds = null;

      // Act/Assert: The expected box spans both children.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapAreaBoundsNotTight, LilIssueSubject.Area(1), LilIssueSubject.Cells(1, Box(0, 0, 0, 3, 1, 0)));
    }

    [Fact]
    public void LeafWithoutCells_IsAWarningOnly()
    {
      // Arrange: A new planned child of the storey with no cells.
      var editor = new LevelMapEditor(Storey.Create(), 1);
      var empty = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = 1 });

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: One warning; validation still succeeds.
      IssueAssert.Success(result);
      var issue = Assert.Single(result.Issues);
      Assert.Equal(EnIssueSeverity.Warning, issue.Severity);
      Assert.Equal(EnIssueCode.MapLeafWithoutCells, issue.Code);
      Assert.Equal([LilIssueSubject.Area(empty)], issue.Subjects);
    }

    [Fact]
    public void ChildInAnotherSpace_IsAccepted()
    {
      // Arrange: A child of the storey in a second space (bigger on the inside), owning cells there.
      var editor = new LevelMapEditor(Storey.Create(), 1);
      var inside = editor.AddSpace();
      var child = editor.AddArea(new LilAreaSpec { SpaceId = inside, ParentId = 1 });
      editor.FillOwners(inside, Box(10, 10, 0, 12, 12, 0), child);

      // Act/Assert: No issue; the storey's bounds stay in space 1.
      IssueAssert.Clean(Validate(editor.Map));
      Assert.Equal(Box(0, 0, 0, 3, 1, 0), editor.Map.Areas[0].Bounds);
    }

    [Fact]
    public void RemovedAreaListingLiveChild_IsReported()
    {
      // Arrange: A removed area that still lists the hall.
      var map = Storey.Create();
      AddRawArea(map, parentId: 0, depth: 0, removed: true).ChildIds.Add(2);

      // Act/Assert: The removed area and the hall are named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapRemovedAreaInvalid, LilIssueSubject.Area(4), LilIssueSubject.Area(2));
    }

    [Fact]
    public void RemovedAreaListingOnlyRemovedOrMissingChildren_IsAccepted()
    {
      // Arrange: A removed area that lists a removed child, id 0 and an id past the list.
      var map = Storey.Create();
      var parent = AddRawArea(map, parentId: 0, depth: 0, removed: true);
      var child = AddRawArea(map, parentId: parent.Id, depth: 1, removed: true);
      parent.ChildIds.AddRange([0, child.Id, 99]);

      // Act/Assert: What a removed area lists needn't exist.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void RemovedAreaWithBounds_IsReported()
    {
      // Arrange: A removed area that kept its bounds.
      var map = Storey.Create();
      AddRawArea(map, parentId: 0, depth: 0, removed: true).Bounds = Box(0, 0, 0, 0, 0, 0);

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapRemovedAreaInvalid, LilIssueSubject.Area(4));
    }
  }

  /// <summary>Ownership: owners are live leaves of the space; boundaries have an owned cell beside them.</summary>
  public sealed class OwnershipTests
  {
    [Fact]
    public void CellOwnedByExpandedArea_IsReported()
    {
      // Arrange: One hall cell handed to the storey (bounds unchanged: the hall keeps its corners).
      var map = Storey.Create();
      map.Spaces[0].WriteOwner(new LilPoint(0, 1, 0), 1);

      // Act/Assert: The storey and the cell are named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapOwnerNotLiveLeaf, LilIssueSubject.Area(1), LilIssueSubject.Cell(1, new LilPoint(0, 1, 0)));
    }

    [Fact]
    public void CellOwnedByAreaOfAnotherSpace_IsReported()
    {
      // Arrange: An area of space 2 owning a cell of space 1.
      var editor = new LevelMapEditor(Storey.Create(), 1);
      var other = editor.AddArea(new LilAreaSpec { SpaceId = editor.AddSpace() });
      editor.Map.Spaces[0].WriteOwner(new LilPoint(0, 1, 0), other);

      // Act/Assert: The owner and the cell are named.
      IssueAssert.Contains(Validate(editor.Map), EnIssueCode.MapOwnerNotLiveLeaf, LilIssueSubject.Area(other), LilIssueSubject.Cell(1, new LilPoint(0, 1, 0)));
    }

    [Fact]
    public void BoundaryWithoutOwnedCell_IsReported()
    {
      // Arrange: A wall face far from any owned cell.
      var map = Storey.Create();
      var face = new LilFaceRef(new LilPoint(10, 10, 0), EnDimension.X);
      map.Spaces[0].WriteFace(face, new LilFace(1, 0, 0, 0));

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapBoundaryWithoutOwnedCell, LilIssueSubject.Face(1, face));
    }

    [Fact]
    public void BoundaryWithOwnedCellOnOneSide_IsAccepted()
    {
      // Arrange: A wall on the hall's outer face (plane X = 0; the cell beyond is unowned).
      var map = Storey.Create();
      map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X), new LilFace(1, 0, 0, 0));

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }
  }

  /// <summary>Entities: anchor, position, type, POI link, mount plane and support.</summary>
  public sealed class EntityTests
  {
    [Fact]
    public void TypeZero_IsReported()
    {
      // Arrange: The chest points at the reserved entry 0.
      var map = Storey.Create();
      map.Entities[0].Type = 0;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityTypeMissing, LilIssueSubject.Entity(1));
    }

    [Fact]
    public void BadVariant_IsReported()
    {
      // Arrange: A negative variant on the chest, and a variant on a reservation made of the torch.
      var (negative, reserve) = (Storey.Create(), Storey.Create());
      negative.Entities[0].Variant = -1;
      reserve.Entities[1].Kind = EnEntityKind.Reserve;
      reserve.Entities[1].Variant = 0;

      // Act/Assert: Both reported.
      IssueAssert.SingleIssue(Validate(negative), EnIssueCode.MapEntityVariantInvalid, LilIssueSubject.Entity(1));
      IssueAssert.Contains(Validate(reserve), EnIssueCode.MapEntityVariantInvalid, LilIssueSubject.Entity(2));
    }

    [Theory]
    [InlineData(0, "null")]   // POI without id
    [InlineData(0, "empty")]  // POI with empty id
    [InlineData(1, "set")]    // prop with id
    public void PoiLinkMismatch_IsReported(int index, string poiId)
    {
      // Arrange: The PoiId.
      var map = Storey.Create();
      map.Entities[index].PoiId = poiId switch { "null" => null, "empty" => Guid.Empty, _ => GraphTestCreate.Id(99) };

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityPoiMismatch, LilIssueSubject.Entity(index + 1));
    }

    [Fact]
    public void DuplicatePoi_IsReported()
    {
      // Arrange: The torch turned into a POI realizing the chest's POI.
      var map = Storey.Create();
      map.Entities[1].Kind = EnEntityKind.Poi;
      map.Entities[1].PoiId = map.Entities[0].PoiId;

      // Act/Assert: Both entities are named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityPoiDuplicate, LilIssueSubject.Entity(1), LilIssueSubject.Entity(2));
    }

    [Fact]
    public void PositionOutsideAnchor_IsReported()
    {
      // Arrange: The chest's position two cells away from its anchor.
      var map = Storey.Create();
      map.Entities[0].Position = new Vector3(2.5f, 0.5f, 0.5f);

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityPositionOutsideAnchor, LilIssueSubject.Entity(1));
    }

    [Fact]
    public void PositionOnAnchorEdgeWithinEpsilon_IsAccepted()
    {
      // Arrange: The chest's position just past the anchor's max corner, within the epsilon.
      var map = Storey.Create();
      map.Entities[0].Position = new Vector3(1 + MapTolerances.PositionEpsilon / 2, 0.5f, 0.5f);

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void AnchorOutsideSpaceBounds_IsReported()
    {
      // Arrange: The chest moved far outside the space.
      var map = Storey.Create();
      map.Entities[0].Anchor = new LilPoint(10, 10, 0);
      map.Entities[0].Position = new Vector3(10.5f, 10.5f, 0.5f);

      // Act/Assert: The entity and its anchor are named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityAnchorInvalid, LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(10, 10, 0)));
    }

    [Fact]
    public void SolidAnchor_IsReported()
    {
      // Arrange: The chest's cell made solid.
      var map = Storey.Create();
      map.Spaces[0].WriteCell(new LilPoint(0, 0, 0), LilCell.Solid(0));

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityAnchorInvalid, LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(0, 0, 0)));
    }

    [Fact]
    public void UnownedAnchor_IsReported()
    {
      // Arrange: The chest's cell freed (the hall keeps its other corners, so bounds are unchanged).
      var map = Storey.Create();
      map.Spaces[0].WriteOwner(new LilPoint(0, 0, 0), 0);

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityAnchorInvalid, LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(0, 0, 0)));
    }

    [Fact]
    public void MountedEntityOffPlane_IsReported()
    {
      // Arrange: The torch pulled 10 cm off the wall.
      var map = Storey.Create();
      map.Entities[1].Position = new Vector3(1.9f, 1.5f, 0.5f);

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityMountOffPlane, LilIssueSubject.Entity(2));
    }

    [Fact]
    public void MountedEntityWithoutSupport_IsReported()
    {
      // Arrange: The torch hung on the open north face of its cell.
      var map = Storey.Create();
      map.Entities[1].Mount = EnMount.YPlus;
      map.Entities[1].Position = new Vector3(1.5f, 2f, 0.5f);

      // Act/Assert: The entity and its anchor are named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityMountUnsupported, LilIssueSubject.Entity(2), LilIssueSubject.Cell(1, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void UndefinedKind_IsReportedOnce()
    {
      // Arrange: An undefined kind on the chest, which has a PoiId, and a negative variant.
      var map = Storey.Create();
      map.Entities[0].Kind = (EnEntityKind)77;
      map.Entities[0].Variant = -1;

      // Act/Assert: Only the enum issue: what an unknown kind may have is unknown.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Entity(1));
    }

    [Fact]
    public void UndefinedMount_IsReportedOnce()
    {
      // Arrange: An undefined mount on the torch.
      var map = Storey.Create();
      map.Entities[1].Mount = (EnMount)30;

      // Act/Assert: Only the enum issue.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Entity(2));
    }
  }

  /// <summary>Entity collision: footprint, crossing, openings, overlap, and which entities are checked.</summary>
  public sealed class CollisionTests
  {
    /// <summary>The Storey map with a prop copy of the chest (id 3), optionally changed.</summary>
    private static LilMap StoreyWithChestCopy(Func<LilEntity, LilEntity>? change = null)
    {
      var map = Storey.Create();
      var copy = map.Entities[0] with { Id = 3, Kind = EnEntityKind.Prop, PoiId = null };
      map.Entities.Add(change?.Invoke(copy) ?? copy);
      return map;
    }

    /// <summary>The Storey map's chest type, for changing its box.</summary>
    private static LilEntityType ChestType(LilMap map) => map.EntityTypes[map.Entities[0].Type];

    [Fact]
    public void Overlap_IsReportedOnLaterEntity()
    {
      // Arrange: A copy of the chest at the same spot.
      var map = StoreyWithChestCopy();

      // Act/Assert: The copy overlaps the chest in the chest's cell.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityOverlap,
        LilIssueSubject.Entity(3), LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(0, 0, 0)));
    }

    [Fact]
    public void FootprintOnUnownedCell_IsReported()
    {
      // Arrange: The chest box reaches 0.1 m into unowned cell (−1, 0, 0).
      var map = Storey.Create();
      ChestType(map).Box = ChestType(map).Box with { Min = new Vector3(-0.6f, -0.25f, 0) };

      // Act/Assert: Reported with that cell.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityFootprintInvalid, LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(-1, 0, 0)));
    }

    [Fact]
    public void SurfaceWithoutMount_IsReported()
    {
      // Arrange: The unmounted chest's type claims a surface.
      var map = Storey.Create();
      ChestType(map).Occupancy = EnOccupancy.Surface;

      // Act/Assert: Reported, naming only the entity.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityFootprintInvalid, LilIssueSubject.Entity(1));
    }

    [Fact]
    public void CrossingWall_IsReported()
    {
      // Arrange: The chest box widened to x 0.25..2.1, through the wall on plane X = 2.
      var map = Storey.Create();
      ChestType(map).Box = ChestType(map).Box with { Max = new Vector3(1.6f, 0.25f, 0.5f) };

      // Act/Assert: The wall face is named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityCrossesBoundary,
        LilIssueSubject.Entity(1), LilIssueSubject.Face(1, new LilFaceRef(new LilPoint(2, 0, 0), EnDimension.X)));
    }

    [Theory]
    [InlineData(0.25f)] // touches the wall's plane
    [InlineData(0.4f)]  // 0.15 m from the plane, but 0.05 m from the 0.2 m wall's surface
    public void CoveringWindow_IsReported(float y)
    {
      // Arrange: In the one-room map, a chair-type entity by the south wall at the window (opening 2).
      var map = TestMaps.OneRoom.Create();
      map.Entities.Add(new LilEntity
      {
        Id = map.Entities.Count + 1, Kind = EnEntityKind.Prop, Type = map.Entities[1].Type, SpaceId = 1,
        Anchor = new LilPoint(1, 0, 1), Position = new Vector3(1.5f, y, 1.25f),
      });

      // Act/Assert: The window face is named.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityBlocksOpening,
        LilIssueSubject.Entity(4), LilIssueSubject.Opening(2), LilIssueSubject.Face(1, new LilFaceRef(new LilPoint(1, 0, 1), EnDimension.Y)));
    }

    [Theory]
    [InlineData(0f, 0.1f, true)]
    [InlineData(0f, 0.05f, false)]
    [InlineData(0.4f, 0f, false)] // on the other side of the wall
    public void StandingInFrontOfADeepDressing_IsReported(float frontDepth, float backDepth, bool reported)
    {
      // Arrange: In the one-room map, a chair-type entity by the south wall, 0.17 m from its surface, at the window; its back is in the room.
      var map = TestMaps.OneRoom.Create();
      map.Strings.Add("test.dressing");
      var window = map.Openings[1];
      (window.Front, window.DressingFrontDepth, window.DressingBackDepth) = (EnFaceSide.A, frontDepth, backDepth);
      if (frontDepth > 0f) window.DressingFront = map.Strings.Count - 1;
      if (backDepth > 0f) window.DressingBack = map.Strings.Count - 1;
      map.Entities.Add(new LilEntity
      {
        Id = map.Entities.Count + 1, Kind = EnEntityKind.Prop, Type = map.Entities[1].Type, SpaceId = 1,
        Anchor = new LilPoint(1, 0, 1), Position = new Vector3(1.5f, 0.52f, 1.25f),
      });

      // Act: Validate the map.
      var result = Validate(map);

      // Assert: The window is covered only where the dressing reaches near the body.
      if (reported)
        IssueAssert.SingleIssue(result, EnIssueCode.MapEntityBlocksOpening,
          LilIssueSubject.Entity(4), LilIssueSubject.Opening(2), LilIssueSubject.Face(1, new LilFaceRef(new LilPoint(1, 0, 1), EnDimension.Y)));
      else IssueAssert.Clean(result);
    }

    [Fact]
    public void SolidWrittenAfterPlacement_IsReported()
    {
      // Arrange: The chest widened over cells (0..1, 0, 0), then cell (1, 0, 0) filled solid behind the editor's back.
      var map = Storey.Create();
      ChestType(map).Box = ChestType(map).Box with { Max = new Vector3(0.9f, 0.25f, 0.5f) };
      map.Spaces[0].WriteCell(new LilPoint(1, 0, 0), LilCell.Solid(0));

      // Act/Assert: The footprint problem is among the issues.
      IssueAssert.Contains(Validate(map), EnIssueCode.MapEntityFootprintInvalid, LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(1, 0, 0)));
    }

    [Fact]
    public void EntityThatCoversTooManyCells_IsReported_AndNotCheckedForCollision()
    {
      // Arrange: The chest copy 4 km long and turned by 45°, so that the box around it holds millions of cells.
      var map = StoreyWithChestCopy(copy => copy with { Type = 0, Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4) });
      map.Strings.Add("beam");
      map.EntityTypes.Add(ChestType(map) with
      {
        Id = (ushort)map.EntityTypes.Count, Key = map.Strings.Count - 1,
        Box = new(new Vector3(-2000, -0.25f, 0), new Vector3(2000, 0.25f, 0.5f)), MapCollisions = [], Surfaces = [],
      });
      map.EntityTypes[^1].InnerBox = map.EntityTypes[^1].Box;
      map.Entities[^1].Type = (ushort)(map.EntityTypes.Count - 1);

      // Act/Assert: Only that, no overlap.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityFootprintInvalid, LilIssueSubject.Entity(3));
    }

    [Fact]
    public void EntityWithABadRotation_IsNotCheckedForCollision()
    {
      // Arrange: The chest copy with a doubled rotation.
      var map = StoreyWithChestCopy(copy => copy with { Rotation = new Quaternion(0, 0, 0, 2) });

      // Act/Assert: Only the rotation issue, no overlap.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapRotationNotUnit, LilIssueSubject.Entity(3));
    }

    [Fact]
    public void MountedEntityOffItsPlane_IsNotCheckedForCollision()
    {
      // Arrange: The chest copy standing on the floor, but 0.1 m above it.
      var map = StoreyWithChestCopy(copy => copy with { Mount = EnMount.Floor, Position = copy.Position with { Z = 0.1f } });

      // Act: Validate.
      var result = Validate(map);

      // Assert: Off its plane, no overlap.
      IssueAssert.Contains(result, EnIssueCode.MapEntityMountOffPlane, LilIssueSubject.Entity(3));
      Assert.DoesNotContain(result.Issues, issue => issue.Code == EnIssueCode.MapEntityOverlap);
    }

    [Fact]
    public void EntityWithPositionOutsideAnchor_IsNotCheckedForCollision()
    {
      // Arrange: The chest copy, its position moved out of its anchor cell.
      var map = StoreyWithChestCopy(copy => copy with { Position = new Vector3(0.5f, 0.5f, 1.6f) });

      // Act/Assert: Only the position issue, no overlap.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityPositionOutsideAnchor, LilIssueSubject.Entity(3));
    }

    [Fact]
    public void RemovedEntity_IsNotChecked()
    {
      // Arrange: A removed copy of the chest at the same spot.
      var map = StoreyWithChestCopy(copy => copy with { Removed = true });

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }
  }

  /// <summary>Pieces: source shape and space, values.</summary>
  public sealed class PieceTests
  {
    [Theory]
    [InlineData(1, "noBox")]     // Cells without a box
    [InlineData(2, "box")]       // Faces with a box as well
    [InlineData(0, "rect")]      // Entity with a rect
    [InlineData(1, "rect")]      // Cells with a rect as well
    [InlineData(2, "noRect")]    // Faces without a rect
    [InlineData(1, "id")]        // Cells with an id
    public void SourceShapeNotFittingKind_IsReported(int index, string change)
    {
      // Arrange: Break one piece's source.
      var map = Storey.Create();
      var source = map.Pieces[index].Source;
      map.Pieces[index].Source = change switch
      {
        "noBox" => source with { Box = null },
        "box" => source with { Box = Box(0, 0, 0, 0, 0, 0) },
        "rect" => source with { Rect = WallRect },
        "noRect" => source with { Rect = null },
        _ => source with { Id = 1 },
      };

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPieceSourceInvalid, LilIssueSubject.Piece(index));
    }

    [Fact]
    public void SourceObjectInAnotherSpace_IsReported()
    {
      // Arrange: The torch's piece moved to a second (empty) space.
      var map = Storey.Create();
      map.Spaces.Add(new LilSpace { Id = 2 });
      map.Pieces[0].SpaceId = 2;

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPieceSourceInvalid, LilIssueSubject.Piece(0));
    }

    [Fact]
    public void NoneSourceWithNothingSet_IsAccepted()
    {
      // Arrange: A transition piece tied to no element.
      var map = Storey.Create();
      map.Pieces.Add(new LilPiece { AssetKey = map.Pieces[0].AssetKey, SpaceId = 1 });

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Fact]
    public void HiddenSidesOfCellAndFacePieces_AreAccepted()
    {
      // Arrange: The pieces from the hall's cells and the wall's faces hide sides.
      var map = Storey.Create();
      map.Pieces[1].HiddenSides = EnPieceSides.All;
      map.Pieces[2].HiddenSides = EnPieceSides.MinX | EnPieceSides.MaxY;

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(map));
    }

    [Theory]
    [InlineData("asset")]
    [InlineData("variant")]
    [InlineData("scale x")]
    [InlineData("scale y")]
    [InlineData("scale z")]
    [InlineData("undefined hidden side")]
    [InlineData("hidden side of an entity")]
    public void InvalidValues_AreReported(string change)
    {
      // Arrange: Break one value of the torch's piece.
      var map = Storey.Create();
      var piece = map.Pieces[0];
      switch (change)
      {
        case "asset": piece.AssetKey = 0; break;
        case "variant": piece.Variant = -1; break;
        case "undefined hidden side": piece.HiddenSides = (EnPieceSides)64; break;
        case "hidden side of an entity": piece.HiddenSides = EnPieceSides.MinX; break;
        case "scale x": piece.Scale = new Vector3(0, 1, 1); break;
        case "scale z": piece.Scale = new Vector3(1, 1, 0); break;
        default: piece.Scale = new Vector3(1, 0, 1); break;
      }

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapPieceValueInvalid, LilIssueSubject.Piece(0));
    }
  }

  /// <summary>Id lists inside objects are strictly ascending.</summary>
  public sealed class OrderingTests
  {
    [Fact]
    public void UnsortedChildIds_AreReported()
    {
      // Arrange: The storey lists its children backwards.
      var map = Storey.Create();
      map.Areas[0].ChildIds = [3, 2];

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapIdListNotAscending, LilIssueSubject.Area(1));
    }

    [Fact]
    public void RepeatedTag_IsReported()
    {
      // Arrange: The storey's tag twice.
      var map = Storey.Create();
      map.Areas[0].Tags.Add(map.Areas[0].Tags[0]);

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapIdListNotAscending, LilIssueSubject.Area(1));
    }

    [Theory]
    [InlineData("FeatureIds", 2)]
    [InlineData("PortalIds", 3)]
    public void RepeatedFeatureOrPortalOfAPassage_IsReported(string list, int passageId)
    {
      // Arrange: A planned passage listing its feature or portal twice.
      var map = FullyPopulated.Create();
      var passage = map.Passages[passageId - 1];
      passage.State = EnPassageState.Planned;
      var ids = list == "FeatureIds" ? passage.FeatureIds : passage.PortalIds;
      ids.Add(Assert.Single(ids));

      // Act/Assert: Reported, naming the list.
      var issue = IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapIdListNotAscending, LilIssueSubject.Passage(passageId));
      Assert.True(issue.Message.StartsWith($"Passage {passageId} {list}:", StringComparison.Ordinal), $"Message: {issue.Message}");
    }

    [Fact]
    public void RepeatedPassageElement_IsReported()
    {
      // Arrange: The portal passage lists its opening twice.
      var map = Passages.Create();
      map.Passages[1].OpeningIds.Add(2);

      // Act/Assert: Reported.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapIdListNotAscending, LilIssueSubject.Passage(2));
    }
  }

  /// <summary>Reservation entities (<see cref="EnEntityKind.Reserve"/>): they claim slots like any entity.</summary>
  public sealed class ReserveTests
  {
    /// <summary>The Storey map with a Reserve copy of the chest (id 3) at the chest's spot, of the given type.</summary>
    private static LilMap StoreyWithReserve(Func<LilMap, ushort>? addType = null)
    {
      var map = Storey.Create();
      var type = addType?.Invoke(map) ?? map.Entities[0].Type;
      map.Entities.Add(map.Entities[0] with { Id = 3, Kind = EnEntityKind.Reserve, PoiId = null, Type = type });
      return map;
    }

    /// <summary>Append a copy of the chest's type with another key and occupancy; returns its index.</summary>
    private static ushort AddChestTypeCopy(LilMap map, string key, EnOccupancy occupancy)
    {
      var chest = map.EntityTypes[map.Entities[0].Type];
      map.Strings.Add(key);
      var index = (ushort)map.EntityTypes.Count;
      map.EntityTypes.Add(new LilEntityType
      {
        Id = index, Key = map.Strings.Count - 1, Box = chest.Box, Occupancy = occupancy,
      });
      return index;
    }

    [Fact]
    public void Reserve_OverlappingEntity_IsReportedAsOverlap()
    {
      // Arrange: A reservation with the chest's body at the chest's spot.
      var map = StoreyWithReserve();

      // Act/Assert: The reservation collides like any entity.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityOverlap,
        LilIssueSubject.Entity(3), LilIssueSubject.Entity(1), LilIssueSubject.Cell(1, new LilPoint(0, 0, 0)));
    }

    /// <summary>
    /// The Storey map with two reservations of the chest's type (ids 3, 4) in free hall cell (1, 0, 0), then
    /// optionally a prop of the same type there (id 5).
    /// </summary>
    private static LilMap StoreyWithTwoReserves(bool addProp)
    {
      var map = Storey.Create();
      var reserve = map.Entities[0] with
      {
        Id = 3, Kind = EnEntityKind.Reserve, PoiId = null, Anchor = new LilPoint(1, 0, 0), Position = map.Entities[0].Position + Vector3.UnitX,
      };
      map.Entities.Add(reserve);
      map.Entities.Add(reserve with { Id = 4 });
      if (addProp) map.Entities.Add(reserve with { Id = 5, Kind = EnEntityKind.Prop });
      return map;
    }

    [Fact]
    public void Reserve_OverlappingReserve_IsNotReported()
    {
      // Arrange: Two reservations of the same cell.
      var map = StoreyWithTwoReserves(addProp: false);

      // Act: Validate.
      var result = Validate(map);

      // Assert: Reservations never conflict with each other.
      Assert.True(result.Issues.Count == 0, $"Issues: {string.Join("; ", result.Issues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void Body_OverTwoReserves_ReportsEveryHolder()
    {
      // Arrange: Two reservations of the same cell, then a prop there (id 5).
      var map = StoreyWithTwoReserves(addProp: true);

      // Act: Validate.
      var issues = Validate(map).Issues;

      // Assert: The prop overlaps both reservations, ascending; nothing else.
      Assert.True(issues.All(issue => issue.Code == EnIssueCode.MapEntityOverlap && issue.Subjects[0] == LilIssueSubject.Entity(5)),
        $"Issues: {string.Join("; ", issues.Select(issue => issue.Message))}");
      Assert.Equal([LilIssueSubject.Entity(3), LilIssueSubject.Entity(4)], issues.Select(issue => issue.Subjects[1]));
    }

    [Fact]
    public void Reserve_WithTypeClaimingNothing_Warns()
    {
      // Arrange: A reservation whose type claims no slots (so it cannot overlap the chest either).
      var map = StoreyWithReserve(map => AddChestTypeCopy(map, "reserve.nothing", EnOccupancy.None));

      // Act: Validate.
      var result = Validate(map);

      // Assert: One warning naming the reservation; the map still passes.
      Assert.True(result.Success, "A reservation claiming nothing should only warn.");
      var issue = Assert.Single(result.Issues);
      Assert.True(issue is { IsError: false, Code: EnIssueCode.MapEntityReserveClaimsNothing }, $"Issue: {issue.Severity} {issue.Code}.");
      Assert.Equal([LilIssueSubject.Entity(3)], issue.Subjects);
    }

    [Fact]
    public void NonReserve_WithTypeClaimingNothing_IsNotReported()
    {
      // Arrange: A prop (not a reservation) whose type claims no slots.
      var map = StoreyWithReserve(map => AddChestTypeCopy(map, "marker.nothing", EnOccupancy.None));
      map.Entities[^1].Kind = EnEntityKind.Prop;

      // Act: Validate.
      var result = Validate(map);

      // Assert: Nothing reported.
      Assert.True(result.Issues.Count == 0, $"Issues: {string.Join("; ", result.Issues.Select(issue => issue.Code))}.");
    }
  }

  /// <summary>Stacking: support rules, pose, shared slots and the exact overlap, on <see cref="TestMaps.Stacking"/>.</summary>
  public sealed class StackingTests
  {
    /// <summary>A raw carried lamp (not through the editor), to break a map on purpose.</summary>
    private static LilEntity RawLamp(LilMap map, int support, Vector3 position, LilPoint anchor) => new()
    {
      Id = map.Entities.Count + 1, Kind = EnEntityKind.Prop, Type = Stacking.Lamp, SpaceId = Stacking.Space, Position = position, Anchor = anchor,
      Support = support,
    };

    [Fact]
    public void Validate_SupportWithHigherId_ReportsSupportInvalid()
    {
      // Arrange: The lamp (2) moved onto a second nightstand added after it (3).
      var editor = Stacking.CreateEditor();
      editor.AddEntity(Stacking.Grid(Stacking.Nightstand, new Vector3(0.5f, 2.5f, 0f), new LilPoint(0, 2, 0)));
      var lamp = editor.AddEntity(Stacking.On(1, Stacking.Lamp, new Vector3(0.5f, 2.5f, Stacking.NightstandTop), new LilPoint(0, 2, 0)));
      var later = editor.AddEntity(Stacking.Grid(Stacking.Nightstand, new Vector3(2.5f, 2.5f, 0f), new LilPoint(2, 2, 0)));
      var map = editor.Map;
      map.Entities[lamp - 1].Support = later;
      map.Entities[lamp - 1].Position = new Vector3(2.5f, 2.5f, Stacking.NightstandTop);
      map.Entities[lamp - 1].Anchor = new LilPoint(2, 2, 0);

      // Act/Assert: Supports must come first.
      var issue = IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntitySupportInvalid, LilIssueSubject.Entity(lamp), LilIssueSubject.Entity(later));
      Assert.Contains("not lower", issue.Message);
    }

    [Fact]
    public void Validate_RawChain_IsClean()
    {
      // Arrange: A crate (2) on a table (1), and a raw lamp on the crate (3): a chain two levels deep.
      var editor = Stacking.CreateEditor();
      var table = editor.AddEntity(Stacking.Grid(Stacking.Table, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0)));
      var crate = editor.AddEntity(Stacking.On(table, Stacking.Crate, new Vector3(1.5f, 1.5f, Stacking.TableTop), new LilPoint(1, 1, 0)));
      var map = editor.Map;
      map.Entities.Add(RawLamp(map, crate, new Vector3(1.5f, 1.5f, Stacking.TableTop + 0.6f), new LilPoint(1, 1, 1)));

      // Act: Validate.
      var result = Validate(map);

      // Assert: Chains have no depth limit.
      Assert.True(result.Issues.Count == 0, $"Issues: {string.Join("; ", result.Issues.Select(issue => issue.Message))}");
    }

    [Theory]
    [InlineData("higher", EnIssueCode.MapEntitySupportInvalid, Stacking.ChainMiddleId)]
    [InlineData("self", EnIssueCode.MapEntitySupportInvalid, Stacking.ChainMiddleId)]
    [InlineData("position", EnIssueCode.MapFloatNotFinite, Stacking.ChainRootId)]
    [InlineData("rotation", EnIssueCode.MapFloatNotFinite, Stacking.ChainRootId)]
    [InlineData("type", EnIssueCode.MapEntityTypeMissing, Stacking.ChainRootId)]
    [InlineData("box", EnIssueCode.MapEntityTypeBoxInvalid, null)]
    [InlineData("space", EnIssueCode.MapEntitySupportInvalid, Stacking.ChainMiddleId)]
    public void Validate_FaultBelowTheDirectSupport_IsReportedWithoutThrowing(string fault, EnIssueCode code, int? entityId)
    {
      // Arrange: A lamp on a crate on a table; the fault lies below the crate, so the lamp's own support looks fit.
      var map = Stacking.CreateChain(fault);

      // Act: Validate; it must not throw.
      var result = Validate(map);

      // Assert: The fault is reported where it is (a bad box at its entity type).
      var subject = entityId is { } id ? LilIssueSubject.Entity(id) : LilIssueSubject.EntityType(Stacking.Table);
      Assert.True(result.Issues.Any(issue => issue.Code == code && issue.Subjects.Contains(subject)),
        $"{fault}: {string.Join("; ", result.Issues.Select(issue => $"{issue.Code} {issue.Message}"))}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_TopOfAChain_IsTestedOnlyWhenItsRootIsPlacedRight(bool isMisplaced)
    {
      // Arrange: Keys floating inside the lamp on top of the chain; when misplaced, the table's anchor is off its position.
      var map = Stacking.CreateChain();
      AddKeysIn(map, new Vector3(1.5f, 1.5f, Stacking.ChainTop + 0.2f));
      if (isMisplaced) map.Entities[Stacking.ChainRootId - 1].Anchor = new LilPoint(2, 1, 0);

      // Act: Validate.
      var result = Validate(map);

      // Assert: On a sound chain the lamp takes part; otherwise it claims nothing, like the crate, and the table is reported.
      if (isMisplaced)
      {
        Assert.True(result.Issues.Any(issue => issue.Code == EnIssueCode.MapEntityPositionOutsideAnchor), "The table's position is reported.");
        Assert.True(result.Issues.All(issue => issue.Code != EnIssueCode.MapEntityOverlap), "Nothing on a misplaced root overlaps.");
      }
      else
        IssueAssert.SingleIssue(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(5), LilIssueSubject.Entity(Stacking.ChainTopId),
          LilIssueSubject.Cell(Stacking.Space, new LilPoint(1, 1, 1)));
    }

    [Fact]
    public void Validate_FaultInTheMiddleOfALongChain_StillTestsTheTop()
    {
      // Arrange: Two books and a lamp piled on a table (entities 2, 3, 4), the lower book at NaN; keys floating inside the lamp.
      var editor = Stacking.CreateEditor();
      var (anchor, bookTop) = (new LilPoint(1, 1, 0), Stacking.TableTop + Stacking.BookThickness);
      var table = editor.AddEntity(Stacking.Grid(Stacking.Table, new Vector3(1.5f, 1.5f, 0f), anchor));
      var lower = editor.AddEntity(Stacking.On(table, Stacking.PileBook, new Vector3(1.5f, 1.5f, Stacking.TableTop), anchor));
      var upper = editor.AddEntity(Stacking.On(lower, Stacking.PileBook, new Vector3(1.5f, 1.5f, bookTop), anchor));
      var lamp = editor.AddEntity(Stacking.On(upper, Stacking.Lamp, new Vector3(1.5f, 1.5f, bookTop + Stacking.BookThickness), anchor));
      var map = editor.Map;
      map.Entities[lower - 1].Position = new Vector3(float.NaN);
      AddKeysIn(map, new Vector3(1.5f, 1.5f, 1.1f));

      // Act: Validate.
      var result = Validate(map);

      // Assert: The lamp's support and root are sound, so its overlap is found.
      IssueAssert.Contains(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(5), LilIssueSubject.Entity(lamp),
        LilIssueSubject.Cell(Stacking.Space, new LilPoint(1, 1, 1)));
    }

    /// <summary>Add raw keys floating free at a position in cell (1, 1, 1).</summary>
    private static void AddKeysIn(LilMap map, Vector3 position) => map.Entities.Add(new LilEntity
    {
      Id = map.Entities.Count + 1, Kind = EnEntityKind.Prop, Type = Stacking.Keys, SpaceId = Stacking.Space, Position = position,
      Anchor = new LilPoint(1, 1, 1),
    });

    [Fact]
    public void Validate_RawPileThroughABoard_ReportsNotOnSurface_AsTheEditorDoes()
    {
      // Arrange: A book in the bookcase's compartment, and a raw vase on it rising past the board above.
      var editor = Stacking.CreateEditor();
      var bookcase = editor.AddEntity(Stacking.Grid(Stacking.Bookcase, new Vector3(1.5f, 0f, 0f), new LilPoint(1, 0, 0)));
      var book = editor.AddEntity(Stacking.On(bookcase, Stacking.PileBook, new Vector3(1.5f, 0.15f, Stacking.CompartmentBottom), new LilPoint(1, 0, 0)));
      var vaseSpec = Stacking.On(book, Stacking.Vase, new Vector3(1.5f, 0.15f, Stacking.CompartmentBottom + Stacking.BookThickness), new LilPoint(1, 0, 0));
      var editorIssues = editor.FindEntityConflicts(vaseSpec);
      var map = editor.Map;
      map.Entities.Add(new LilEntity
      {
        Id = 3, Kind = vaseSpec.Kind, Type = vaseSpec.Type, SpaceId = vaseSpec.SpaceId, Position = vaseSpec.Position, Anchor = vaseSpec.Anchor,
        Support = book,
      });

      // Act/Assert: The validator reports what the editor refuses.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(3), LilIssueSubject.Entity(book));
      Assert.True(editorIssues.Count == 1 && editorIssues[0].Code == EnIssueCode.MapEntityNotOnSurface, "The editor refuses the vase too.");
    }

    [Theory]
    [InlineData(1.54f, false)]
    [InlineData(1.57f, true)]
    public void Validate_RawOverhangingBook_AgreesWithTheEditor(float x, bool isRefused)
    {
      // Arrange: A lying book on the table, and a raw book on it shifted along its length (84% or 72% on the cover).
      var editor = Stacking.CreateEditor();
      var table = editor.AddEntity(Stacking.Grid(Stacking.Table, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0)));
      var book = editor.AddEntity(Stacking.On(table, Stacking.PileBook, new Vector3(1.5f, 1.5f, Stacking.TableTop), new LilPoint(1, 1, 0)));
      var spec = Stacking.On(book, Stacking.PileBook, new Vector3(x, 1.5f, Stacking.TableTop + Stacking.BookThickness), new LilPoint(1, 1, 0));
      var editorIssues = editor.FindEntityConflicts(spec);
      var map = editor.Map;
      map.Entities.Add(new LilEntity
      {
        Id = 3, Kind = spec.Kind, Type = spec.Type, SpaceId = spec.SpaceId, Position = spec.Position, Anchor = spec.Anchor, Support = book,
      });

      // Act: Validate.
      var result = Validate(map);

      // Assert: Both refuse it past the limit and accept it below.
      if (isRefused)
        IssueAssert.SingleIssue(result, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(3), LilIssueSubject.Entity(book));
      else
        Assert.True(result.Issues.Count == 0, $"Issues: {string.Join("; ", result.Issues.Select(issue => issue.Message))}");
      Assert.True((editorIssues.Count > 0) == isRefused, $"The editor agrees: {string.Join("; ", editorIssues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void Validate_RawStandingBookWithPivotInTheCellAbove_IsClean()
    {
      // Arrange: A lying book on the dresser (cover 0.95 m), and a raw book standing on it: pivot at 1.075 m (cell z = 1),
      // anchored in the lower book's cell z = 0.
      var editor = Stacking.CreateEditor();
      var dresser = editor.AddEntity(Stacking.Grid(Stacking.Dresser, new Vector3(1.5f, 0.3f, 0f), new LilPoint(1, 0, 0)));
      var book = editor.AddEntity(Stacking.On(dresser, Stacking.PileBook, new Vector3(1.5f, 0.3f, Stacking.DresserTop), new LilPoint(1, 0, 0)));
      var map = editor.Map;
      map.Entities.Add(new LilEntity
      {
        Id = 3, Kind = EnEntityKind.Prop, Type = Stacking.PileBook, SpaceId = Stacking.Space, Rotation = Stacking.BookStanding,
        Position = new Vector3(1.5f, 0.3f, Stacking.DresserTop + Stacking.BookThickness + Stacking.BookHalfHeight), Anchor = new LilPoint(1, 0, 0),
        Support = book,
      });

      // Act: Validate.
      var result = Validate(map);

      // Assert: A carried entity's position only has to lie in its own footprint.
      Assert.True(result.Issues.Count == 0, $"Issues: {string.Join("; ", result.Issues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void Validate_BookInACarriedCompartment_IsNoStackOverlap()
    {
      // Arrange: An open box on the table, and a raw book lying inside its compartment (inside the box's own box).
      var editor = Stacking.CreateEditor();
      var table = editor.AddEntity(Stacking.Grid(Stacking.Table, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0)));
      var box = editor.AddEntity(Stacking.On(table, Stacking.OpenBox, new Vector3(1.5f, 1.5f, Stacking.TableTop), new LilPoint(1, 1, 0)));
      var map = editor.Map;
      map.Entities.Add(new LilEntity
      {
        Id = 3, Kind = EnEntityKind.Prop, Type = Stacking.PileBook, SpaceId = Stacking.Space,
        Position = new Vector3(1.5f, 1.5f, Stacking.TableTop + Stacking.OpenBoxFloor), Anchor = new LilPoint(1, 1, 0), Support = box,
      });

      // Act: Validate.
      var result = Validate(map);

      // Assert: A support below is never an overlap.
      Assert.True(result.Issues.Count == 0, $"Issues: {string.Join("; ", result.Issues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void Validate_ReserveSupport_ReportsSupportInvalid()
    {
      // Arrange: The nightstand under the lamp made a reservation.
      var map = Stacking.Create();
      map.Entities[Stacking.NightstandId - 1].Kind = EnEntityKind.Reserve;

      // Act/Assert: A reservation carries nothing.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntitySupportInvalid, LilIssueSubject.Entity(Stacking.LampId),
        LilIssueSubject.Entity(Stacking.NightstandId));
    }

    [Fact]
    public void Validate_FloatingLamp_ReportsNotOnSurface()
    {
      // Arrange: The lamp lifted 0.1 m off the nightstand.
      var map = Stacking.Create();
      map.Entities[Stacking.LampId - 1].Position += new Vector3(0f, 0f, 0.1f);

      // Act/Assert: Not on the surface.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(Stacking.LampId),
        LilIssueSubject.Entity(Stacking.NightstandId));
    }

    [Fact]
    public void Validate_TwoLampsInOnePlace_ReportsStackOverlap()
    {
      // Arrange: A second lamp, raw, where the first stands.
      var map = Stacking.Create();
      map.Entities.Add(RawLamp(map, Stacking.NightstandId, new Vector3(0.5f, 2.5f, Stacking.NightstandTop), new LilPoint(0, 2, 0)));

      // Act/Assert: One exact overlap, naming the earlier lamp; they share no slot outside the nightstand.
      IssueAssert.SingleIssue(Validate(map), EnIssueCode.MapEntityStackOverlap, LilIssueSubject.Entity(3), LilIssueSubject.Entity(Stacking.LampId));
    }

    [Fact]
    public void Validate_ItemAcrossTwoFrames_AgreesWithEditor()
    {
      // Arrange: Two tall frames on the dresser share the cell above; a raw TV floating in that cell across their tops.
      var editor = Stacking.CreateEditor();
      var dresser = editor.AddEntity(Stacking.Grid(Stacking.Dresser, new Vector3(1.5f, 0.3f, 0f), new LilPoint(1, 0, 0))); // Flush with the south wall.
      editor.AddEntity(Stacking.On(dresser, Stacking.Frame, new Vector3(1.3f, 0.35f, Stacking.DresserTop), new LilPoint(1, 0, 0)));
      editor.AddEntity(Stacking.On(dresser, Stacking.Frame, new Vector3(1.7f, 0.35f, Stacking.DresserTop), new LilPoint(1, 0, 0)));
      var shelfSpec = Stacking.Grid(Stacking.Tv, new Vector3(1.5f, 0.45f, 1.2f), new LilPoint(1, 0, 1));
      var editorIssues = editor.FindEntityConflicts(shelfSpec);
      var map = editor.Map;
      map.Entities.Add(new LilEntity
      {
        Id = 4, Kind = shelfSpec.Kind, Type = shelfSpec.Type, SpaceId = shelfSpec.SpaceId, Position = shelfSpec.Position, Anchor = shelfSpec.Anchor,
        Mount = shelfSpec.Mount,
      });

      // Act: Validate.
      var result = Validate(map);

      // Assert: One overlap per frame, as the editor reports.
      IssueAssert.OnlyCode(result, EnIssueCode.MapEntityOverlap, 2);
      Assert.True(editorIssues.Count == 2 && editorIssues.All(issue => issue.Code == EnIssueCode.MapEntityOverlap),
        "The editor reports the same two overlaps.");
      IssueAssert.Contains(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(4), LilIssueSubject.Entity(2),
        LilIssueSubject.Cell(Stacking.Space, new LilPoint(1, 0, 1)));
      IssueAssert.Contains(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(4), LilIssueSubject.Entity(3),
        LilIssueSubject.Cell(Stacking.Space, new LilPoint(1, 0, 1)));
    }
  }

  /// <summary>Bodies drawn into a movement-blocking boundary (<see cref="Thickness"/>).</summary>
  public sealed class BoundaryVolumeTests
  {
    [Fact]
    public void Validate_CeilingMadeThicker_ReportsHitsBoundary_AsTheEditorDoes()
    {
      // Arrange: The 1 m storey's table (drawn up to 0.875 m), then the slab type thickened to 0.5 m after placement.
      var editor = Thickness.CreateEditor(1);
      var table = editor.AddEntity(Thickness.Grid(Thickness.Table, new Vector3(1f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));
      var map = editor.Map;
      map.BoundaryTypes[Thickness.Slab].Thickness = 0.5f;

      // Act: Validate; ask the editor about the same table once it is removed.
      var result = Validate(map);
      editor.RemoveEntity(table);
      var editorIssues = editor.FindEntityConflicts(Thickness.Grid(Thickness.Table, new Vector3(1f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));

      // Assert: The first ceiling face over the footprint, in (Z, Y, X) order; the editor reports the same face.
      var face = LilIssueSubject.Face(Thickness.Space, new LilFaceRef(new LilPoint(0, 1, 1), EnDimension.Z));
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityHitsBoundary, LilIssueSubject.Entity(table), face);
      var editorIssue = Assert.Single(editorIssues);
      Assert.True(editorIssue.Code == EnIssueCode.MapEntityHitsBoundary && editorIssue.Subjects[^1] == face, $"Editor reports {editorIssue}.");
    }
  }

  /// <summary>Drawn overlap and mount contact (<see cref="TestMaps.Drawn"/>): the validator agrees with the editor.</summary>
  public sealed class DrawnOverlapTests
  {
    /// <summary>Ask the editor about a spec, then add it raw to the map (the next id); the editor's issues.</summary>
    private static IReadOnlyList<LilIssue> AddRaw(LevelMapEditor editor, LilEntitySpec spec)
    {
      var issues = editor.FindEntityConflicts(spec);
      var map = editor.Map;
      map.Entities.Add(new LilEntity
      {
        Id = map.Entities.Count + 1, Kind = spec.Kind, Type = spec.Type, SpaceId = spec.SpaceId, Position = spec.Position, Anchor = spec.Anchor,
        Mount = spec.Mount, Rotation = spec.Rotation,
      });
      return issues;
    }

    [Fact]
    public void Validate_OverlappingPictures_ReportsOverlap_AsTheEditorDoes()
    {
      // Arrange: A picture, then a raw one overlapping it on the same face.
      var editor = Drawn.CreateEditor();
      editor.AddEntity(Drawn.OnSouthWall(Drawn.Picture, 0.47f, 1.5f, 0));
      var editorIssues = AddRaw(editor, Drawn.OnSouthWall(Drawn.Picture, 0.6f, 1.5f, 0));

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: One overlap with the first, as the editor reports.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(2), LilIssueSubject.Entity(1),
        LilIssueSubject.Cell(Drawn.Space, new LilPoint(0, 0, 1)));
      Assert.True(editorIssues.Count == 1 && editorIssues[0].Code == EnIssueCode.MapEntityOverlap, "The editor reports the same overlap.");
    }

    [Fact]
    public void Validate_CarpetMovedOverAnother_AcrossAThicknessStep_ReportsOverlap()
    {
      // Arrange: A 0.25 m slab under cell (2, 1, 0) beside the 0.2 m one; a carpet reaching onto it, and one beside that carpet.
      var editor = Drawn.CreateEditor();
      var thicker = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "slab.thicker", Kind = EnBoundaryKind.Slab, Thickness = 0.25f,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      });
      editor.FillFaces(Drawn.Space, new LilFaceRect(EnDimension.Z, 0, 2, 1, 1, 1), new LilFace(thicker, 0, 0, 0));
      editor.AddEntity(Drawn.Grid(Drawn.Carpet, new Vector3(1.95f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));
      var moved = editor.AddEntity(Drawn.OnFloor(Drawn.Carpet, 1.5f, 1.5f));
      IssueAssert.Clean(Validate(editor.Map));

      // Act: Move the second over the first by hand.
      editor.Map.Entities[moved - 1].Position = new Vector3(1.7f, 1.5f, 0f);
      var result = Validate(editor.Map);

      // Assert: One overlap, although the carpets are drawn 0.025 m apart in height.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(moved), LilIssueSubject.Entity(1),
        LilIssueSubject.Cell(Drawn.Space, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void Validate_PictureBehindAWardrobe_ReportsOverlap_AsTheEditorDoes()
    {
      // Arrange: A wardrobe 0.08 m from the south wall, then a raw picture on the wall behind it.
      var editor = Drawn.CreateEditor();
      editor.AddEntity(Drawn.Grid(Drawn.Wardrobe, new Vector3(1.5f, 0.08f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));
      var editorIssues = AddRaw(editor, Drawn.OnSouthWall(Drawn.Picture, 1.5f, 1.5f, 1));

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: The grown wardrobe overlaps it, as the editor reports.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(2), LilIssueSubject.Entity(1),
        LilIssueSubject.Cell(Drawn.Space, new LilPoint(1, 0, 1)));
      Assert.True(editorIssues.Count == 1 && editorIssues[0].Code == EnIssueCode.MapEntityOverlap, "The editor reports the same overlap.");
    }

    [Fact]
    public void Validate_BodiesOnOppositeSidesOfAThinWall_ReportsNothing_AsTheEditorDoes()
    {
      // Arrange: A body against each side of a 0.15 m wall, the second one raw.
      var (editor, below, above) = Drawn.CreateBoxesAcrossWall(EnDimension.Y, 0.15f);
      editor.AddEntity(below);
      var editorIssues = AddRaw(editor, above);

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: The wall separates them.
      IssueAssert.Codes(result);
      Assert.True(editorIssues.Count == 0, $"The editor reports: {string.Join(" | ", editorIssues.Select(issue => issue.Message))}.");
    }

    [Fact]
    public void Validate_PictureInsideABodyClippingIntoAThickWall_ReportsOverlap_AsTheEditorDoes()
    {
      // Arrange: A body drawn deep into a wall's thick part, then a raw picture on the thin part, reaching into it.
      var (editor, body, picture) = Drawn.CreateClippedColumn(thickEast: false);
      editor.AddEntity(body);
      var editorIssues = AddRaw(editor, picture);

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: One overlap with the body, as the editor reports.
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(2), LilIssueSubject.Entity(1),
        LilIssueSubject.Cell(Drawn.Space, new LilPoint(0, 1, 1)));
      Assert.True(editorIssues.Count == 1 && editorIssues[0].Code == EnIssueCode.MapEntityOverlap, "The editor reports the same overlap.");
    }

    [Fact]
    public void Validate_WardrobeAndBookcaseInTheThickWallCorner_ReportsThePairOnce_AsTheEditorDoes()
    {
      // Arrange: A wardrobe drawn 0.3 m off the 0.6 m west wall into column x = 1, then a raw bookcase there, then a raw
      // chair clear of both.
      var editor = Drawn.CreateEditor();
      editor.AddEntity(Drawn.Grid(Drawn.Wardrobe, new Vector3(0.5f, 0f, 0f), new LilPoint(0, 0, 0), EnMount.Floor));
      var editorIssues = AddRaw(editor, Drawn.Grid(Drawn.LowBookcase, new Vector3(1.5f, 0f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));
      AddRaw(editor, Drawn.OnFloor(Drawn.Chair, 2.5f, 1.5f));

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: One overlap, at the later id, in the cell of the overlap's center, as the editor reports.
      var cell = LilIssueSubject.Cell(Drawn.Space, new LilPoint(1, 0, 0));
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(2), LilIssueSubject.Entity(1), cell);
      Assert.True(editorIssues.Count == 1 && editorIssues[0].Code == EnIssueCode.MapEntityOverlap && editorIssues[0].Subjects[^1] == cell,
        "The editor reports the same overlap.");
    }

    [Fact]
    public void Validate_ItemIntoABookInsideItsTablesCells_ReportsOverlap_AsTheEditorDoes()
    {
      // Arrange: A table and a book on it, which holds no slot; then a raw book floating into it.
      var editor = Drawn.CreateEditor();
      var table = editor.AddEntity(Drawn.OnFloor(Drawn.Table, 1.5f, 1.5f));
      var book = editor.AddEntity(Drawn.On(table, Drawn.Book, new Vector3(1.6f, 1.5f, Drawn.TableTop), new LilPoint(1, 1, 0)));
      var editorIssues = AddRaw(editor, Drawn.Grid(Drawn.Book, new Vector3(1.6f, 1.5f, 0.87f), new LilPoint(1, 1, 0)));

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: Found through the table, as the editor finds it.
      var cell = LilIssueSubject.Cell(Drawn.Space, new LilPoint(1, 1, 0));
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(3), LilIssueSubject.Entity(book), cell);
      Assert.True(editorIssues.Count == 1 && editorIssues[0].Subjects[^1] == cell, "The editor reports the same overlap.");
    }

    [Fact]
    public void Validate_BookOverhangingATableIntoALamp_ReportsOverlap_AsTheEditorDoes()
    {
      // Arrange: A table, a lamp touching its east side, then a raw book on the table overhanging into the lamp.
      var editor = Drawn.CreateEditor();
      var table = editor.AddEntity(Drawn.OnFloor(Drawn.Table, 1.6f, 1.5f));
      var lamp = editor.AddEntity(Drawn.OnFloor(Drawn.Lamp, 2.15f, 1.5f));
      var spec = Drawn.On(table, Drawn.Book, new Vector3(1.92f, 1.5f, Drawn.TableTop), new LilPoint(1, 1, 0));
      var editorIssues = editor.FindEntityConflicts(spec);
      editor.Map.Entities.Add(new LilEntity
      {
        Id = editor.Map.Entities.Count + 1, Kind = spec.Kind, Type = spec.Type, SpaceId = spec.SpaceId, Position = spec.Position, Anchor = spec.Anchor,
        Rotation = spec.Rotation, Support = table,
      });

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: The carried book overlaps the lamp, as the editor reports.
      var cell = LilIssueSubject.Cell(Drawn.Space, new LilPoint(2, 1, 0));
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(3), LilIssueSubject.Entity(lamp), cell);
      Assert.True(editorIssues.Count == 1 && editorIssues[0].Subjects[^1] == cell, "The editor reports the same overlap.");
    }

    [Theory]
    [InlineData(0.9f, 0f, EnMount.YMinus, true)]
    [InlineData(0.9f, 0.025f, EnMount.YMinus, false)]
    [InlineData(0.8f, 0f, EnMount.YMinus, false)]
    [InlineData(1f, 0f, EnMount.Floor, true)]
    [InlineData(1f, 0.075f, EnMount.Floor, false)]
    public void Validate_SurfaceItemBetweenTwoWalls_FitsByItsInnerBox_AsTheEditorDoes(float width, float margin, EnMount mount, bool refused)
    {
      // Arrange: In the 1 m corridor at x = 3 (0.85 m between the walls' surfaces), a raw painting on its south wall or a
      // raw rug on its floor, allowed to clip by a margin on each side.
      var editor = Thickness.CreateEditor(3);
      var isRug = mount == EnMount.Floor;
      var (min, max) = isRug
        ? (new Vector3(-width / 2, -width / 2, 0f), new Vector3(width / 2, width / 2, 0.01f))
        : (new Vector3(-width / 2, 0f, -0.3f), new Vector3(width / 2, 0.05f, 0.3f));
      var type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.wide", Box = new(min, max), InnerBox = new(min + new Vector3(margin, 0f, 0f), max - new Vector3(margin, 0f, 0f)),
        Occupancy = EnOccupancy.Surface,
      });
      var spec = isRug
        ? Thickness.Grid(type, new Vector3(3.5f, 1.5f, 0f), new LilPoint(3, 1, 0), mount)
        : Thickness.Grid(type, new Vector3(3.5f, 0f, 1.5f), new LilPoint(3, 0, 1), mount);
      var editorIssues = AddRaw(editor, spec);

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: Refused at the corridor's west wall by both, or by neither.
      var hits = result.Issues.Where(issue => issue.Code == EnIssueCode.MapEntityHitsBoundary).ToList();
      Assert.True(hits.Count == (refused ? 1 : 0), $"Validator: {string.Join(" | ", hits.Select(issue => issue.Message))}.");
      Assert.True(editorIssues.Count == (refused ? 1 : 0), $"Editor: {string.Join(" | ", editorIssues.Select(issue => issue.Message))}.");
      if (!refused) return;
      var face = LilIssueSubject.Face(Thickness.Space, new LilFaceRef(new LilPoint(3, isRug ? 1 : 0, isRug ? 0 : 1), EnDimension.X));
      Assert.True(editorIssues[0].Code == EnIssueCode.MapEntityHitsBoundary && editorIssues[0].Subjects[^1] == face, $"Editor: {editorIssues[0].Message}.");
      Assert.True(hits[0].Subjects[^1] == face, $"Validator: {hits[0].Message}.");
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.02f, true)]
    public void Validate_PaintingWithoutRoomBesideAFrame_HitsBoundary_AsTheEditorDoes(float protrusion, bool refused)
    {
      // Arrange: In the 1 m corridor at x = 3 (0.85 m between the walls' surfaces), a raw 0.84 m painting on its south
      // wall; its west wall has a window beside the painting, whose frame may stand out.
      var editor = Thickness.CreateEditor(3);
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = Thickness.Space, Rect = new LilFaceRect(EnDimension.X, 3, 0, 1, 1, 1), Kind = EnOpeningKind.Window, FrameProtrusion = protrusion,
      });
      var type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.wide", Box = new(new Vector3(-0.42f, 0f, -0.3f), new Vector3(0.42f, 0.05f, 0.3f)), Occupancy = EnOccupancy.Surface,
      });
      var editorIssues = AddRaw(editor, Thickness.Grid(type, new Vector3(3.5f, 0f, 1.5f), new LilPoint(3, 0, 1), EnMount.YMinus));

      // Act: Validate.
      var hits = Validate(editor.Map).Issues.Where(issue => issue.Code == EnIssueCode.MapEntityHitsBoundary).ToList();

      // Assert: Refused at the window by both, or by neither.
      Assert.True(hits.Count == (refused ? 1 : 0), $"Validator: {string.Join(" | ", hits.Select(issue => issue.Message))}.");
      Assert.True(editorIssues.Count == (refused ? 1 : 0), $"Editor: {string.Join(" | ", editorIssues.Select(issue => issue.Message))}.");
      if (!refused) return;
      var face = LilIssueSubject.Face(Thickness.Space, new LilFaceRef(new LilPoint(3, 0, 1), EnDimension.X));
      Assert.True(editorIssues[0].Code == EnIssueCode.MapEntityHitsBoundary && editorIssues[0].Subjects[^1] == face, $"Editor: {editorIssues[0].Message}.");
      Assert.True(hits[0].Subjects[^1] == face, $"Validator: {hits[0].Message}.");
    }

    [Fact]
    public void Validate_PaintingMovedOffAWallOntoAnother_ReportsOverlap_AsTheEditorDoes()
    {
      // Arrange: On the south wall, a painting at x 1.2..2.0 and a raw one at x 2.1..2.9 clear of the wall on plane X = 3
      // (its surface at 2.925); then the same with the second at x 2.2..3.0, drawn 0.075 m further from that wall, and
      // the first at x 1.35..2.15, which it only overlaps as drawn.
      var clear = Thickness.CreateEditor(3);
      clear.AddEntity(Thickness.Grid(Thickness.Painting, new Vector3(1.6f, 0f, 1.5f), new LilPoint(1, 0, 1), EnMount.YMinus));
      var clearIssues = AddRaw(clear, Thickness.Grid(Thickness.Painting, new Vector3(2.5f, 0f, 1.5f), new LilPoint(2, 0, 1), EnMount.YMinus));
      var moved = Thickness.CreateEditor(3);
      moved.AddEntity(Thickness.Grid(Thickness.Painting, new Vector3(1.75f, 0f, 1.5f), new LilPoint(1, 0, 1), EnMount.YMinus));
      var movedIssues = AddRaw(moved, Thickness.Grid(Thickness.Painting, new Vector3(2.6f, 0f, 1.5f), new LilPoint(2, 0, 1), EnMount.YMinus));

      // Act: Validate.
      var clearOverlaps = Validate(clear.Map).Issues.Where(issue => issue.Code == EnIssueCode.MapEntityOverlap).ToList();
      var movedOverlaps = Validate(moved.Map).Issues.Where(issue => issue.Code == EnIssueCode.MapEntityOverlap).ToList();

      // Assert: Only the moved painting overlaps, for both.
      Assert.True(clearIssues.Count == 0 && clearOverlaps.Count == 0, $"Clear: editor {clearIssues.Count}, validator {clearOverlaps.Count} issues.");
      Assert.True(movedIssues.Count == 1 && movedIssues[0].Code == EnIssueCode.MapEntityOverlap,
        $"Editor: {string.Join(" | ", movedIssues.Select(issue => issue.Message))}.");
      Assert.True(movedOverlaps.Count == 1, $"Validator: {movedOverlaps.Count} overlaps.");
    }

    [Fact]
    public void Validate_PictureMostlyOffItsWall_ReportsMountContactLow_AsTheEditorDoes()
    {
      // Arrange: A raw picture resting on 75% of the south wall, reaching over column 3, which has none.
      var editor = Drawn.CreateEditor();
      var editorIssues = AddRaw(editor, Drawn.OnSouthWall(Drawn.Picture, 2.925f, 0.5f, 2));

      // Act: Validate.
      var result = Validate(editor.Map);

      // Assert: Low contact at column 3's face, as the editor reports.
      var face = LilIssueSubject.Face(Drawn.Space, new LilFaceRef(new LilPoint(3, 0, 0), EnDimension.Y));
      IssueAssert.SingleIssue(result, EnIssueCode.MapEntityMountContactLow, LilIssueSubject.Entity(1), face);
      Assert.True(editorIssues.Count == 1 && editorIssues[0].Code == EnIssueCode.MapEntityMountContactLow && editorIssues[0].Subjects[^1] == face,
        "The editor reports the same face.");
    }
  }

  /// <summary>Openings too small: no glass, or too small to walk or crawl through (<c>MapOpeningTooSmall</c>).</summary>
  public sealed class OpeningClearanceTests
  {
    /// <summary>A 1×1 rect on <see cref="OneRoom"/>'s north wall (plane Y = 3) at column x, row 1, clear of every corner.</summary>
    private static LilFaceRect North(int x) => new(EnDimension.Y, 3, x, 1, 1, 1);

    /// <summary>A 1×2 rect on the north wall at column x, rows 0–1, standing on the 0.25 m floor slab.</summary>
    private static LilFaceRect NorthDoor(int x) => new(EnDimension.Y, 3, x, 0, 1, 2);

    /// <summary><see cref="OneRoom"/> with openings added (ids from 3).</summary>
    private static LevelMapEditor Room(params (LilFaceRect Rect, EnOpeningKind Kind, LilInset Inset)[] openings)
    {
      var editor = OneRoom.CreateEditor();
      foreach (var (rect, kind, inset) in openings)
        editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = rect, Kind = kind, Inset = inset });
      return editor;
    }

    /// <summary>Join two openings.</summary>
    private static void Join(LevelMapEditor editor, int a, int b) =>
      editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(a), B = LilMapObjectRef.Opening(b) });

    /// <summary>The <c>MapOpeningTooSmall</c> issues of a result.</summary>
    private static LilIssue[] TooSmall(LilResult result) => result.Issues.Where(issue => issue.Code == EnIssueCode.MapOpeningTooSmall).ToArray();

    /// <summary>An inset with the given margins left and right, 0.1 m sill and lintel.</summary>
    private static LilInset Sides(float left, float right) => new(left, 0.1f, right, 0.1f);

    #region Windows

    [Fact]
    public void Window_WithAlmostNoGlass_IsAnError()
    {
      // Arrange: A window whose side insets leave 0.05 m of glass.
      var editor = Room((North(1), EnOpeningKind.Window, Sides(0.45f, 0.5f)));

      // Act: Validate the map.
      var result = Validate(editor.Map);

      // Assert: One error naming the window, its faces and the shortfall.
      var issue = IssueAssert.SingleIssue(result, EnIssueCode.MapOpeningTooSmall, LilIssueSubject.Opening(3), LilIssueSubject.Faces(1, North(1)));
      Assert.True(issue.Message.Contains("Opening 3 (Window)", StringComparison.Ordinal)
        && issue.Message.Contains("0.05 × 0.80 m is below 0.10 × 0.10 m", StringComparison.Ordinal),
        $"Message: {issue.Message}");
    }

    [Fact]
    public void Window_WithSomeGlass_IsClean()
    {
      // Arrange: 0.2 m of glass.
      var editor = Room((North(1), EnOpeningKind.Window, Sides(0.4f, 0.4f)));

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(editor.Map));
    }

    [Fact]
    public void Window_AtExactlyTheMinimumGlass_IsClean()
    {
      // Arrange: 1 − 0.1 − 0.8 m of glass, which in floats lands a hair under 0.1.
      var editor = Room((North(1), EnOpeningKind.Window, Sides(0.1f, 0.8f)));

      // Act/Assert: Within the tolerance, so no issue.
      IssueAssert.Clean(Validate(editor.Map));
    }

    [Fact]
    public void WindowPart_WithAlmostNoGlass_IsCleanWhenJoined()
    {
      // Arrange: The almost-glassless window joined to a normal neighbor.
      var editor = Room((North(1), EnOpeningKind.Window, Sides(0.45f, 0.5f)), (North(2), EnOpeningKind.Window, Sides(0.1f, 0.1f)));
      Join(editor, 3, 4);

      // Act/Assert: Their glass runs across the joint: 2 − 0.45 − 0.1 m.
      IssueAssert.Clean(Validate(editor.Map));
    }

    [Fact]
    public void JoinedWindows_WithAlmostNoGlassTogether_AreOneError()
    {
      // Arrange: Two joined windows whose glass is 2 − 0.97 − 0.96 m wide.
      var editor = Room((North(1), EnOpeningKind.Window, Sides(0.97f, 0.01f)), (North(2), EnOpeningKind.Window, Sides(0.01f, 0.96f)));
      Join(editor, 3, 4);

      // Act: Validate the map.
      var issue = Assert.Single(TooSmall(Validate(editor.Map)));

      // Assert: One error for the row, naming both windows first and then their faces.
      Assert.True(issue.Message.Contains("Openings 3, 4 (Window, joined): clear 0.07 × 0.80 m", StringComparison.Ordinal), $"Message: {issue.Message}");
      Assert.Equal([LilIssueSubject.Opening(3), LilIssueSubject.Opening(4), LilIssueSubject.Faces(1, North(1)), LilIssueSubject.Faces(1, North(2))], issue.Subjects);
    }

    [Fact]
    public void WindowPart_WithAlmostNoGlass_IsAnErrorWhenNotJoined()
    {
      // Arrange: The same two windows, not joined.
      var editor = Room((North(1), EnOpeningKind.Window, Sides(0.45f, 0.5f)), (North(2), EnOpeningKind.Window, Sides(0.1f, 0.1f)));

      // Act/Assert: Only the first one errs.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapOpeningTooSmall, LilIssueSubject.Opening(3), LilIssueSubject.Faces(1, North(1)));
    }

    #endregion

    #region Doorways and arches

    [Theory]
    [InlineData(0.25f, true)]
    [InlineData(0.1f, false)]
    public void Doorway_TooNarrow_IsAnError(float jamb, bool error)
    {
      // Arrange: A 1×2 doorway on the floor with jambs of a width.
      var editor = Room((NorthDoor(1), EnOpeningKind.Doorway, new LilInset(jamb, 0.125f, jamb, 0.1f)));

      // Act/Assert: 0.5 m clear is too narrow, 0.8 m is not.
      Assert.True(TooSmall(Validate(editor.Map)).Length == (error ? 1 : 0), $"Jambs {jamb}: {Validate(editor.Map).Summary()}");
    }

    [Fact]
    public void Doorway_TooLow_IsAnError()
    {
      // Arrange: A 0.4 m lintel: 2 − 0.125 − 0.4 m high.
      var editor = Room((NorthDoor(1), EnOpeningKind.Doorway, new LilInset(0.1f, 0.125f, 0.1f, 0.4f)));

      // Act/Assert: Below the walking height.
      var issue = Assert.Single(TooSmall(Validate(editor.Map)));
      Assert.True(issue.Message.Contains("0.80 × 1.48 m is below 0.60 × 1.70 m", StringComparison.Ordinal), $"Message: {issue.Message}");
    }

    [Fact]
    public void JoinedDoorways_AreOneDoubleDoor()
    {
      // Arrange: Two 1×2 doorways side by side, 0.3 m jambs each side (0.4 m clear each), joined.
      var editor = Room((NorthDoor(1), EnOpeningKind.Doorway, new LilInset(0.3f, 0.125f, 0.3f, 0.1f)),
        (NorthDoor(2), EnOpeningKind.Doorway, new LilInset(0.3f, 0.125f, 0.3f, 0.1f)));
      Join(editor, 3, 4);

      // Act/Assert: 2 − 0.3 − 0.3 = 1.4 m clear: no issue.
      IssueAssert.Clean(Validate(editor.Map));
    }

    [Fact]
    public void UnjoinedNarrowDoorways_AreTwoErrors()
    {
      // Arrange: The same doorways, not joined.
      var editor = Room((NorthDoor(1), EnOpeningKind.Doorway, new LilInset(0.3f, 0.125f, 0.3f, 0.1f)),
        (NorthDoor(2), EnOpeningKind.Doorway, new LilInset(0.3f, 0.125f, 0.3f, 0.1f)));

      // Act/Assert: One error each.
      var issues = TooSmall(Validate(editor.Map));
      Assert.True(issues.Length == 2 && issues[0].Subjects[0] == LilIssueSubject.Opening(3) && issues[1].Subjects[0] == LilIssueSubject.Opening(4),
        $"Issues: {string.Join("; ", issues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void Arch_TooNarrow_IsAnError()
    {
      // Arrange: A 1×2 arch with 0.25 m jambs.
      var editor = Room((NorthDoor(1), EnOpeningKind.Arch, new LilInset(0.25f, 0.125f, 0.25f, 0.1f)));

      // Act/Assert: The walking size applies.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapOpeningTooSmall, LilIssueSubject.Opening(3), LilIssueSubject.Faces(1, NorthDoor(1)));
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.3f, true)]
    public void OneRowDoorway_IsACrawlspace(float jamb, bool error)
    {
      // Arrange: A 1×1 doorway with jambs of a width and a 0.3 m lintel.
      var editor = Room((North(1), EnOpeningKind.Doorway, new LilInset(jamb, 0, jamb, 0.3f)));

      // Act/Assert: Measured at the crawling size: 1 × 0.7 m passes, 0.4 × 0.7 m doesn't.
      var issues = TooSmall(Validate(editor.Map));
      Assert.True(issues.Length == (error ? 1 : 0), $"Jambs {jamb}: {string.Join("; ", issues.Select(issue => issue.Message))}");
      if (error) Assert.True(issues[0].Message.Contains("below 0.50 × 0.50 m", StringComparison.Ordinal), $"Message: {issues[0].Message}");
    }

    [Fact]
    public void PassagesFixture_OneStoreyDoorways_AreClean()
    {
      // Act/Assert: The 1×1 doorways of the one-storey fixture are crawlspaces large enough.
      IssueAssert.Clean(Validate(Passages.Create()));
    }

    #endregion

    #region Crawling

    [Fact]
    public void Vent_TooSmall_IsAnError()
    {
      // Arrange: A 1×1 vent with 0.3 m insets all round (0.4 m clear).
      var editor = Room((North(1), EnOpeningKind.Vent, new LilInset(0.3f, 0.3f, 0.3f, 0.3f)));

      // Act/Assert: Below the crawling size.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapOpeningTooSmall, LilIssueSubject.Opening(3), LilIssueSubject.Faces(1, North(1)));
    }

    [Fact]
    public void Hatch_TooSmall_IsAnError()
    {
      // Arrange: A 1×1 hatch in the floor slab with 0.3 m insets all round.
      var rect = new LilFaceRect(EnDimension.Z, 0, 1, 1, 1, 1);
      var editor = Room((rect, EnOpeningKind.Hatch, new LilInset(0.3f, 0.3f, 0.3f, 0.3f)));

      // Act/Assert: Below the crawling size, either horizontal axis.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapOpeningTooSmall, LilIssueSubject.Opening(3), LilIssueSubject.Faces(1, rect));
    }

    [Fact]
    public void Hole_LargeEnough_IsClean()
    {
      // Arrange: A 1×1 hole with 0.2 m insets (0.6 m clear).
      var editor = Room((North(1), EnOpeningKind.Hole, new LilInset(0.2f, 0.2f, 0.2f, 0.2f)));

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(editor.Map));
    }

    #endregion

    #region Skipped and configured

    [Fact]
    public void RemovedOpening_IsNotChecked()
    {
      // Arrange: The almost-glassless window, removed.
      var editor = Room((North(1), EnOpeningKind.Window, Sides(0.45f, 0.5f)));
      editor.RemoveOpening(3);

      // Act/Assert: No issue.
      IssueAssert.Clean(Validate(editor.Map));
    }

    [Fact]
    public void InvalidInset_IsReportedOnlyAsInvalid()
    {
      // Arrange: Side insets that leave no clear area.
      var editor = Room((North(1), EnOpeningKind.Window, Sides(0.1f, 0.1f)));
      editor.Map.Openings[2].Inset = Sides(0.6f, 0.6f);

      // Act/Assert: Only MapOpeningInsetInvalid.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapOpeningInsetInvalid, LilIssueSubject.Opening(3));
    }

    [Fact]
    public void UndefinedKind_IsReportedOnlyAsUndefined()
    {
      // Arrange: A tiny vent, its kind then made undefined.
      var editor = Room((North(1), EnOpeningKind.Vent, new LilInset(0.45f, 0.45f, 0.45f, 0.45f)));
      editor.Map.Openings[2].Kind = (EnOpeningKind)99;

      // Act/Assert: Only MapEnumUndefined.
      IssueAssert.SingleIssue(Validate(editor.Map), EnIssueCode.MapEnumUndefined, LilIssueSubject.Opening(3));
    }

    [Fact]
    public void MinimumsAtZero_DisableTheCheck()
    {
      // Arrange: The almost-glassless window; every minimum 0.
      var editor = Room((North(1), EnOpeningKind.Window, Sides(0.45f, 0.5f)));
      var options = CnfValidMapOpt.Default with { MinWindowGlass = 0, MinWalkWidth = 0, MinWalkHeight = 0, MinCrawlSize = 0 };

      // Act/Assert: No issue.
      IssueAssert.Clean(new MapValidator(editor.Map, options).Validate());
    }

    [Theory]
    [InlineData(0f, 1.7f, true)]
    [InlineData(0.6f, 0f, false)]
    public void OneMinimumAtZero_LeavesTheOther(float minWidth, float minHeight, bool error)
    {
      // Arrange: A doorway wide enough but too low.
      var editor = Room((NorthDoor(1), EnOpeningKind.Doorway, new LilInset(0.1f, 0.125f, 0.1f, 0.4f)));
      var options = CnfValidMapOpt.Default with { MinWalkWidth = minWidth, MinWalkHeight = minHeight };

      // Act: Validate it.
      var result = new MapValidator(editor.Map, options).Validate();

      // Assert: Only the height can fail it.
      Assert.True(TooSmall(result).Length == (error ? 1 : 0), $"At least {minWidth} × {minHeight} m: {result.Summary()}");
    }

    [Fact]
    public void HigherWalkWidth_MakesAnOrdinaryDoorErr()
    {
      // Arrange: OneRoom as is (its doorway is 1 m clear), validated with a 1.1 m minimum width.
      var map = OneRoom.Create();
      var options = CnfValidMapOpt.Default with { MinWalkWidth = 1.1f };

      // Act/Assert: The doorway errs.
      IssueAssert.SingleIssue(new MapValidator(map, options).Validate(), EnIssueCode.MapOpeningTooSmall,
        LilIssueSubject.Opening(1), LilIssueSubject.Faces(1, OneRoom.DoorRect));
    }

    #endregion
  }
}
