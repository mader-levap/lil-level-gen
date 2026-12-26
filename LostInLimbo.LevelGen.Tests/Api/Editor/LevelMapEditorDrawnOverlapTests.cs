using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Drawn;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of drawn overlap in <see cref="LevelMapEditor"/>: entities share slots and are tested by their drawn boxes,
/// reservations conflict by slot, and a mounted entity rests on enough of its mount
/// (<see cref="EnIssueCode.MapEntityMountContactLow"/>). Room and types: <see cref="TestMaps.Drawn"/>.
/// </summary>
public sealed class LevelMapEditorDrawnOverlapTests
{
  #region Helpers

  /// <summary>The codes of a list of issues, in order.</summary>
  private static EnIssueCode[] Codes(IReadOnlyList<LilIssue> issues) => issues.Select(issue => issue.Code).ToArray();

  /// <summary>Assert exactly one issue, of a code, whose subjects end with the given ones.</summary>
  private static void AssertSingle(IReadOnlyList<LilIssue> issues, EnIssueCode code, params LilIssueSubject[] lastSubjects)
  {
    Assert.True(issues.Count == 1, $"Expected one {code}, got: {string.Join(" | ", issues.Select(issue => $"{issue.Code}: {issue.Message}"))}.");
    var issue = issues[0];
    Assert.True(issue.Code == code, $"Expected {code}, got {issue.Code}: {issue.Message}.");
    var tail = issue.Subjects.Skip(issue.Subjects.Count - lastSubjects.Length).ToArray();
    Assert.True(tail.SequenceEqual(lastSubjects),
      $"Subjects {string.Join(", ", issue.Subjects)}; expected them to end with {string.Join(", ", lastSubjects)}.");
  }

  /// <summary>Assert that a spec has no conflicts.</summary>
  private static void AssertFree(IReadOnlyList<LilIssue> issues, string what) =>
    Assert.True(issues.Count == 0, $"{what}: expected no conflicts, got: {string.Join(" | ", issues.Select(issue => $"{issue.Code}: {issue.Message}"))}.");

  /// <summary>Add a spec to the map directly (no checks), as a later live entity; returns its id. Only a new editor knows it.</summary>
  private static int AddUnchecked(LevelMapEditor editor, LilEntitySpec spec)
  {
    var id = editor.Map.Entities.Count + 1;
    editor.Map.Entities.Add(new LilEntity
    {
      Id = id, Kind = spec.Kind, Type = spec.Type, SpaceId = spec.SpaceId, Position = spec.Position, Anchor = spec.Anchor,
      Mount = spec.Mount, Rotation = spec.Rotation, Support = spec.Support,
    });
    return id;
  }

  /// <summary>The south face of a cell (the face on plane Y = 0 for row y = 0).</summary>
  private static LilIssueSubject SouthFace(int x, int z) => LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(x, 0, z), EnDimension.Y));

  #endregion

  #region Sharing

  /// <summary>Entities other than reservations share slots and overlap only when their drawn boxes do.</summary>
  public sealed class SharingTests
  {
    [Fact]
    public void TwoPictures_SideBySideOnOneFace_AreAllowed()
    {
      // Arrange: A picture on the left of the south face of (0, 0, 1).
      var editor = CreateEditor();
      editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));

      // Act: A second one beside it, on the same face.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 0.8f, 1.5f, 0));

      // Assert: Their boxes don't overlap, so both may hang there.
      AssertFree(issues, "Second picture");
    }

    [Fact]
    public void TwoPictures_Overlapping_AreRefused()
    {
      // Arrange: A picture on the south face of (0, 0, 1).
      var editor = CreateEditor();
      var first = editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));

      // Act: A second one 0.13 m to the right, overlapping it by 0.17 m.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 0.6f, 1.5f, 0));

      // Assert: One overlap with the first, at the cell of the overlap's center.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(first), LilIssueSubject.Cell(Space, new LilPoint(0, 0, 1)));
    }

    [Theory]
    [InlineData(0.0005f, true)]
    [InlineData(0.003f, false)]
    [InlineData(0.009f, false)]
    public void TwoPictures_OverlappingSlightly_AreRefusedUnlessByFloatNoise(float overlap, bool allowed)
    {
      // Arrange: A picture on the south face of (0, 0, 1).
      var editor = CreateEditor();
      var first = editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));

      // Act: A second one to its right, over its edge by the given distance.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 0.47f + 2 * PictureHalfWidth - overlap, 1.5f, 0));

      // Assert: Only float noise counts as touching.
      if (allowed) AssertFree(issues, $"Overlap {overlap}");
      else AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(first), LilIssueSubject.Cell(Space, new LilPoint(0, 0, 1)));
    }

    [Theory]
    [InlineData(0.0005f, true)]
    [InlineData(0.003f, false)]
    [InlineData(0.009f, false)]
    public void Picture_SlightlyOverAWindowsEdge_IsRefusedUnlessByFloatNoise(float reach, bool allowed)
    {
      // Arrange: The window at (2, 0, 1) starts at x = 2.
      var editor = CreateEditor();

      // Act: A picture on the wall of column 1 that reaches past x = 2.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 2f - PictureHalfWidth + reach, 1.5f, 1));

      // Assert: It covers the window's edge, unless only by float noise.
      if (allowed) AssertFree(issues, $"Reach {reach}");
      else Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityBlocksOpening]), $"Reach {reach}: {string.Join(", ", Codes(issues))}.");
    }

    [Theory]
    [InlineData(0.01f, true)]
    [InlineData(0.02f, false)]
    public void RugUnderALamp_IsAllowedUpToTheFlatThickness(float thickness, bool allowed)
    {
      // Arrange: A lamp in cell (1, 1, 0), and a rug type of a thickness.
      var editor = CreateEditor();
      var lamp = editor.AddEntity(OnFloor(Lamp, 1.5f, 1.5f));
      var rug = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.rug", BoxMin = new Vector3(-0.3f, -0.3f, 0f), BoxMax = new Vector3(0.3f, 0.3f, thickness), Occupancy = EnOccupancy.Surface,
      });

      // Act: Ask about the rug under the lamp.
      var issues = editor.FindEntityConflicts(OnFloor(rug, 1.5f, 1.5f));

      // Assert: A thicker one is a solid thing the lamp would stand in.
      if (allowed) AssertFree(issues, $"Rug of {thickness} m");
      else AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(lamp), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(100f)]
    [InlineData(4000f)]
    [InlineData(-8000f)]
    [InlineData(8191f)]
    public void FlatPlane_OfARug_IsFoundAtAnyHeight(float floor)
    {
      // Arrange: A 0.01 m and a 0.02 m rug drawn on a 0.2 m slab; far out, float rounding changes their drawn thickness.
      var type = new LilEntityType { Occupancy = EnOccupancy.Surface };
      var rug = new LilEntity { Kind = EnEntityKind.Prop, Mount = EnMount.Floor };
      var min = new Vector3(0f, 0f, floor + 0.1f);

      // Act: Look for the plane each one lies flat on.
      var thin = DrawnOverlapRules.FlatPlane(rug, type, min, new Vector3(1f, 1f, floor + 0.01f + 0.1f));
      var thick = DrawnOverlapRules.FlatPlane(rug, type, min, new Vector3(1f, 1f, floor + 0.02f + 0.1f));

      // Assert: The thin one is flat on its lower side; the thick one isn't flat.
      Assert.True(thin is { Axis: EnDimension.Z } plane && plane.Level == min.Z, $"The 0.01 m rug at {floor}: {thin}.");
      Assert.True(thick is null, $"The 0.02 m rug at {floor}: {thick}.");
    }

    [Fact]
    public void ChairAndLamp_InOneCell_AreAllowedApart_RefusedOverlapping()
    {
      // Arrange: A chair in the west half of cell (1, 1, 0).
      var editor = CreateEditor();
      var chair = editor.AddEntity(OnFloor(Chair, 1.3f, 1.5f));

      // Act: A lamp in the east half, then one overlapping the chair.
      var apart = editor.FindEntityConflicts(OnFloor(Lamp, 1.75f, 1.5f));
      var overlapping = editor.FindEntityConflicts(OnFloor(Lamp, 1.5f, 1.5f));

      // Assert: Both hold the cell's volume; only the boxes decide.
      AssertFree(apart, "Lamp beside the chair");
      AssertSingle(overlapping, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(chair), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void LampOnACarpet_IsAllowed_EitherOrder()
    {
      // Arrange: A carpet in one room, a lamp in another, both in cell (1, 1, 0).
      var carpetFirst = CreateEditor();
      carpetFirst.AddEntity(OnFloor(Carpet, 1.5f, 1.5f));
      var lampFirst = CreateEditor();
      lampFirst.AddEntity(OnFloor(Lamp, 1.5f, 1.5f));

      // Act: The other one on top of each.
      var lamp = carpetFirst.FindEntityConflicts(OnFloor(Lamp, 1.5f, 1.5f));
      var carpet = lampFirst.FindEntityConflicts(OnFloor(Carpet, 1.5f, 1.5f));

      // Assert: A flat item under a body on the same mount plane.
      AssertFree(lamp, "Lamp on the carpet");
      AssertFree(carpet, "Carpet under the lamp");
    }

    [Fact]
    public void LampOnACarpet_LiftedByAThickerFloorBeside_IsStillAllowed()
    {
      // Arrange: A 0.6 m slab under cell (2, 1, 0); a carpet at x 1.75..2.15 over cells 1 and 2, drawn on the thicker
      // floor's surface (0.3 m up), 0.2 m above the floor the lamp stands on.
      var editor = CreateEditor();
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab.thick", Kind = EnBoundaryKind.Slab,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.6f });
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 0, 2, 1, 1, 1), new LilFace(thick, 0, 0, 0));
      editor.AddEntity(Grid(Carpet, new Vector3(1.95f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));

      // Act: A lamp in cell (1, 1, 0) under the carpet's west part.
      var issues = editor.FindEntityConflicts(OnFloor(Lamp, 1.85f, 1.5f));

      // Assert: A flat item under a body on the same mount plane never overlaps it.
      AssertFree(issues, "Lamp on the lifted carpet");
    }

    [Fact]
    public void TwoCarpets_SideBySide_AreAllowed_Overlapping_AreRefused()
    {
      // Arrange: A flat 0.4 m carpet in cell (1, 1, 0).
      var editor = CreateEditor();
      var first = editor.AddEntity(OnFloor(Carpet, 1.25f, 1.5f));

      // Act: One beside it, and one overlapping it by 0.2 m.
      var beside = editor.FindEntityConflicts(OnFloor(Carpet, 1.75f, 1.5f));
      var overlapping = editor.FindEntityConflicts(OnFloor(Carpet, 1.45f, 1.5f));

      // Assert: Flat carpets on one plane are tested in the plane, so the overlap is found though they only "touch" in 3D.
      AssertFree(beside, "Carpet beside");
      AssertSingle(overlapping, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(first), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    /// <summary>Mounts whose surface changes thickness, with the other thickness (the slabs are 0.2 m, the south wall 0.15 m).</summary>
    public static TheoryData<EnMount, float, bool> ThicknessSteps
    {
      get
      {
        var data = new TheoryData<EnMount, float, bool>();
        foreach (var mount in new[] { EnMount.Floor, EnMount.Ceiling, EnMount.YMinus })
          foreach (var thickness in new[] { 0.21f, 0.25f, 0.6f })
          {
            data.Add(mount, thickness, false);
            data.Add(mount, thickness, true);
          }
        return data;
      }
    }

    /// <summary>
    /// The room with another thickness on one face of a mount's plane: column x = 2, row 1 of a slab, or column x = 1,
    /// layer 1 of the south wall.
    /// </summary>
    private static LevelMapEditor CreateSteppedEditor(EnMount mount, float thickness)
    {
      var editor = CreateEditor();
      var other = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "other", Kind = EnBoundaryKind.Slab, Thickness = thickness,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      });
      var rect = mount switch
      {
        EnMount.Floor => new LilFaceRect(EnDimension.Z, 0, 2, 1, 1, 1),
        EnMount.Ceiling => new LilFaceRect(EnDimension.Z, 3, 2, 1, 1, 1),
        _ => new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1),
      };
      editor.FillFaces(Space, rect, new LilFace(other, 0, 0, 0));
      return editor;
    }

    /// <summary>
    /// A flat 0.4 m carpet on a slab, or a flat 0.3 m picture on the south wall, at an offset along X from the thickness step
    /// (<see cref="CreateSteppedEditor"/>), anchored on its near side.
    /// </summary>
    private static LilEntitySpec NearStep(EnMount mount, float offset) => mount switch
    {
      EnMount.Floor => Grid(Carpet, new Vector3(2f + offset, 1.5f, 0f), new LilPoint(1, 1, 0), mount),
      EnMount.Ceiling => Grid(Carpet, new Vector3(2f + offset, 1.5f, 3f), new LilPoint(1, 1, 2), mount),
      _ => OnSouthWall(FlatPicture, 1f + offset, 1.5f, 0),
    };

    [Theory]
    [MemberData(nameof(ThicknessSteps))]
    public void FlatItems_OverlappingAcrossAThicknessStep_AreRefused(EnMount mount, float thickness, bool acrossFirst)
    {
      // Arrange: One item reaches 0.1 m or more over the step, so it is drawn on the thicker surface; the other lies before the step.
      var editor = CreateSteppedEditor(mount, thickness);
      var (across, before) = (NearStep(mount, -0.05f), NearStep(mount, -0.25f));
      var first = editor.AddEntity(acrossFirst ? across : before);

      // Act: The other one, 0.2 m beside the first.
      var issues = editor.FindEntityConflicts(acrossFirst ? before : across);

      // Assert: They lie on one plane of the grid, so they overlap although they are drawn at different heights.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(first), LilIssueSubject.Cell(Space, across.Anchor));
    }

    [Theory]
    [MemberData(nameof(ThicknessSteps))]
    public void FlatItems_SideBySideAcrossAThicknessStep_AreAllowed(EnMount mount, float thickness, bool acrossFirst)
    {
      // Arrange: As above, but the items are further apart than their width.
      var editor = CreateSteppedEditor(mount, thickness);
      var (across, before) = (NearStep(mount, -0.05f), NearStep(mount, mount == EnMount.YMinus ? -0.4f : -0.5f));
      editor.AddEntity(acrossFirst ? across : before);

      // Act/Assert: No overlap.
      AssertFree(editor.FindEntityConflicts(acrossFirst ? before : across), "Flat items side by side");
    }

    [Fact]
    public void FlatItem_WithItsBoxAboveItsPivot_OverACarpet_IsRefused()
    {
      // Arrange: A carpet, and a stain type drawn 5 mm above the floor.
      var editor = CreateEditor();
      var carpet = editor.AddEntity(OnFloor(Carpet, 1.5f, 1.5f));
      var stain = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.stain", BoxMin = new Vector3(-0.1f, -0.1f, 0.005f), BoxMax = new Vector3(0.1f, 0.1f, 0.005f), Occupancy = EnOccupancy.Surface,
      });

      // Act: Ask about the stain on the carpet.
      var issues = editor.FindEntityConflicts(OnFloor(stain, 1.5f, 1.5f));

      // Assert: A second flat item on the floor, whatever its height.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(carpet), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    [Theory]
    [InlineData(0.2f, 0f, false)]
    [InlineData(0f, 0.3f, false)]
    [InlineData(0.4f, 0f, true)]
    [InlineData(0f, 0.45f, true)]
    public void FlatPictures_OnOneWallAlongY_OverlapOnlyWhenTheirRectanglesDo(float along, float up, bool allowed)
    {
      // Arrange: A wall on plane X = 2 with a flat picture (0.3 × 0.4 m) on its east side.
      var editor = CreateEditor();
      AddInnerWall(editor, EnDimension.X, 2, 0.15f);
      var spec = OnXWall(FlatPicture, 2, onEastSide: true);
      var first = editor.AddEntity(spec);

      // Act: Another one moved along the wall or up it, inside the same cell or into the next one.
      var position = spec.Position + new Vector3(0f, along, up);
      var issues = editor.FindEntityConflicts(spec with
      {
        Position = position, Anchor = new LilPoint(spec.Anchor.X, (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z)),
      });

      // Assert: Refused while the rectangles overlap on both axes of the wall.
      if (allowed) AssertFree(issues, $"Moved by ({along}, {up})");
      else Assert.True(issues.Count == 1 && issues[0].Code == EnIssueCode.MapEntityOverlap && issues[0].Subjects.Contains(LilIssueSubject.Entity(first)),
        $"Moved by ({along}, {up}): {string.Join(" | ", issues.Select(issue => issue.Message))}");
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public void FlatPictures_BackToBack_OrOnNeighboringWalls_AreAllowed(int plane, bool onEastSide)
    {
      // Arrange: Walls on planes X = 1 and X = 2; a flat picture on the east side of the second.
      var editor = CreateEditor();
      AddInnerWall(editor, EnDimension.X, 1, 0.15f);
      AddInnerWall(editor, EnDimension.X, 2, 0.15f);
      editor.AddEntity(OnXWall(FlatPicture, 2, onEastSide: true));

      // Act: One at the same height on that wall's other side, or on the same side of the wall beside it.
      var issues = editor.FindEntityConflicts(OnXWall(FlatPicture, plane, onEastSide));

      // Assert: Different surfaces.
      AssertFree(issues, $"Flat picture on plane {plane}");
    }

    [Fact]
    public void Pictures_BehindAWardrobe_NearTheWall_AreRefused()
    {
      // Arrange: A wardrobe 0.005 m off the south wall's surface in column x = 1 (within the contact distance).
      var editor = CreateEditor();
      var wardrobe = editor.AddEntity(Grid(Wardrobe, new Vector3(1.5f, 0.08f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));

      // Act: A picture and a flat picture on the wall behind it.
      var picture = editor.FindEntityConflicts(OnSouthWall(Picture, 1.5f, 1.5f, 1));
      var flat = editor.FindEntityConflicts(OnSouthWall(FlatPicture, 1.5f, 1.5f, 1));

      // Assert: The wardrobe counts up to the wall, so nothing hangs behind it.
      AssertSingle(picture, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobe), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
      AssertSingle(flat, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobe), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
    }

    [Theory]
    [InlineData(EnMount.YMinus)]
    [InlineData(EnMount.YPlus)]
    public void Picture_BehindAWardrobeKeptOffByADeepFrame_IsRefused(EnMount wall)
    {
      // Arrange: A window in column 2 of the south or the north wall, with a 0.3 m frame; a wardrobe over columns 1 and 2
      // is drawn against it, 0.3 m off the wall's surface. Only a map made by
      // hand has it: the editor refuses it for covering the window.
      var editor = CreateEditor();
      var north = wall == EnMount.YPlus;
      if (north)
        editor.AddOpening(new LilOpeningSpec
        {
          SpaceId = Space, Rect = new LilFaceRect(EnDimension.Y, 3, 2, 1, 1, 1), Kind = EnOpeningKind.Window, FrameProtrusion = 0.3f,
        });
      else editor.Map.Openings[0].FrameProtrusion = 0.3f;
      var (row, turn) = north ? (2, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI)) : (0, Quaternion.Identity);
      var wardrobe = AddUnchecked(editor, Grid(Wardrobe, new Vector3(1.9f, north ? 2.65f : 0.35f, 0f), new LilPoint(1, row, 0), EnMount.Floor, turn));
      editor = new LevelMapEditor(editor.Map, 1);

      // Act: A picture on the plain wall of column 1, behind the wardrobe.
      var issues = editor.FindEntityConflicts(Grid(Picture, new Vector3(1.6f, north ? 3f : 0f, 1.5f), new LilPoint(1, row, 1), wall, turn));

      // Assert: The wardrobe still counts up to the wall itself, not only to the frame.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobe), LilIssueSubject.Cell(Space, new LilPoint(1, row, 1)));
    }

    [Fact]
    public void FlatPicture_BehindAWallCabinet_IsAllowed_ADeepOneIsRefused()
    {
      // Arrange: A wall cabinet on the south face of (1, 0, 1).
      var editor = CreateEditor();
      var cabinet = editor.AddEntity(OnSouthWall(WallCabinet, 1.5f, 1.5f, 1));

      // Act: A flat picture and a 0.02 m deep one behind it.
      var flat = editor.FindEntityConflicts(OnSouthWall(FlatPicture, 1.5f, 1.5f, 1));
      var deep = editor.FindEntityConflicts(OnSouthWall(Picture, 1.5f, 1.5f, 1));

      // Assert: Flat under a body on the same mount plane; the deep one is inside the cabinet.
      AssertFree(flat, "Flat picture behind the cabinet");
      AssertSingle(deep, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(cabinet), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
    }

    [Fact]
    public void WardrobeAndBookcase_InTheThickWallCorner_AreRefused_EitherOrder()
    {
      // Arrange: A 1 m wardrobe in corner cell (0, 0, 0), pushed 0.3 m by the 0.6 m west wall into column x = 1; a
      // bookcase in cell (1, 0, 0) at x 1.1..1.9. One room each order.
      var wardrobe = Grid(Wardrobe, new Vector3(0.5f, 0f, 0f), new LilPoint(0, 0, 0), EnMount.Floor);
      var bookcase = Grid(LowBookcase, new Vector3(1.5f, 0f, 0f), new LilPoint(1, 0, 0), EnMount.Floor);
      var wardrobeFirst = CreateEditor();
      var wardrobeId = wardrobeFirst.AddEntity(wardrobe);
      var bookcaseFirst = CreateEditor();
      var bookcaseId = bookcaseFirst.AddEntity(bookcase);

      // Act: The other one.
      var bookcaseAfter = wardrobeFirst.FindEntityConflicts(bookcase);
      var wardrobeAfter = bookcaseFirst.FindEntityConflicts(wardrobe);

      // Assert: As drawn they share x 1.1..1.3, in cell (1, 0, 0).
      var cell = LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0));
      AssertSingle(bookcaseAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobeId), cell);
      AssertSingle(wardrobeAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(bookcaseId), cell);
    }

    [Fact]
    public void Reservation_KeepsACarpetOut()
    {
      // Arrange: A reservation filling cell (2, 1, 0), its floor surface included.
      var editor = CreateEditor();
      var reserve = editor.AddEntity(Grid(CellReserve, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0)) with { Kind = EnEntityKind.Reserve });

      // Act: A carpet in that cell.
      var issues = editor.FindEntityConflicts(OnFloor(Carpet, 2.5f, 1.5f));

      // Assert: Reservations still conflict with every other entity by slot.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(reserve), LilIssueSubject.Cell(Space, new LilPoint(2, 1, 0)));
    }

    /// <summary>Every axis with thin walls (a half thinner than the contact distance) and a thicker one.</summary>
    public static TheoryData<EnDimension, float> InnerWalls
    {
      get
      {
        var walls = new TheoryData<EnDimension, float>();
        foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
          foreach (var thickness in new[] { 0.05f, 0.15f, 0.19f, 0.25f }) walls.Add(axis, thickness);
        return walls;
      }
    }

    [Theory]
    [MemberData(nameof(InnerWalls))]
    public void TwoBodies_OnOppositeSidesOfAWall_AreAllowed(EnDimension axis, float thickness)
    {
      // Arrange: A wall, and a body against one side; one room each order.
      var (belowFirst, below, above) = CreateBoxesAcrossWall(axis, thickness);
      belowFirst.AddEntity(below);
      var (aboveFirst, _, _) = CreateBoxesAcrossWall(axis, thickness);
      aboveFirst.AddEntity(above);

      // Act: The other body against the other side.
      var aboveAfter = belowFirst.FindEntityConflicts(above);
      var belowAfter = aboveFirst.FindEntityConflicts(below);

      // Assert: The wall is between them, however thin.
      AssertFree(aboveAfter, $"Second body above a {thickness} m wall across {axis}");
      AssertFree(belowAfter, $"Second body below a {thickness} m wall across {axis}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Picture_BehindAThinWall_IsAllowed(bool pictureEast)
    {
      // Arrange: A body against one side of a 0.05 m wall on X = 2.
      var (editor, west, east) = CreateBoxesAcrossWall(EnDimension.X, 0.05f);
      editor.AddEntity(pictureEast ? west : east);

      // Act: A picture on the wall's other side, right behind it.
      var issues = editor.FindEntityConflicts(OnXWall(Picture, 2, pictureEast));

      // Assert: A body near a wall reaches at most to the wall's plane.
      AssertFree(issues, "Picture behind the wall");
    }

    [Theory]
    [InlineData(0.05f, false)]
    [InlineData(0.05f, true)]
    [InlineData(0.15f, false)]
    [InlineData(0.15f, true)]
    public void FlatPicture_BehindABody_AtAThinWall_IsRefused(float thickness, bool onEastSide)
    {
      // Arrange: A body against one side of a wall on X = 2.
      var (editor, west, east) = CreateBoxesAcrossWall(EnDimension.X, thickness);
      var body = editor.AddEntity(onEastSide ? east : west);

      // Act: A flat picture on the same side, behind the body.
      var issues = editor.FindEntityConflicts(OnXWall(FlatPicture, 2, onEastSide));

      // Assert: The body still counts into the wall, so nothing hides behind it.
      Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityOverlap]), $"Got: {string.Join(", ", Codes(issues))}.");
      Assert.Contains(LilIssueSubject.Entity(body), issues[0].Subjects);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Picture_InsideABodyClippingIntoAThickWall_IsRefused(bool thickEast)
    {
      // Arrange: A body drawn 0.2 m into the thick lower part of a wall, deeper than the contact distance.
      var (editor, spec, picture) = CreateClippedColumn(thickEast);
      var body = editor.AddEntity(spec);

      // Act: A picture on the wall's thin upper part, reaching into the body.
      var issues = editor.FindEntityConflicts(picture);

      // Assert: Tested against the whole drawn body, not only its part near the thick wall's surface.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(body), LilIssueSubject.Cell(Space, new LilPoint(0, 1, 1)));
    }

    [Fact]
    public void RemovingOnePicture_FreesItsPlace_KeepsTheOther()
    {
      // Arrange: Two pictures side by side; the first is removed.
      var editor = CreateEditor();
      var first = editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));
      var second = editor.AddEntity(OnSouthWall(Picture, 0.8f, 1.5f, 0));
      editor.RemoveEntity(first);

      // Act: A picture where the first hung, and one over the second.
      var free = editor.FindEntityConflicts(OnSouthWall(Picture, 0.47f, 1.5f, 0));
      var over = editor.FindEntityConflicts(OnSouthWall(Picture, 0.75f, 1.5f, 0));

      // Assert: The second picture still holds its place.
      AssertFree(free, "Where the removed picture hung");
      AssertSingle(over, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(second), LilIssueSubject.Cell(Space, new LilPoint(0, 0, 1)));
    }
  }

  #endregion

  #region Lookup

  /// <summary>Overlaps past an entity's own cells are found.</summary>
  public sealed class LookupTests
  {
    [Fact]
    public void BigTable_DrawnIntoTheNextColumn_MeetsAChairThere_EitherOrder()
    {
      // Arrange: A 1.9 × 2.5 m table in columns 0..1, pushed 0.25 m by the west wall to x 0.3..2.2; a chair in column 2
      // at x 2.0..2.4. One room each order.
      var table = Grid(BigTable, new Vector3(1f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor);
      var chair = OnFloor(Chair, 2.2f, 1.5f);
      var tableFirst = CreateEditor();
      var tableId = tableFirst.AddEntity(table);
      var chairFirst = CreateEditor();
      var chairId = chairFirst.AddEntity(chair);

      // Act: Ask about the other one in each room.
      var chairAfter = tableFirst.FindEntityConflicts(chair);
      var tableAfter = chairFirst.FindEntityConflicts(table);

      // Assert: Found from either side, in column 2.
      var cell = LilIssueSubject.Cell(Space, new LilPoint(2, 1, 0));
      AssertSingle(chairAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(tableId), cell);
      AssertSingle(tableAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(chairId), cell);
    }

    [Fact]
    public void BookOverhangingATableEdge_MeetsALampBeside_EitherOrder()
    {
      // Arrange: A table at x 1.2..2.0 with a book overhanging its east edge (x 1.795..2.045); a lamp at x 2.0..2.3,
      // touching the table. One room each order.
      var bookFirst = CreateEditor();
      var table = bookFirst.AddEntity(OnFloor(Table, 1.6f, 1.5f));
      var bookSpec = On(table, Book, new Vector3(1.92f, 1.5f, TableTop), new LilPoint(1, 1, 0));
      var book = bookFirst.AddEntity(bookSpec);
      var lampFirst = CreateEditor();
      lampFirst.AddEntity(OnFloor(Table, 1.6f, 1.5f));
      var lamp = lampFirst.AddEntity(OnFloor(Lamp, 2.15f, 1.5f));

      // Act: Ask about the lamp beside the book, and about the book beside the lamp.
      var lampAfter = bookFirst.FindEntityConflicts(OnFloor(Lamp, 2.15f, 1.5f));
      var bookAfter = lampFirst.FindEntityConflicts(bookSpec);

      // Assert: Only the book overlaps the lamp; the table only touches it.
      var cell = LilIssueSubject.Cell(Space, new LilPoint(2, 1, 0));
      AssertSingle(lampAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(book), cell);
      AssertSingle(bookAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(lamp), cell);
    }

    [Fact]
    public void CarriedItemInsideItsRootsCells_IsFoundThroughTheRoot()
    {
      // Arrange: A table in cell (1, 1, 0) and a book on it (z 0.85..0.9 as drawn); the book holds no slot, since all
      // its cells are the table's.
      var editor = CreateEditor();
      var table = editor.AddEntity(OnFloor(Table, 1.5f, 1.5f));
      var book = editor.AddEntity(On(table, Book, new Vector3(1.6f, 1.5f, TableTop), new LilPoint(1, 1, 0)));

      // Act: A second book floating just above the table, into the first.
      var issues = editor.FindEntityConflicts(Grid(Book, new Vector3(1.6f, 1.5f, 0.87f), new LilPoint(1, 1, 0)));

      // Assert: Found among the entities on the table, the candidate holding the cell.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(book), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void TurnedTable_IsTestedByItsTurnedBox_NotItsGridBox()
    {
      // Arrange: A 1.6 × 0.8 m table turned 30° in cell (1, 1, 0); its axis-aligned box spans x 0.61..2.39, y 0.75..2.25.
      var editor = CreateEditor();
      var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 6);
      var table = editor.AddEntity(Grid(LongTable, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor, turned));

      // Act: A chair in the empty north-west corner of that box, and one under the table's middle.
      var corner = editor.FindEntityConflicts(OnFloor(Chair, 0.8f, 2.05f));
      var middle = editor.FindEntityConflicts(OnFloor(Chair, 1.5f, 1.5f));

      // Assert: Only the second meets the table.
      AssertFree(corner, "Chair in the corner of the turned table's grid box");
      AssertSingle(middle, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(table), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }
  }

  #endregion

  #region Reservations

  /// <summary>
  /// Reservations conflict by slot, are never fitted, and keep their boxes clear of drawn spills: a drawn box may reach
  /// into a reserved cell only as far as the reservation's inset.
  /// </summary>
  public sealed class ReservationTests
  {
    /// <summary>A 1 × 0.6 × 2 m wardrobe in cell (0, 1, 0), drawn 0.3 m off the thick west wall into cell (1, 1, 0).</summary>
    private static LilEntitySpec WardrobeByTheWestWall() => OnFloor(Wardrobe, 0.5f, 1.2f);

    /// <summary>A reservation filling cell (1, 1, 0) up to 1 m.</summary>
    private static LilEntitySpec CellReservation() => Grid(CellReserve, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0))
      with { Kind = EnEntityKind.Reserve };

    /// <summary>Validate a map with every check on.</summary>
    private static LilResult Validate(LilMap map) => new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

    /// <summary>The issues of the drawn-box codes in a result.</summary>
    private static List<LilIssue> DrawnIssues(LilResult result) =>
      result.Issues.Where(issue => issue.Code is EnIssueCode.MapEntityOverlap or EnIssueCode.MapEntityHitsFeature).ToList();

    /// <summary>The issues as text, for assertion messages.</summary>
    private static string Describe(IEnumerable<LilIssue> issues) => string.Join(" | ", issues.Select(issue => $"{issue.Code}: {issue.Message}"));

    /// <summary>Add a door clearance type: a two-cell column inset 0.15 m on every side (1.7 m high), as the placeholder makes them.</summary>
    private static ushort AddClearanceType(LevelMapEditor editor) => editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.reserve.clearance.door", BoxMin = new Vector3(-0.35f, -0.35f, 0.15f), BoxMax = new Vector3(0.35f, 0.35f, 1.85f),
      Occupancy = EnOccupancy.Body,
    });

    /// <summary>The door clearance in cell (1, 0, 0), in front of the doorway (x 1.15..1.85, y 0.15..0.85).</summary>
    private static LilEntitySpec Clearance(ushort type) => Grid(type, new Vector3(1.5f, 0.5f, 0f), new LilPoint(1, 0, 0)) with { Kind = EnEntityKind.Reserve };

    /// <summary>A doorway in the south wall at cell (1, 0, 0), 2 m high; returns its id.</summary>
    private static int AddDoor(LevelMapEditor editor) => editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = Space, Rect = new LilFaceRect(EnDimension.Y, 0, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both,
    });

    /// <summary>The room with the doorway and its clearance beside the south-west corner. Returns the doorway's and the clearance's ids.</summary>
    private static (int Door, int Clearance) AddDoorWithClearance(LevelMapEditor editor)
    {
      var door = AddDoor(editor);
      return (door, editor.AddEntity(Clearance(AddClearanceType(editor))));
    }

    #region Spills

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WardrobeDrawnIntoAReservedCell_IsRefused_EitherOrder(bool wardrobeFirst)
    {
      // Arrange: The wardrobe's drawn box reaches x 1.0..1.3 of the cell-filling reservation; they share no slot.
      var editor = CreateEditor();
      var firstId = editor.AddEntity(wardrobeFirst ? WardrobeByTheWestWall() : CellReservation());

      // Act: Ask about the other one.
      var issues = editor.FindEntityConflicts(wardrobeFirst ? CellReservation() : WardrobeByTheWestWall());

      // Assert: The spill may not enter the reservation's box, whichever comes first.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(firstId), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void WardrobeDrawnIntoAReservedCell_WouldHitAPropThere()
    {
      // Arrange: The wardrobe by the west wall.
      var editor = CreateEditor();
      var wardrobe = editor.AddEntity(WardrobeByTheWestWall());

      // Act: A crate where the reservation would be.
      var issues = editor.FindEntityConflicts(OnFloor(Crate, 1.5f, 1.5f));

      // Assert: The spill is real: a prop in that cell is refused by the drawn boxes.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobe), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void WardrobeInACorner_OffTheDoorsWall_SpillsHalfTheSideWall_IntoTheClearance_AndIsRefused()
    {
      // Arrange: The doorway and its clearance beside the south-west corner; a 1 m wardrobe in corner cell (0, 0, 0),
      // 0.2 m off the south (doorway) wall, so 0.125 m from its surface: more than the contact distance.
      var editor = CreateEditor();
      var (_, clearance) = AddDoorWithClearance(editor);
      var spec = OnFloor(Wardrobe, 0.5f, 0.2f);
      var probe = CreateEditor();
      var probeId = probe.AddEntity(spec);
      var wardrobe = probe.Map.Entities[probeId - 1];

      // Act: Ask about the wardrobe; take its drawn box from the probe room.
      var issues = editor.FindEntityConflicts(spec);
      var (min, max) = DrawnFit.DrawnBox(probe.Map, wardrobe, probe.Map.EntityTypes[Wardrobe], wardrobe);

      // Assert: Pushed off the 0.6 m west wall by exactly half its thickness, 0.15 m into the clearance's box: refused.
      Assert.True(MathF.Abs(min.X - ThickWallThickness / 2) < 1e-5f && MathF.Abs(max.X - (1f + ThickWallThickness / 2)) < 1e-5f,
        $"Drawn x {min.X}..{max.X}; expected a spill of half the west wall ({ThickWallThickness / 2} m).");
      Assert.True(MathF.Abs(min.Y - 0.2f) < 1e-5f, $"Drawn y from {min.Y}: not moved toward or off the doorway wall.");
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(clearance), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
    }

    [Fact]
    public void WardrobeInACorner_FlushWithTheDoorsWall_BlocksTheDoorway_AndHitsTheClearance()
    {
      // Arrange: The doorway and its clearance; the wardrobe in the corner cell, its back on the south (doorway) wall.
      var editor = CreateEditor();
      var (door, clearance) = AddDoorWithClearance(editor);

      // Act: Ask about the wardrobe.
      var issues = editor.FindEntityConflicts(OnFloor(Wardrobe, 0.5f, 0f));

      // Assert: Its spill stands in front of the doorway, and in the clearance's box.
      Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityBlocksOpening, EnIssueCode.MapEntityOverlap]), Describe(issues));
      Assert.True(issues[0].Subjects.Contains(LilIssueSubject.Opening(door)) && issues[0].Subjects[^1] == SouthFace(1, 0), Describe(issues));
      Assert.True(issues[1].Subjects.Contains(LilIssueSubject.Entity(clearance)), Describe(issues));
    }

    [Theory]
    [InlineData(0.15f, true)]
    [InlineData(0.3f, true)]
    [InlineData(0.5f, false)]
    public void SpillBesideAClearance_IsAllowedWithinItsInset(float wallThickness, bool allowed)
    {
      // Arrange: The west wall of the given thickness pushes a wardrobe in cell (0, 0, 0), 0.2 m off the doorway's wall,
      // by half of it into the clearance's cell: 0.075 m, 0.15 m (to the inset exactly) or 0.25 m.
      var editor = CreateEditor();
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = $"test.wall.{wallThickness}", Kind = EnBoundaryKind.Wall, Thickness = wallThickness,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      });
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 3), new LilFace(wall, 0, 0, 0));
      var (_, clearance) = AddDoorWithClearance(editor);

      // Act: Ask about the wardrobe.
      var issues = editor.FindEntityConflicts(OnFloor(Wardrobe, 0.5f, 0.2f));

      // Assert: The inset is the tolerance.
      if (allowed) AssertFree(issues, $"Spill of {wallThickness / 2} m");
      else AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(clearance), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
    }

    [Fact]
    public void CarpetInAClearanceCell_IsStillAllowed()
    {
      // Arrange: The door clearance (it claims only its cell's volume).
      var editor = CreateEditor();
      AddDoorWithClearance(editor);

      // Act: A carpet on the floor of its cell.
      var issues = editor.FindEntityConflicts(OnFloor(Carpet, 1.5f, 0.5f));

      // Assert: Inside its own cell the slot rule decides.
      AssertFree(issues, "Carpet in the clearance cell");
    }

    #endregion

    #region Corridor

    /// <summary>
    /// A corridor: columns 0..2 between walls of a thickness on planes X = 0 and X = 3, a doorway in the middle
    /// column's south face (layers 0–1) and a type for the door clearance in front of it. Returns that type; the
    /// clearance itself isn't added.
    /// </summary>
    private static ushort Corridor(LevelMapEditor editor, float sideWall)
    {
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "test.wall.side", Kind = EnBoundaryKind.Wall, Thickness = sideWall,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      });
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 3), new LilFace(wall, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 3, 0, 0, 3, 3), new LilFace(wall, 0, 0, 0));
      AddDoor(editor);
      return AddClearanceType(editor);
    }

    /// <summary>The corridor's wardrobe in an outer column (0 or 2), a distance off the doorway's wall.</summary>
    private static LilEntitySpec CorridorWardrobe(int column, float offWall = 0.2f) => OnFloor(Wardrobe, column + 0.5f, offWall);

    [Fact]
    public void Corridor_TwoWardrobes_ClearEachOther()
    {
      // Arrange: The corridor with 0.4 m side walls, without its clearance; the west wardrobe is drawn at x 0.2..1.2.
      var editor = CreateEditor();
      Corridor(editor, 0.4f);
      editor.AddEntity(CorridorWardrobe(0));

      // Act: The east one, drawn at x 1.8..2.8.
      var issues = editor.FindEntityConflicts(CorridorWardrobe(2));

      // Assert: 0.6 m between them: allowed.
      AssertFree(issues, "Second wardrobe");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Corridor_ClearanceFirst_EachWardrobeIsRefused(int column)
    {
      // Arrange: The corridor and its clearance.
      var editor = CreateEditor();
      var clearance = editor.AddEntity(Clearance(Corridor(editor, 0.4f)));

      // Act: A wardrobe pushed 0.2 m into the middle column: 0.05 m into the clearance's box.
      var issues = editor.FindEntityConflicts(CorridorWardrobe(column));

      // Assert: Refused against the clearance, on either side.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(clearance), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
    }

    [Fact]
    public void Corridor_ClearanceFirst_Validator_ReportsEachWardrobeAgainstTheClearance()
    {
      // Arrange: The corridor and its clearance, then both wardrobes added unchecked.
      var editor = CreateEditor();
      var clearance = editor.AddEntity(Clearance(Corridor(editor, 0.4f)));
      var west = AddUnchecked(editor, CorridorWardrobe(0));
      var east = AddUnchecked(editor, CorridorWardrobe(2));

      // Act: Validate, keeping the drawn-box issues.
      var drawn = DrawnIssues(Validate(editor.Map));

      // Assert: One overlap per wardrobe, at the wardrobe, against the clearance.
      var cell = LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0));
      Assert.True(drawn.Count == 2
        && drawn[0].Subjects.SequenceEqual([LilIssueSubject.Entity(west), LilIssueSubject.Entity(clearance), cell])
        && drawn[1].Subjects.SequenceEqual([LilIssueSubject.Entity(east), LilIssueSubject.Entity(clearance), cell]),
        $"Validator: {Describe(drawn)}");
    }

    [Fact]
    public void Corridor_WardrobesFirst_TheClearanceIsRefusedAgainstBoth_AndTheValidatorAgrees()
    {
      // Arrange: Both wardrobes, then the clearance.
      var editor = CreateEditor();
      var type = Corridor(editor, 0.4f);
      var west = editor.AddEntity(CorridorWardrobe(0));
      var east = editor.AddEntity(CorridorWardrobe(2));

      // Act: Ask the editor; then add the clearance unchecked and validate.
      var issues = editor.FindEntityConflicts(Clearance(type));
      var clearance = AddUnchecked(editor, Clearance(type));
      var drawn = DrawnIssues(Validate(editor.Map));

      // Assert: One overlap per wardrobe, in id order; the validator reports the same pairs once, at the clearance.
      var cell = LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0));
      Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityOverlap, EnIssueCode.MapEntityOverlap]), Describe(issues));
      Assert.True(issues[0].Subjects.SequenceEqual([LilIssueSubject.Entity(west), cell])
        && issues[1].Subjects.SequenceEqual([LilIssueSubject.Entity(east), cell]),
        Describe(issues));
      Assert.True(drawn.Count == 2
        && drawn[0].Subjects.SequenceEqual([LilIssueSubject.Entity(clearance), LilIssueSubject.Entity(west), cell])
        && drawn[1].Subjects.SequenceEqual([LilIssueSubject.Entity(clearance), LilIssueSubject.Entity(east), cell]),
        $"Validator: {Describe(drawn)}");
    }

    [Fact]
    public void Corridor_WardrobeFlushWithTheDoorsWall_BlocksTheDoorway()
    {
      // Arrange: The corridor without its clearance.
      var editor = CreateEditor();
      Corridor(editor, 0.4f);

      // Act: The west wardrobe with its back on the doorway's wall.
      var issues = editor.FindEntityConflicts(CorridorWardrobe(0, offWall: 0f));

      // Assert: Its spill stands in front of the doorway, as for the corner wardrobe flush with the doorway's wall.
      Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityBlocksOpening]), Describe(issues));
    }

    #endregion

    #region Carried, flat, lookup

    /// <summary>
    /// A table 0.85 m wide by the thick west wall in cell (0, 0, 0), drawn at x 0.3..1.15 (touching the clearance), with
    /// the clearance in place; returns the table's id and the spec of a book overhanging its east edge by 0.04 m, drawn
    /// to x 1.19 (0.04 m into the clearance's box).
    /// </summary>
    private static (int Table, LilEntitySpec Book) TableWithBook(LevelMapEditor editor)
    {
      var wide = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.table.wide", BoxMin = new Vector3(-0.425f, -0.4f, 0f), BoxMax = new Vector3(0.425f, 0.4f, TableTop), Occupancy = EnOccupancy.Body,
        Surfaces = [new LilEntitySurface(new Vector3(-0.425f, -0.4f, TableTop), new Vector3(0.425f, 0.4f, TableTop))],
      });
      var table = editor.AddEntity(OnFloor(wide, 0.425f, 0.6f));
      return (table, On(table, Book, new Vector3(0.765f, 0.6f, TableTop), new LilPoint(0, 0, 0)));
    }

    [Fact]
    public void CarriedItem_DrawnIntoAClearanceByItsRootsShift_IsRefused_ItsTableIsNot()
    {
      // Arrange: The doorway and its clearance; the wide table by the thick wall.
      var editor = CreateEditor();
      var (_, clearance) = AddDoorWithClearance(editor);
      var (_, book) = TableWithBook(editor);

      // Act: Ask about the book.
      var issues = editor.FindEntityConflicts(book);

      // Assert: The table only touches the clearance; the book, moved with it, reaches into it.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(clearance), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
    }

    [Fact]
    public void Clearance_AddedLast_FindsTheBookOnTheTable_AndTheValidatorAgrees()
    {
      // Arrange: The doorway, the wide table and its book; no clearance yet.
      var editor = CreateEditor();
      AddDoor(editor);
      var type = AddClearanceType(editor);
      var (_, bookSpec) = TableWithBook(editor);
      var book = editor.AddEntity(bookSpec);

      // Act: Ask the editor; then add the clearance unchecked and validate.
      var issues = editor.FindEntityConflicts(Clearance(type));
      var clearance = AddUnchecked(editor, Clearance(type));
      var drawn = DrawnIssues(Validate(editor.Map));

      // Assert: Found through the table, its root one cell away: one overlap with the book, not with the table.
      var cell = LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0));
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(book), cell);
      Assert.True(drawn.Count == 1 && drawn[0].Subjects.SequenceEqual([LilIssueSubject.Entity(clearance), LilIssueSubject.Entity(book), cell]),
        $"Validator: {Describe(drawn)}");
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.2f, true)]
    public void BareWallReservation_WardrobeSpillingAlongIt_IsRefusedWhenFlush(float offWall, bool allowed)
    {
      // Arrange: A flat reservation keeping the south face of (1, 0, 1) bare.
      var editor = CreateEditor();
      var bare = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.reserve.wall.bare", BoxMin = new Vector3(-0.5f, 0f, -0.5f), BoxMax = new Vector3(0.5f, 0f, 0.5f), Occupancy = EnOccupancy.Surface,
      });
      var reservation = editor.AddEntity(Grid(bare, new Vector3(1.5f, 0f, 1.5f), new LilPoint(1, 0, 1), EnMount.YMinus) with { Kind = EnEntityKind.Reserve });

      // Act: A wardrobe in the corner cell, pushed 0.3 m along that wall off the thick west wall.
      var issues = editor.FindEntityConflicts(OnFloor(Wardrobe, 0.5f, offWall));

      // Assert: Flush, it would cover the bare face; 0.2 m off, it is clear of it.
      if (allowed) AssertFree(issues, "Wardrobe 0.2 m off the bare wall");
      else AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(reservation), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
    }

    #endregion

    #region Slot rule

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WallReservation_OverAPicture_SharesNoSlot_AndIsAllowed_EitherOrder(bool pictureFirst)
    {
      // Arrange: A 0.7 m deep reservation hung on the south wall over cell (0, 0, 1), at least 0.15 m clear of the cell's
      // other faces (it claims only the volume), and a picture on that wall face (a surface 0.02 m deep): their boxes overlap.
      var editor = CreateEditor();
      var type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.reserve.wall", BoxMin = new Vector3(-0.35f, 0f, -0.35f), BoxMax = new Vector3(0.35f, 0.7f, 0.35f), Occupancy = EnOccupancy.Body,
      });
      var reservation = Grid(type, new Vector3(0.5f, 0f, 1.5f), new LilPoint(0, 0, 1), EnMount.YMinus) with { Kind = EnEntityKind.Reserve };
      var picture = OnSouthWall(Picture, 0.5f, 1.5f, 0);
      editor.AddEntity(pictureFirst ? picture : reservation);

      // Act: Ask about the other one, then add it and validate.
      var issues = editor.FindEntityConflicts(pictureFirst ? reservation : picture);
      editor.AddEntity(pictureFirst ? reservation : picture);
      var result = Validate(editor.Map);

      // Assert: Inside the picture's own cell the slot rule decides; the validator agrees.
      AssertFree(issues, pictureFirst ? "Reservation over the picture" : "Picture under the reservation");
      var drawn = DrawnIssues(result);
      Assert.True(drawn.Count == 0, $"Validator: {Describe(drawn)}");
    }

    [Fact]
    public void WallPropOfTheReservationsType_OverAPicture_IsRefused()
    {
      // Arrange: The picture on the south face of (0, 0, 1), and the wall reservation's type.
      var editor = CreateEditor();
      var type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.reserve.wall", BoxMin = new Vector3(-0.35f, 0f, -0.35f), BoxMax = new Vector3(0.35f, 0.7f, 0.35f), Occupancy = EnOccupancy.Body,
      });
      var picture = editor.AddEntity(OnSouthWall(Picture, 0.5f, 1.5f, 0));

      // Act: A prop of that type where the reservation would hang.
      var issues = editor.FindEntityConflicts(Grid(type, new Vector3(0.5f, 0f, 1.5f), new LilPoint(0, 0, 1), EnMount.YMinus));

      // Assert: The boxes do overlap: only the reservation's kind lets it pass.
      Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityOverlap]) && issues[0].Subjects.Contains(LilIssueSubject.Entity(picture)),
        Describe(issues));
    }

    [Fact]
    public void ReservationWithAnInnerBox_ConflictsAsOneWithout()
    {
      // Arrange: Two cell-filling reservation types, one with a small inner box, against the thick west wall in
      // cell (0, 1, 0), each in its own editor.
      var plain = CreateEditor();
      var inner = CreateEditor();
      var clipping = inner.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.reserve.cell.inner", BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 1f),
        InnerMin = new Vector3(-0.1f, -0.1f, 0f), InnerMax = new Vector3(0.1f, 0.1f, 0.5f), Occupancy = EnOccupancy.Body,
      });
      var at = new Vector3(0.5f, 1.5f, 0f);
      var cell = new LilPoint(0, 1, 0);

      // Act: Each reservation, then a carpet in its cell.
      var plainIssues = plain.FindEntityConflicts(Grid(CellReserve, at, cell) with { Kind = EnEntityKind.Reserve });
      var innerIssues = inner.FindEntityConflicts(Grid(clipping, at, cell) with { Kind = EnEntityKind.Reserve });
      var plainId = plain.AddEntity(Grid(CellReserve, at, cell) with { Kind = EnEntityKind.Reserve });
      var innerId = inner.AddEntity(Grid(clipping, at, cell) with { Kind = EnEntityKind.Reserve });
      var plainCarpet = plain.FindEntityConflicts(OnFloor(Carpet, 0.5f, 1.5f));
      var innerCarpet = inner.FindEntityConflicts(OnFloor(Carpet, 0.5f, 1.5f));

      // Assert: Both are accepted as placed (no fit) and keep the carpet out by slot alike.
      AssertFree(plainIssues, "Plain reservation");
      AssertFree(innerIssues, "Reservation with an inner box");
      AssertSingle(plainCarpet, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(plainId), LilIssueSubject.Cell(Space, cell));
      AssertSingle(innerCarpet, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(innerId), LilIssueSubject.Cell(Space, cell));
    }

    #endregion
  }

  #endregion

  #region Contact

  /// <summary>A mounted entity rests on at least 80% of its face toward the mount.</summary>
  public sealed class ContactTests
  {
    [Fact]
    public void Picture_85PercentOnTheWall_IsAllowed_75Percent_IsRefused()
    {
      // Arrange: Column x = 3 has no south wall; a 0.3 m picture anchored in column 2, reaching over it.
      var editor = CreateEditor();

      // Act: 0.045 m over (15%), then 0.075 m over (25%).
      var mostly = editor.FindEntityConflicts(OnSouthWall(Picture, 2.895f, 0.5f, 2));
      var partly = editor.FindEntityConflicts(OnSouthWall(Picture, 2.925f, 0.5f, 2));

      // Assert: The second rests on 75%; the first face it touches without support is column 3's.
      AssertFree(mostly, "Picture 85% on the wall");
      AssertSingle(partly, EnIssueCode.MapEntityMountContactLow, SouthFace(3, 0));
    }

    [Fact]
    public void Picture_OnAFaceWithoutSupport_ReportsOnlyMountUnsupported()
    {
      // Arrange: The room.
      var editor = CreateEditor();

      // Act: A picture anchored in column 3, which has no south wall.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 3.5f, 0.5f, 3));

      // Assert: One cause, one issue.
      Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityMountUnsupported]), $"Codes: {string.Join(", ", Codes(issues))}.");
    }

    [Fact]
    public void Picture_OverAWindow_ReportsOnlyBlocksOpening()
    {
      // Arrange: The room.
      var editor = CreateEditor();

      // Act: A picture over the window at (2, 0, 1).
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 2.5f, 1.5f, 2));

      // Assert: Refused for the window, and not again for its contact.
      Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityBlocksOpening]), $"Codes: {string.Join(", ", Codes(issues))}.");
    }

    [Fact]
    public void Crate_PartlyOverAFloorHole_FollowsThe80PercentLine()
    {
      // Arrange: A hole in the floor of cell (3, 1, 0); a 1 m crate anchored in (2, 1, 0).
      var editor = CreateEditor();

      // Act: 15% of its bottom over the hole, then 25%.
      var mostly = editor.FindEntityConflicts(OnFloor(Crate, 2.65f, 1.5f));
      var partly = editor.FindEntityConflicts(OnFloor(Crate, 2.75f, 1.5f));

      // Assert: The hole's face supports nothing.
      AssertFree(mostly, "Crate 85% on the floor");
      AssertSingle(partly, EnIssueCode.MapEntityMountContactLow, LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(3, 1, 0), EnDimension.Z)));
    }
  }

  #endregion
}
