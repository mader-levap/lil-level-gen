using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Drawn;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of map collision boxes (<see cref="LilEntityType.MapCollisionMin"/>): other things leave them free, walls, openings and
/// reservations don't care. Each case asks the editor and the validator. Room and types: <see cref="TestMaps.Drawn"/>, whose floor and
/// ceiling reach 0.1 m into it, so things on the floor are drawn 0.1 m higher.
/// </summary>
public sealed class LevelMapEditorMapCollisionTests
{
  #region Helpers

  /// <summary>Add a body 0.4 × 0.3 × 0.55 m, its pivot in the middle of its bottom, that needs more space around it.</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="below">How much more toward minus on each axis, meters.</param>
  /// <param name="above">How much more toward plus on each axis, meters.</param>
  private static ushort AddBasket(LevelMapEditor editor, Vector3 below, Vector3 above)
  {
    var (min, max) = (new Vector3(-0.2f, -0.15f, 0f), new Vector3(0.2f, 0.15f, 0.55f));
    return editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.basket", BoxMin = min, BoxMax = max, MapCollisionMin = min - below, MapCollisionMax = max + above, Occupancy = EnOccupancy.Body,
    });
  }

  /// <summary>Add a small thing for a wall, 0.14 × 0.12 × 0.14 m, its pivot in the middle of its back.</summary>
  private static ushort AddHolder(LevelMapEditor editor) => editor.AddEntityType(new LilEntityTypeSpec
  {
    Key = "test.holder", BoxMin = new Vector3(-0.07f, 0f, -0.07f), BoxMax = new Vector3(0.07f, 0.12f, 0.07f), Occupancy = EnOccupancy.Surface,
  });

  /// <summary>Add one thing, ask the editor about another, add that unchecked and ask the validator. Both must find just the expected issue.</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="first">The thing that is there.</param>
  /// <param name="second">The one that comes.</param>
  /// <param name="expected">The issue; null for none.</param>
  /// <param name="what">The case, for messages.</param>
  private static void AssertPair(LevelMapEditor editor, LilEntitySpec first, LilEntitySpec second, EnIssueCode? expected, string what)
  {
    var before = editor.FindEntityConflicts(first);
    Assert.True(before.Count == 0, $"{what}: the first doesn't fit: {Describe(before)}");
    var id = editor.AddEntity(first);
    var found = editor.FindEntityConflicts(second);
    editor.Map.Entities.Add(new LilEntity
    {
      Id = id + 1, Kind = second.Kind, Type = second.Type, SpaceId = second.SpaceId, Position = second.Position, Anchor = second.Anchor,
      Mount = second.Mount, Rotation = second.Rotation, Support = second.Support,
    });
    var validated = new MapValidator(editor.Map, CnfValidMapOpt.Default with { Enabled = true }).Validate().Issues
      .Where(issue => issue.Code.ToString().StartsWith("MapEntity")).ToList(); // an added inner wall has flaws of its own
    EnIssueCode[] codes = expected is { } code ? [code] : [];
    Assert.True(found.Select(issue => issue.Code).SequenceEqual(codes), $"{what}, editor: expected {expected}, got {Describe(found)}");
    Assert.True(validated.Select(issue => issue.Code).SequenceEqual(codes), $"{what}, validator: expected {expected}, got {Describe(validated)}");
  }

  /// <summary>The issues in short.</summary>
  private static string Describe(IReadOnlyList<LilIssue> issues) => string.Join(" | ", issues.Select(issue => $"{issue.Code}: {issue.Message}"));

  /// <summary>A quarter or other turn about the vertical axis.</summary>
  private static Quaternion Turn(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, degrees * MathF.PI / 180f);

  #endregion

  #region Things against things

  [Theory]
  [InlineData(0f, 0.75f, true)]
  [InlineData(0.35f, 0.75f, false)]
  [InlineData(0.35f, 1.05f, false)]
  [InlineData(0.35f, 1.08f, true)]
  public void HolderOverABasket_NeedsTheRoomForItsLid_EitherOrder(float room, float height, bool allowed)
  {
    foreach (var basketFirst in new[] { true, false })
    {
      // Arrange: A basket at the south wall, drawn up to 0.65 m, that may need room above; a holder over it, 0.07 m below and above its height.
      var editor = CreateEditor();
      var basket = OnFloor(AddBasket(editor, Vector3.Zero, new Vector3(0f, 0f, room)), 1.5f, 0.25f);
      var holder = OnSouthWall(AddHolder(editor), 1.5f, height, 1);

      // Act/Assert: Only outside the room above the basket.
      AssertPair(editor, basketFirst ? basket : holder, basketFirst ? holder : basket, allowed ? null : EnIssueCode.MapEntityOverlap,
        $"Room {room}, height {height}, basket first {basketFirst}");
    }
  }

  [Theory]
  [InlineData(1.05f, false)]
  [InlineData(1.08f, true)]
  public void RoomAboveAThing_IsMeasuredFromWhereItIsDrawn(float height, bool allowed)
  {
    // Arrange: A basket away from every wall, which the floor lifts by 0.1 m, so its room ends at 1 m; a holder hovering over it.
    var editor = CreateEditor();
    var basket = OnFloor(AddBasket(editor, Vector3.Zero, new Vector3(0f, 0f, 0.35f)), 1.5f, 1.5f);
    var lamp = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.hovering", BoxMin = new Vector3(-0.07f), BoxMax = new Vector3(0.07f), Occupancy = EnOccupancy.Body,
    });

    // Act/Assert: Only above that.
    AssertPair(editor, basket, Grid(lamp, new Vector3(1.5f, 1.5f, height), new LilPoint(1, 1, 1)), allowed ? null : EnIssueCode.MapEntityOverlap,
      $"Height {height}");
  }

  [Theory]
  [InlineData(0f, 2.55f, 1.5f, false)]
  [InlineData(0f, 2.75f, 1.5f, true)]
  [InlineData(90f, 2.05f, 1.5f, true)]
  [InlineData(90f, 1.4f, 2.2f, false)]
  [InlineData(45f, 1.85f, 1.1f, true)]
  [InlineData(45f, 1.9f, 1.95f, false)]
  public void MapCollisionBox_TurnsWithItsThing(float degrees, float chairX, float chairY, bool allowed)
  {
    foreach (var basketFirst in new[] { true, false })
    {
      // Arrange: A basket at (1.4, 1.5) that needs 0.8 m on its local +X side; a chair 0.4 m wide beside it.
      var editor = CreateEditor();
      var basket = OnFloor(AddBasket(editor, Vector3.Zero, new Vector3(0.8f, 0f, 0f)), 1.4f, 1.5f) with { Rotation = Turn(degrees) };
      var chair = OnFloor(Chair, chairX, chairY);

      // Act/Assert: The space turns too, exactly, not as a larger box along the axes.
      AssertPair(editor, basketFirst ? basket : chair, basketFirst ? chair : basket, allowed ? null : EnIssueCode.MapEntityOverlap,
        $"Turned {degrees}°, chair at ({chairX}, {chairY}), basket first {basketFirst}");
    }
  }

  [Theory]
  [InlineData(0f, true)]
  [InlineData(0.3f, false)]
  public void CabinetOverAFlatPicture_IsRefusedWhenThePictureNeedsRoomInFront(float room, bool allowed)
  {
    foreach (var pictureFirst in new[] { true, false })
    {
      // Arrange: A flat picture that may need room in front of it, and a wall cabinet at the same place.
      var editor = CreateEditor();
      var type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.mirror", BoxMin = new Vector3(-0.2f, 0f, -0.3f), BoxMax = new Vector3(0.2f, 0.01f, 0.3f),
        MapCollisionMax = new Vector3(0.2f, 0.01f + room, 0.3f), Occupancy = EnOccupancy.Surface,
      });
      var (picture, cabinet) = (OnSouthWall(type, 1.5f, 1.5f, 1), OnSouthWall(WallCabinet, 1.5f, 1.5f, 1));

      // Act/Assert: Without that room a flat thing may be hidden, as before.
      AssertPair(editor, pictureFirst ? picture : cabinet, pictureFirst ? cabinet : picture, allowed ? null : EnIssueCode.MapEntityOverlap,
        $"Room {room}, picture first {pictureFirst}");
    }
  }

  [Fact]
  public void CarpetUnderAThingThatNeedsRoom_IsAllowed()
  {
    // Arrange: A basket that needs room on all sides, and a flat carpet reaching under it.
    var editor = CreateEditor();
    var basket = OnFloor(AddBasket(editor, new Vector3(0.3f, 0.3f, 0f), new Vector3(0.3f)), 1.5f, 1.5f);

    // Act/Assert: What lies flat on the floor is out of the way.
    AssertPair(editor, basket, OnFloor(Carpet, 1.75f, 1.5f), null, "Carpet");
  }

  [Theory]
  [InlineData(0f, true)]
  [InlineData(0.15f, false)]
  public void ThingsOnOneTable_KeepTheirRoom_ButTheTableIsNoObstacle(float room, bool allowed)
  {
    // Arrange: A table, and on it two cups 0.1 m wide, 0.1 m apart, that may need room on all sides.
    var editor = CreateEditor();
    var cup = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.cup", BoxMin = new Vector3(-0.05f, -0.05f, 0f), BoxMax = new Vector3(0.05f, 0.05f, 0.1f),
      MapCollisionMin = new Vector3(-0.05f - room, -0.05f, -room), MapCollisionMax = new Vector3(0.05f + room, 0.05f, 0.1f), Occupancy = EnOccupancy.Body,
    });
    var table = editor.AddEntity(OnFloor(Table, 1.5f, 1.5f));
    LilEntitySpec Cup(float x) => On(table, cup, new Vector3(x, 1.5f, TableTop), new LilPoint(1, 1, 0));

    // Act/Assert: The first cup fits although its room reaches into the table.
    AssertPair(editor, Cup(1.4f), Cup(1.6f), allowed ? null : EnIssueCode.MapEntityStackOverlap, $"Room {room}");
  }

  [Theory]
  [InlineData(0f, true)]
  [InlineData(0.8f, false)]
  public void Ramp_IsKeptOutOfTheRoomOfAThing_EitherOrder(float room, bool allowed)
  {
    // Arrange: A basket that may need room toward a ramp in the next cell.
    var ramp = new LilFeatureSpec
    {
      SpaceId = Space, Kind = EnFeatureKind.Ramp, Shape = EnFeatureShape.None, Box = new LilBox(new LilPoint(2, 1, 0), new LilPoint(1, 1, 1)),
      Direction = EnDir.E,
    };
    foreach (var rampFirst in new[] { true, false })
    {
      var editor = CreateEditor();
      var basket = OnFloor(AddBasket(editor, Vector3.Zero, new Vector3(room, 0f, 0f)), 1.5f, 1.5f);

      // Act: Ask about the one that comes last.
      IReadOnlyList<LilIssue> found;
      if (rampFirst)
      {
        editor.AddFeature(ramp);
        found = editor.FindEntityConflicts(basket);
      }
      else
      {
        editor.AddEntity(basket);
        found = editor.FindFeatureConflicts(ramp);
      }

      // Assert: The room counts for ramps and stairs too.
      Assert.True(found.Select(issue => issue.Code).SequenceEqual(allowed ? [] : [EnIssueCode.MapEntityHitsFeature]),
        $"Room {room}, ramp first {rampFirst}: {Describe(found)}");
    }
  }

  #endregion

  #region Where the real box counts

  [Theory]
  [InlineData(EnDimension.X, false)]
  [InlineData(EnDimension.X, true)]
  [InlineData(EnDimension.Z, true)]
  public void MapCollisionBox_EndsAtAWallAndACeiling(EnDimension axis, bool hasWall)
  {
    foreach (var basketFirst in new[] { true, false })
    {
      // Arrange: A basket that needs 0.9 m to one side or upward, and a chair there, perhaps behind a thin wall or on the next storey.
      var editor = CreateEditor();
      if (hasWall) AddInnerWall(editor, axis, axis == EnDimension.X ? 2 : 1, 0.1f);
      var basket = OnFloor(AddBasket(editor, Vector3.Zero, Toward(axis) * 0.9f), 1.6f, 1.5f);
      var chair = axis == EnDimension.X
        ? OnFloor(Chair, 2.4f, 1.5f)
        : Grid(Chair, new Vector3(1.6f, 1.5f, 1f), new LilPoint(1, 1, 1), EnMount.Floor);

      // Act/Assert: Only in the same room.
      AssertPair(editor, basketFirst ? basket : chair, basketFirst ? chair : basket, hasWall ? null : EnIssueCode.MapEntityOverlap,
        $"{axis}, wall {hasWall}, basket first {basketFirst}");
    }

    static Vector3 Toward(EnDimension axis) => axis == EnDimension.X ? Vector3.UnitX : Vector3.UnitZ;
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void MapCollisionBox_TowardMinus_EndsAtAWallToo(bool hasWall)
  {
    // Arrange: A basket that needs 0.9 m toward -X, and a chair there, perhaps behind a thin wall.
    var editor = CreateEditor();
    if (hasWall) AddInnerWall(editor, EnDimension.X, 2, 0.1f);
    var basket = OnFloor(AddBasket(editor, new Vector3(0.9f, 0f, 0f), Vector3.Zero), 2.4f, 1.5f);

    // Act/Assert: Only in the same room.
    AssertPair(editor, basket, OnFloor(Chair, 1.6f, 1.5f), hasWall ? null : EnIssueCode.MapEntityOverlap, $"Wall {hasWall}");
  }

  [Fact]
  public void MapCollisionBox_MayReachIntoAWall_AWindow_AndAReservation()
  {
    // Arrange: A basket flush with the south wall under the window at (2, 0, 1), that needs 0.9 m on every side but below; the next cell is
    // reserved.
    var editor = CreateEditor();
    var basket = OnFloor(AddBasket(editor, new Vector3(0.9f, 0.9f, 0f), new Vector3(0.9f)), 2.5f, 0.25f);
    var reserved = Grid(CellReserve, new Vector3(1.5f, 0.5f, 0f), new LilPoint(1, 0, 0)) with { Kind = EnEntityKind.Reserve };

    // Act/Assert: Walls, openings and kept space go by the real box.
    AssertPair(editor, basket, reserved, null, "Basket first");
    editor = CreateEditor();
    AddBasket(editor, new Vector3(0.9f, 0.9f, 0f), new Vector3(0.9f));
    AssertPair(editor, reserved, basket, null, "Reservation first");
  }

  #endregion
}
