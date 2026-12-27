using System.Numerics;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="SmallestRoom"/>.</summary>
public sealed class SmallestRoomTests
{
  /// <summary>An item with a cell in front of it kept clear.</summary>
  private static LayoutItem Item(float width, float depth) => new($"{width}", new(new Vector3(-width / 2, -depth / 2, 0), new Vector3(width / 2, depth / 2, 1)),
    [new(new Vector3(-width / 2, 1.15f - depth / 2, 0), new Vector3(width / 2, 1.85f - depth / 2, 1))]);

  [Fact]
  public void Of_GivesTheLeastFloorThatHoldsAll()
  {
    // Arrange: Toilet, basin, shower and tub.
    LayoutItem[] toilet = [Item(0.4f, 0.7f)], basin = [Item(0.6f, 0.45f), Item(0.36f, 0.3f)], shower = [Item(0.8f, 0.8f)], tub = [Item(1.7f, 0.75f)];

    // Act/Assert: As calculated by hand; one that has a smaller choice counts with it.
    Assert.Equal(new LilPoint(1, 2, 3), SmallestRoom.Of([toilet, basin], RoomTuning.Default));
    Assert.Equal(new LilPoint(2, 2, 3), SmallestRoom.Of([toilet, basin, shower], RoomTuning.Default));
    Assert.Equal(new LilPoint(2, 3, 3), SmallestRoom.Of([toilet, basin, tub], RoomTuning.Default));
    Assert.Equal(new LilPoint(2, 2, 3), SmallestRoom.Of([toilet, basin, [.. tub, .. shower]], RoomTuning.Default));
  }

  [Fact]
  public void Of_PrefersLessFloor_ThenTheSquarest()
  {
    // Arrange: Boxes that keep nothing clear, one per free cell.
    static LayoutItem Block() => new("block", new(new Vector3(-0.35f, -0.35f, 0), new Vector3(0.35f, 0.35f, 1)), []);

    // Act/Assert: Two need three cells with the door's, in a row; three need four, in a square.
    Assert.Equal(new LilPoint(1, 3, 3), SmallestRoom.Of([[Block()], [Block()]], RoomTuning.Default));
    Assert.Equal(new LilPoint(2, 2, 3), SmallestRoom.Of([[Block()], [Block()], [Block()]], RoomTuning.Default));
  }

  [Fact]
  public void Of_WhatCanNotBe_IsNull()
  {
    // Act/Assert: Nothing to choose from; too wide for the largest box tried.
    Assert.Null(SmallestRoom.Of([[Item(0.4f, 0.7f)], []], RoomTuning.Default));
    Assert.Null(SmallestRoom.Of([[Item(5f, 0.7f)]], RoomTuning.Default));
    Assert.Null(SmallestRoom.Of([[Item(0.8f, 0.8f)]], RoomTuning.Default with { LargestSmallest = new(1, 1, 3) }));
  }

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: No fixtures, no tuning.
    Assert.Throws<ArgumentNullException>(() => SmallestRoom.Of(null!, RoomTuning.Default));
    Assert.Throws<ArgumentNullException>(() => SmallestRoom.Of([], null!));
  }
}
