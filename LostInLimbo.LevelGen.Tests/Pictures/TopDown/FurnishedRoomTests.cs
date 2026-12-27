using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Pictures.Scenes;
using LostInLimbo.LevelGen.Pictures.TopDown;
using LostInLimbo.LevelGen.Support.Catalogs;

namespace LostInLimbo.LevelGen.Tests.Pictures.TopDown;

/// <summary>Tests of <see cref="FurnishedRoom"/>: doors and windows are drawn as wide as they are, things by their shape where they have one.</summary>
public sealed class FurnishedRoomTests
{
  /// <summary>Thickness of the outer wall, meters.</summary>
  private const float Thickness = 0.3f;

  /// <summary>Size of the room in cells.</summary>
  private static readonly LilPoint Size = new(2, 2, 3);

  /// <summary>Boxes of a room of 2 x 2 m whose only wall, 2 m long, has one opening.</summary>
  private static IReadOnlyList<SceneBox> BoxesWith(LilFaceRect wall, LilFaceRect opening, EnOpeningKind kind, LilInset inset)
  {
    var editor = new LevelMapEditor(new LilMap(), 1);
    var space = editor.AddSpace();
    editor.FillOwners(space, new LilBox(default, Size), editor.AddArea(new LilAreaSpec { SpaceId = space, Theme = "theme", Tags = ["s.room"] }));
    var wallType = new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = Thickness };
    var type = editor.AddBoundaryType(wallType);
    editor.FillFaces(space, wall, new LilFace(type, 0, 0, 0));
    editor.AddOpening(new LilOpeningSpec { SpaceId = space, Rect = opening, Kind = kind, Inset = inset });
    return FurnishedRoom.Plan(editor.Map, Size, _ => null).Boxes;
  }

  [Theory]
  [InlineData(0, 0.8f, 0.65f, 1.2f, 1.35f, 0.8f, 0.65f)] // front toward +Y: the box at the back lies at the lowest Y
  [InlineData(1, 0.65f, 0.8f, 1.35f, 1.2f, 1.2f, 0.8f)] // front toward -X: at the highest X
  [InlineData(2, 0.8f, 0.65f, 1.2f, 1.35f, 0.8f, 1.2f)] // front toward -Y: at the highest Y
  public void Plan_TurnsAndMovesTheShapeOfAThingWithIt(int turns, float minX, float minY, float maxX, float maxY, float backX, float backY)
  {
    // Arrange: A toilet with an enclosed cistern in the middle of a room without walls.
    var editor = new LevelMapEditor(new LilMap(), 1);
    var space = editor.AddSpace();
    editor.FillOwners(space, new LilBox(default, Size), editor.AddArea(new LilAreaSpec { SpaceId = space, Theme = "theme", Tags = ["s.room"] }));
    var asset = HomeCatalog.Shared.Assets.Assets["home.bath.toilet.enclosed"];
    var type = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "home.bath.toilet.enclosed", BoxMin = asset.BoxMin!.Value, BoxMax = asset.BoxMax!.Value, Occupancy = EnOccupancy.Body,
    });
    editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = space, Position = new Vector3(1, 1, 0), Anchor = new LilPoint(1, 1, 0),
      Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, turns * MathF.PI / 2),
    });

    // Act: Collect what the room shows.
    var plan = FurnishedRoom.Plan(editor.Map, Size, _ => "#123456");

    // Assert: The toilet is a shape and not a box; only the floor is.
    var thing = Assert.Single(plan.Shapes);
    Assert.Single(plan.Boxes);
    Assert.True(IsNear(thing.Top, asset.BoxMax.Value.Z), $"Its top is at {thing.Top}.");
    Assert.Equal("#123456", thing.Color);

    // Assert: All of it fills the turned box, and the box that hides the cistern lies at its back.
    var points = thing.Outlines.SelectMany(outline => outline).ToList();
    var (min, max) = (points.Aggregate(Vector2.Min), points.Aggregate(Vector2.Max));
    Assert.True(IsNear(min.X, minX) && IsNear(min.Y, minY) && IsNear(max.X, maxX) && IsNear(max.Y, maxY), $"It reaches from {min} to {max}.");
    var back = thing.Outlines[0].Aggregate(Vector2.Min);
    Assert.True(IsNear(back.X, backX) && IsNear(back.Y, backY), $"The box at its back starts at {back}.");
  }

  [Fact]
  public void Plan_OfAGeneratedToilet_DrawsShapesBesideTheWalls_AlsoInAFigure()
  {
    // Act: Furnish a toilet of 1 x 2 m.
    var size = new LilPoint(1, 2, 3);
    var plan = FurnishedRoom.Plan(new ToiletBuilder(RoomTuning.Default), size, 1, RoomFurniture.ColorOf);

    // Assert: Toilet and sink have shapes, which stay off the walls; those reach at least 5 cm into the room.
    Assert.True(plan.Shapes.Count >= 2, $"Only {plan.Shapes.Count} things have a shape.");
    const float wall = 0.05f;
    var points = plan.Shapes.SelectMany(thing => thing.Outlines).SelectMany(outline => outline).ToList();
    Assert.True(points.All(point => point.X > wall && point.X < size.X - wall && point.Y > wall && point.Y < size.Y - wall), "A shape reaches into a wall.");

    // Assert: A figure of the room has it too.
    Assert.Same(plan.Shapes, new TopDownFigure("f", plan).Shapes);
  }

  /// <summary>Whether two lengths are the same but for rounding.</summary>
  private static bool IsNear(float actual, float expected) => MathF.Abs(actual - expected) < 0.001f;

  [Theory]
  [InlineData(EnDimension.X, 0, 2, 0.7f, 0.7f, 0.7f, 1.3f)] // between two cells, taking a part of each
  [InlineData(EnDimension.Y, 2, 2, 0.7f, 0.7f, 0.7f, 1.3f)]
  [InlineData(EnDimension.Y, 2, 1, 0.1f, 0.2f, 1.1f, 1.8f)] // off the middle of one cell
  [InlineData(EnDimension.X, 0, 2, 0f, 0f, 0f, 2f)] // as wide as its cells
  public void Boxes_DrawAnOpeningAsWideAsItsHole_WithWallBesideIt(EnDimension axis, int plane, int cells, float insetMin, float insetMax, float from, float to)
  {
    foreach (var (kind, finish) in new[] { (EnOpeningKind.Window, "window"), (EnOpeningKind.Doorway, "door") })
    {
      // Arrange: A wall of 2 cells; the opening takes the last ones of them, less its insets.
      var wall = new LilFaceRect(axis, plane, 0, 0, 2, Size.Z);
      var opening = new LilFaceRect(axis, plane, 2 - cells, 0, cells, 2);

      // Act: Collect the boxes.
      var boxes = BoxesWith(wall, opening, kind, new LilInset(insetMin, 0, insetMax, 0));

      // Assert: One box, as wide as the hole and as thick as the wall, above the walls.
      var drawn = Assert.Single(boxes, box => box.FinishZ == finish);
      var isX = axis == EnDimension.X;
      var (minU, maxU) = isX ? (drawn.Min.Y, drawn.Max.Y) : (drawn.Min.X, drawn.Max.X);
      Assert.True(IsNear(minU, from) && IsNear(maxU, to), $"The {finish} is drawn from {minU} to {maxU} instead of {from} to {to}.");
      var (near, far) = isX ? (drawn.Min.X, drawn.Max.X) : (drawn.Min.Y, drawn.Max.Y);
      Assert.True(IsNear(near, plane - Thickness / 2) && IsNear(far, plane + Thickness / 2), $"The {finish} reaches from {near} to {far} across the wall.");
      var walls = boxes.Where(box => box.FinishZ == SceneFinish.Wall).ToList();
      Assert.True(walls.All(box => box.Max.Z <= drawn.Min.Z), "The opening lies above the walls, or they would hide it.");

      // Assert: The wall goes on beside the opening, over its whole length.
      foreach (var cell in new[] { 0, 1 })
        Assert.True(walls.Any(box => IsNear(isX ? box.Min.Y : box.Min.X, cell)), $"There is no wall in cell {cell} of the {finish}'s wall.");
    }
  }
}
