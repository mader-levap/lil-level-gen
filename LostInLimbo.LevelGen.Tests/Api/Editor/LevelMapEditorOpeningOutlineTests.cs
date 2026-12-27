using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Thickness;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// What may be beside an opening, over it and under it, in the faces it cuts: only its clear area and its frame are in the way. On
/// <see cref="Helpers.TestMaps.Thickness"/>, whose wall on plane X = 3 has its surface at x = 2.925. Every case is judged by the editor
/// and by the validator.
/// </summary>
public sealed class LevelMapEditorOpeningOutlineTests
{
  /// <summary>A window right under the ceiling of the 3 m storey, two cells wide: from 2.38 m up with its frame.</summary>
  private static readonly LilOpeningSpec HighWindow = new()
  {
    SpaceId = Space, Rect = new LilFaceRect(EnDimension.X, 3, 0, 2, 2, 1), Kind = EnOpeningKind.Window, Inset = new LilInset(0.4f, 0.44f, 0.4f, 0.21f),
    Frame = new LilInset(0.06f, 0.06f, 0.06f, 0.06f), FrameProtrusion = 0.02f,
  };

  /// <summary>A narrow window at the low end of cell (2, 1, 1): from y = 1.05 to 1.55 with its frame.</summary>
  private static readonly LilOpeningSpec NarrowWindow = new()
  {
    SpaceId = Space, Rect = new LilFaceRect(EnDimension.X, 3, 1, 1, 1, 1), Kind = EnOpeningKind.Window, Inset = new LilInset(0.1f, 0.1f, 0.5f, 0.1f),
    Frame = new LilInset(0.05f, 0.05f, 0.05f, 0.05f), FrameProtrusion = 0.02f,
  };

  /// <summary>Add a body type standing on its pivot, as deep as wide.</summary>
  private static ushort AddBox(LevelMapEditor editor, float width, float height) => editor.AddEntityType(new LilEntityTypeSpec
  {
    Key = "test.box", BoxMin = new Vector3(-width / 2, -width / 2, 0f), BoxMax = new Vector3(width / 2, width / 2, height), Occupancy = EnOccupancy.Body,
  });

  /// <summary>Assert what editor and validator say about a thing beside an opening.</summary>
  /// <param name="opening">The opening.</param>
  /// <param name="thing">Adds the thing's type and describes it.</param>
  /// <param name="expected">The codes, in order; none when it is allowed.</param>
  private static void AssertJudged(LilOpeningSpec opening, Func<LevelMapEditor, LilEntitySpec> thing, params EnIssueCode[] expected)
  {
    // The editor: the opening is there first.
    var editor = CreateEditor(3);
    editor.AddOpening(opening);
    var issues = editor.FindEntityConflicts(thing(editor));
    Assert.True(issues.Select(issue => issue.Code).SequenceEqual(expected), $"Editor: {string.Join("; ", issues.Select(issue => issue.Message))}");

    // The validator: the opening is cut behind the thing.
    var late = CreateEditor(3);
    var id = late.AddEntity(thing(late));
    late.AddOpening(opening);
    var found = new MapValidator(late.Map, CnfValidMapOpt.Default).Validate().Issues.Where(issue => issue.Subjects.Contains(LilIssueSubject.Entity(id))).ToList();
    Assert.True(found.Select(issue => issue.Code).SequenceEqual(expected), $"Validator: {string.Join("; ", found.Select(issue => issue.Message))}");
  }

  /// <summary>The codes of a covered opening, or none.</summary>
  private static EnIssueCode[] Blocked(bool blocks) => blocks ? [EnIssueCode.MapEntityBlocksOpening] : [];

  /// <summary>Standing furniture.</summary>
  public sealed class StandingTests
  {
    [Theory]
    [InlineData(1.95f, false)] // stands in two rows and is drawn 0.075 m into the window's
    [InlineData(2.25f, false)] // 5 mm below the frame
    [InlineData(2.27f, true)]
    public void BodyUnderAHighWindow_BlocksIt_OnlyWhenItReachesTheFrame(float height, bool blocks) =>
      // Act/Assert: A post at the wall; the floor lifts it by 0.125 m.
      AssertJudged(HighWindow, editor => Grid(AddBox(editor, 0.6f, height), new Vector3(2.7f, 1f, 0f), new LilPoint(2, 1, 0), EnMount.Floor), Blocked(blocks));

    [Fact]
    public void BodyDrawnIntoTheRowOfALowWindow_BlocksIt() =>
      // Act/Assert: The same post as above, 1.95 m high; the window reaches down to its row's edge. The post isn't moved off a frame it
      // meets only above its own cells, so it is drawn into it.
      AssertJudged(HighWindow with { Inset = new LilInset(0.4f, 0f, 0.4f, 0.21f), Frame = default },
        editor => Grid(AddBox(editor, 0.6f, 1.95f), new Vector3(2.7f, 1f, 0f), new LilPoint(2, 1, 0), EnMount.Floor),
        EnIssueCode.MapEntityHitsBoundary, EnIssueCode.MapEntityBlocksOpening);

    [Theory]
    [InlineData(1.8f, false)]
    [InlineData(1.75f, false)] // touches the frame
    [InlineData(1.74f, true)]
    [InlineData(1.3f, true)]
    public void BodyBesideANarrowWindow_BlocksIt_OnlyWhenItReachesTheFrame(float y, bool blocks) =>
      // Act/Assert: A post 0.4 m wide in the window's cell.
      AssertJudged(NarrowWindow, editor => Grid(AddBox(editor, 0.4f, 1.8f), new Vector3(2.8f, y, 0f), new LilPoint(2, 1, 0), EnMount.Floor), Blocked(blocks));

    [Theory]
    [InlineData(EnFaceSide.A, 2.8f, true)] // on the post's side
    [InlineData(EnFaceSide.B, 2.8f, false)]
    [InlineData(EnFaceSide.A, 2.6f, true)] // away from the wall, 0.075 m from the curtain
    [InlineData(EnFaceSide.A, 2.5f, false)]
    public void BodyBesideADressedWindow_BlocksIt(EnFaceSide front, float x, bool blocks) =>
      // Act/Assert: A curtain may be as wide as the faces.
      AssertJudged(NarrowWindow with { Front = front, DressingFront = "test.curtain", DressingFrontDepth = 0.05f },
        editor => Grid(AddBox(editor, 0.4f, 1.8f), new Vector3(x, 1.8f, 0f), new LilPoint(2, 1, 0), EnMount.Floor), Blocked(blocks));

    [Theory]
    [InlineData(1.8f)]
    [InlineData(1.5f, EnIssueCode.MapEntityHitsBoundary, EnIssueCode.MapEntityBlocksOpening)]
    public void ThingOnATable_HitsAFrameOnlyWhereItStands(float y, params EnIssueCode[] expected)
    {
      // Arrange: A frame standing 0.3 m out of the wall, and a table below it clear of the wall.
      var editor = CreateEditor(3);
      var table = editor.AddEntity(Grid(Table, new Vector3(2.5f, 1.65f, 0f), new LilPoint(2, 1, 0), EnMount.Floor));
      editor.AddOpening(NarrowWindow with { FrameProtrusion = 0.3f });

      // Act: Ask about a book standing on it, at x 2.7..2.8, beside the frame or in it.
      var issues = editor.FindEntityConflicts(
        On(table, Book, new Vector3(2.75f, y, TableTop + BookHalfHeight), new LilPoint(2, 1, 0)) with { Rotation = BookStanding });

      // Assert: Beside the frame there is only the wall.
      Assert.True(issues.Select(issue => issue.Code).SequenceEqual(expected), string.Join("; ", issues.Select(issue => issue.Message)));
    }
  }
}
