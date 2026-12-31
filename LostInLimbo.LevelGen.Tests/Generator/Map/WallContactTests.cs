using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests <see cref="WallContact"/> in a room with an entrance. Things that stand on others are tested with showers (<see cref="BathroomFixtures"/>).</summary>
public sealed class WallContactTests
{
  /// <summary>Size of the room.</summary>
  private static readonly LilPoint Size = new(4, 4, 3);

  /// <summary>Which wall each side of a thing faces, by the wall its back is turned to.</summary>
  private static readonly Dictionary<EnMount, (EnThmSides Side, EnMount Wall)[]> Turned = new()
  {
    [EnMount.YMinus] = [(EnThmSides.YMinus, EnMount.YMinus), (EnThmSides.YPlus, EnMount.YPlus), (EnThmSides.XMinus, EnMount.XMinus), (EnThmSides.XPlus, EnMount.XPlus)],
    [EnMount.YPlus] = [(EnThmSides.YMinus, EnMount.YPlus), (EnThmSides.YPlus, EnMount.YMinus), (EnThmSides.XMinus, EnMount.XPlus), (EnThmSides.XPlus, EnMount.XMinus)],
    [EnMount.XMinus] = [(EnThmSides.YMinus, EnMount.XMinus), (EnThmSides.YPlus, EnMount.XPlus), (EnThmSides.XMinus, EnMount.YPlus), (EnThmSides.XPlus, EnMount.YMinus)],
    [EnMount.XPlus] = [(EnThmSides.YMinus, EnMount.XPlus), (EnThmSides.YPlus, EnMount.XMinus), (EnThmSides.XMinus, EnMount.YMinus), (EnThmSides.XPlus, EnMount.YPlus)],
  };

  /// <summary>Look at a sound room without furniture.</summary>
  private static void InRoom(Action<PlacementPlanner> look, EnWindowWish windows = EnWindowWish.None) =>
    RoomRun.Of(new PlannedRoomBuilder("bathroom", windows, look), Size, 1).AssertSound("The room");

  /// <summary>Something 0.8 m wide and deep and 1.9 m high in the middle of a cell, or up to the outer walls it is next to.</summary>
  private static LilEntity Thing(PlacementPlanner planner, LilPoint cell, Quaternion rotation)
  {
    static float At(int at, int size) => at == 0 ? 0.4f : at == size - 1 ? size - 0.4f : at + 0.5f;
    var type = planner.Editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.thing", Box = new(new Vector3(-0.4f, -0.4f, 0f), new Vector3(0.4f, 0.4f, 1.9f)), Occupancy = EnOccupancy.Body,
    });
    return new LilEntity
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = planner.SpaceId, Position = new Vector3(At(cell.X, Size.X), At(cell.Y, Size.Y), cell.Z),
      Rotation = rotation, Anchor = cell, Mount = EnMount.Floor,
    };
  }

  /// <summary>Whether a thing in a cell has an outer wall without an opening at a side.</summary>
  private static bool HasWall(PlacementPlanner planner, LilPoint cell, EnMount wall) => planner.Room.WallDepth(cell, wall) is not null && !IsOpen(planner, cell, wall);

  /// <summary>Whether there is an opening in one of the three faces over each other at a side of a cell.</summary>
  private static bool IsOpen(PlacementPlanner planner, LilPoint cell, EnMount wall)
  {
    var space = planner.Context.Map.Spaces[planner.SpaceId - 1];
    return new[] { 0, 1, 2 }.Any(z => space.GetFace(FaceAddressing.FaceOf(cell.Move(EnDimension.Z, z), wall).Face).Opening != 0);
  }

  [Fact]
  public void SidesOf_AreThoseAtAWall_HoweverItIsTurned()
  {
    var (corners, openings) = (0, 0);
    InRoom(planner =>
    {
      foreach (var cell in planner.Room.Floor)
        foreach (var (back, sides) in Turned)
        {
          // Act: Something in each cell, turned to each wall.
          var found = WallContact.SidesOf(planner.Context.Map, Thing(planner, cell, WallFrame.Rotation(back)));

          // Assert: The sides, in its own frame, that face a wall it touches.
          var expected = sides.Where(side => HasWall(planner, cell, side.Wall)).Aggregate(EnThmSides.None, (all, side) => all | side.Side);
          Assert.True(expected == found, $"{cell}, back to {back}: expected {expected}, got {found}.");
          if (BitOperations.PopCount((uint)found) == 2) corners++;
          openings += sides.Count(side => IsOpen(planner, cell, side.Wall));
        }
    });
    Assert.True(corners > 0 && openings > 0, $"{corners} corners, {openings} openings.");
  }

  [Fact]
  public void SidesOf_WithoutContact_AreNone()
  {
    var walls = 0;
    InRoom(planner =>
    {
      foreach (var cell in planner.Room.Floor)
      {
        // Arrange: Something at each wall.
        var thing = Thing(planner, cell, Quaternion.Identity);
        if (WallContact.SidesOf(planner.Context.Map, thing) == EnThmSides.None) continue;
        walls++;

        // Act/Assert: Nothing touches any more when it moves to the middle of its cell, is turned by less than a quarter, or lies on its back.
        thing.Position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, 0f);
        thing.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.1f);
        Assert.Equal(EnThmSides.None, WallContact.SidesOf(planner.Context.Map, thing));
        thing.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);
        Assert.Equal(EnThmSides.None, WallContact.SidesOf(planner.Context.Map, thing));
      }
    });
    Assert.True(walls > 0, "Nothing was at a wall.");
  }

  [Fact]
  public void IsWallAt_NeedsAWallThatTouchesAllOfTheBox()
  {
    var (walls, openings) = (0, 0);
    InRoom(planner =>
    {
      var space = planner.Context.Map.Spaces[planner.SpaceId - 1];
      foreach (var cell in planner.Room.Floor)
        foreach (var wall in WallFrame.Walls)
        {
          // Arrange: A box 1.9 m high and nearly as wide as the cell, right at that side of it.
          var (face, _) = FaceAddressing.FaceOf(cell, wall);
          var inward = -DrawnFit.Outward(wall);
          var surface = WallFrame.Point(wall, WallFrame.Plane(cell, wall), DrawnFit.Get(cell, WallFrame.Along(wall)) + 0.5f, 0)
            + inward * (planner.Context.Map.BoundaryTypes[space.GetFace(face).BoundaryType].Thickness / 2);
          var across = Vector3.One - Vector3.Abs(inward) - Vector3.UnitZ;
          var (a, b) = (surface - across * 0.45f, surface + across * 0.45f + inward * 0.5f);
          var (min, max) = (Vector3.Min(a, b) with { Z = 0.2f }, Vector3.Max(a, b) with { Z = 2.1f });
          var isOpen = new[] { 0, 1, 2 }.Any(z => space.GetFace(FaceAddressing.FaceOf(cell.Move(EnDimension.Z, z), wall).Face).Opening != 0);

          // Act/Assert: Wall and no opening counts; not when there is a gap, or when the box is higher than the room.
          Assert.Equal(planner.Room.WallDepth(cell, wall) is not null && !isOpen, WallContact.IsWallAt(planner.Context.Map, space, wall, min, max));
          Assert.False(WallContact.IsWallAt(planner.Context.Map, space, wall, min + inward * 0.01f, max + inward * 0.01f), $"{cell} {wall}: there is a gap.");
          Assert.False(WallContact.IsWallAt(planner.Context.Map, space, wall, min, max with { Z = 3.5f }), $"{cell} {wall}: the wall is lower.");
          if (planner.Room.WallDepth(cell, wall) is null) continue;
          if (isOpen) openings++;
          else walls++;
        }
    }, EnWindowWish.Large);
    Assert.True(walls > 0 && openings > 0, $"{walls} walls, {openings} openings.");
  }
}
