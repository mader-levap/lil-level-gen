using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Api.Map;

/// <summary>
/// Tests <see cref="SkyLight"/> on hand-built maps: free sky, what walls and openings let through, how light fades, the values at the
/// corners of cells, and that groups of cells don't depend on each other.
/// </summary>
public sealed class SkyLightTests
{
  /// <summary>Boundary types of the scenes.</summary>
  private const ushort Wall = 1, Slab = 2, Glass = 3, Railing = 4, Grating = 5;

  /// <summary>Accuracy of the stored values, with room for the end of the calculation.</summary>
  private const float Step = 1.5f / 255;

  #region Free sky

  [Fact]
  public void Calculate_NothingBuilt_HasFreeSkyEverywhere()
  {
    // Arrange: Empty cells only.
    var scene = new Scene(Box(0, 0, 0, 3, 3, 3));

    // Act.
    var light = scene.Calculate();

    // Assert: Free sky in and around the box, also at corners.
    foreach (var cell in Box(-1, -1, -1, 4, 4, 4).Cells()) Assert.True(light.GetCell(cell) == 1f, $"{cell} should have free sky.");
    Assert.All(light.Corners.ToArray(), value => Assert.Equal(byte.MaxValue, value));
  }

  [Fact]
  public void Calculate_UnderBalcony_IsALittleDarkerThanFreeSky()
  {
    // Arrange: A lone slab above the middle of a yard.
    var scene = new Scene(Box(0, 0, 0, 7, 7, 4));
    scene.Faces(new LilFaceRect(EnDimension.Z, 3, 2, 2, 3, 3), Slab);

    // Act.
    var light = scene.Calculate();

    // Assert: Dimmer right below, free above and beside it.
    Assert.InRange(light.GetCell(new LilPoint(3, 3, 2)), 0.5f, 0.99f);
    Assert.Equal(1f, light.GetCell(new LilPoint(3, 3, 3)));
    Assert.Equal(1f, light.GetCell(new LilPoint(1, 3, 2)));
  }

  [Fact]
  public void Calculate_RoofYouSeeThrough_IsFreeSky()
  {
    // Arrange: Two rooms, one with a grating as its roof.
    var scene = new Scene(Box(0, 0, 0, 9, 9, 5));
    scene.Room(Box(2, 2, 1, 5, 5, 4));
    scene.Faces(new LilFaceRect(EnDimension.Z, 4, 2, 2, 3, 3), Grating);

    // Assert: The floor sees the sky.
    Assert.Equal(1f, scene.Calculate().GetCell(new LilPoint(3, 3, 1)));
  }

  [Theory]
  [InlineData(EnOpeningKind.Window)]
  [InlineData(EnOpeningKind.Hole)]
  public void Calculate_OpeningInRoof_LetsLightInButIsNoFreeSky(EnOpeningKind kind)
  {
    // Arrange: A room whose only opening is in its roof.
    var scene = new Scene(Box(0, 0, 0, 9, 9, 5));
    scene.Room(RoomBox);
    scene.Opening(kind, new LilFaceRect(EnDimension.Z, 4, 3, 3, 1, 1));

    // Act.
    var light = scene.Calculate();

    // Assert: Bright below it, but less than outside.
    Assert.InRange(light.GetCell(new LilPoint(3, 3, 3)), 0.1f, 0.9f);
  }

  #endregion

  #region Walls and openings

  [Fact]
  public void Calculate_ClosedRoom_HasNone()
  {
    // Arrange.
    var scene = new Scene(Box(0, 0, 0, 10, 10, 5));
    scene.Room(RoomBox);

    // Act.
    var light = scene.Calculate();

    // Assert: Dark inside up to the corners, free sky right behind the wall.
    foreach (var cell in RoomBox.Cells())
    {
      Assert.True(light.GetCell(cell) == 0f, $"{cell} should be dark.");
      Assert.All(CornersOf(light, cell), value => Assert.Equal(0f, value));
    }
    Assert.Equal(1f, light.GetCell(new LilPoint(RoomBox.Min.X - 1, 3, 2)));
  }

  [Fact]
  public void Calculate_RoomWithWindow_FadesAwayFromIt()
  {
    // Arrange: A long room with a window at its end.
    var scene = new Scene(Box(0, 0, 0, 12, 7, 5));
    scene.Room(Box(1, 2, 1, 11, 5, 4));
    scene.Opening(EnOpeningKind.Window, new LilFaceRect(EnDimension.X, 1, 3, 2, 1, 1));

    // Act.
    var light = scene.Calculate();

    // Assert: Darker with every step, but not dark next to the window.
    var values = Enumerable.Range(1, 10).Select(x => light.GetCell(new LilPoint(x, 3, 2))).ToArray();
    Assert.InRange(values[0], 0.15f, 0.8f);
    for (var i = 1; i < 6; i++) Assert.True(values[i] < values[i - 1], $"Cell {i} ({values[i]}) should be darker than the one before ({values[i - 1]}).");
  }

  [Fact]
  public void Calculate_MoreWindow_IsBrighter()
  {
    // Arrange: The same room with one window, with a larger one, and with a second one.
    var small = new LilFaceRect(EnDimension.X, 2, 3, 2, 1, 1);
    var one = Lit((EnOpeningKind.Window, small, default));
    var large = Lit((EnOpeningKind.Window, small with { MinU = 2, SizeU = 3 }, default));
    var two = Lit((EnOpeningKind.Window, small, default), (EnOpeningKind.Window, small with { Plane = 6 }, default));

    // Assert.
    Assert.True(large > one, $"A larger window should be brighter: {large} and {one}.");
    Assert.True(two > one, $"A second window should be brighter: {two} and {one}.");
  }

  [Fact]
  public void Calculate_LargerRoom_IsDarkerWithTheSameWindow()
  {
    // Arrange: The window's cell in a small and in a large room.
    var window = new LilFaceRect(EnDimension.X, 2, 3, 2, 1, 1);
    var small = new Scene(Box(0, 0, 0, 14, 14, 5));
    small.Room(Box(2, 2, 1, 5, 5, 4));
    small.Opening(EnOpeningKind.Window, window);
    var large = new Scene(Box(0, 0, 0, 14, 14, 5));
    large.Room(Box(2, 2, 1, 12, 12, 4));
    large.Opening(EnOpeningKind.Window, window);

    // Assert.
    var cell = new LilPoint(4, 3, 2);
    Assert.True(large.Calculate().GetCell(cell) < small.Calculate().GetCell(cell), "The same window should light a large room less.");
  }

  [Fact]
  public void Calculate_OnlyTheClearPartOfAnOpeningCounts()
  {
    // Arrange: A window with a wide frame, and one of the same size without.
    var rect = new LilFaceRect(EnDimension.X, 2, 3, 2, 1, 1);
    var framed = Lit((EnOpeningKind.Window, rect, new LilInset(0.2f, 0.2f, 0.2f, 0.2f)));
    var full = Lit((EnOpeningKind.Window, rect, default));

    // Assert.
    Assert.InRange(framed, Step, full - Step);
  }

  [Theory]
  [InlineData(EnOpeningKind.Doorway)]
  [InlineData(EnOpeningKind.Vent)]
  public void Calculate_WhatIsUsuallyClosed_LetsLittleThrough(EnOpeningKind kind)
  {
    // Arrange: The same rect as an arch and as something that is usually closed.
    var rect = new LilFaceRect(EnDimension.X, 2, 3, 1, 1, 2);
    var open = Lit((EnOpeningKind.Arch, rect, default));
    var closed = Lit((kind, rect, default));

    // Assert: Some light, but much less.
    Assert.InRange(closed, Step, open / 3);
  }

  [Fact]
  public void Calculate_GlassWallAndRailing_LetEverythingThrough()
  {
    // Arrange: A hall that is open to one side, and the same with a glass wall and with a railing there.
    var side = new LilFaceRect(EnDimension.X, 2, 2, 1, 4, 3);
    var values = new ushort[] { 0, Glass, Railing }.Select(type =>
    {
      var scene = new Scene(Box(0, 0, 0, 10, 10, 5));
      scene.Room(RoomBox);
      scene.Faces(side, type);
      return scene.Calculate();
    }).ToArray();

    // Assert: No difference, corners included.
    Assert.True(values[0].GetCell(new LilPoint(3, 3, 2)) > 0.3f, "An open side should let much light in.");
    Assert.Equal(values[0].Corners.ToArray(), values[1].Corners.ToArray());
    Assert.Equal(values[0].Corners.ToArray(), values[2].Corners.ToArray());
  }

  [Fact]
  public void Calculate_SolidCells_PassNothing()
  {
    // Arrange: A cave in a block of solid cells, without any boundary.
    var scene = new Scene(Box(0, 0, 0, 5, 5, 5));
    scene.Space.FillCells(Box(0, 0, 0, 5, 5, 5), LilCell.Solid());
    scene.Space.FillCells(Box(1, 1, 1, 4, 4, 4), LilCell.Empty);

    // Act.
    var light = scene.Calculate();

    // Assert: Dark in the cave and in the mass.
    Assert.Equal(0f, light.GetCell(new LilPoint(2, 2, 2)));
    Assert.Equal(0f, light.GetCell(new LilPoint(0, 0, 0)));
  }

  [Fact]
  public void Calculate_RoomBehindRoom_GetsLightThroughAnArch()
  {
    // Arrange: Two rooms, only the first with a window, joined by an arch.
    var scene = TwoRooms(EnOpeningKind.Arch);

    // Act.
    var light = scene.Calculate();

    // Assert: The second is lit, but less.
    var (first, second) = (light.GetCell(new LilPoint(4, 3, 2)), light.GetCell(new LilPoint(5, 3, 2)));
    Assert.InRange(second, Step, first - Step);
  }

  #endregion

  #region Corners

  [Fact]
  public void Corners_DontLeakThroughWalls()
  {
    // Arrange: A room with a small window in its middle, in the open.
    var scene = new Scene(Box(0, 0, 0, 10, 10, 5));
    scene.Room(RoomBox);
    scene.Opening(EnOpeningKind.Window, new LilFaceRect(EnDimension.X, 2, 3, 2, 1, 1));

    // Act.
    var light = scene.Calculate();

    // Assert: No corner is brighter than the brightest cell of the room, though free sky is right behind the walls.
    var brightest = RoomBox.Cells().Max(light.GetCell);
    foreach (var cell in RoomBox.Cells())
      Assert.All(CornersOf(light, cell), value => Assert.True(value <= brightest, $"{cell} has a corner of {value}, brighter than {brightest}."));
  }

  [Fact]
  public void Corners_AgreeWhereNothingIsInBetween()
  {
    // Arrange: Two rooms joined by an arch.
    var light = TwoRooms(EnOpeningKind.Arch).Calculate();

    // Assert: The same values on both sides of the arch and of an open face, so that nothing jumps.
    foreach (var x in new[] { 4, 5 })
    for (var y = 0; y < 2; y++)
    for (var z = 0; z < 2; z++)
      Assert.Equal(light.GetCorner(new LilPoint(x - 1, 3, 2), 1, y, z), light.GetCorner(new LilPoint(x, 3, 2), 0, y, z));
  }

  [Fact]
  public void Corners_JumpAtADoor()
  {
    // Arrange: Two rooms joined by a door.
    var light = TwoRooms(EnOpeningKind.Doorway).Calculate();

    // Assert: The side of the lit room is clearly brighter.
    var (lit, behind) = (light.GetCorner(new LilPoint(4, 3, 2), 1, 1, 0), light.GetCorner(new LilPoint(5, 3, 2), 0, 1, 0));
    Assert.True(lit > 3 * behind, $"{lit} should be far more than {behind}.");
  }

  [Fact]
  public void Corners_AreLaidOutAsDescribed()
  {
    // Arrange: Different sizes along each axis, so that mixed up axes show.
    var scene = TwoRooms(EnOpeningKind.Arch);
    var light = scene.Calculate();
    var (min, size) = (light.Box.Min, light.Box.Size);
    var corners = light.Corners.Span;

    // Assert: X fastest, then Y, then Z, two values per cell along each axis.
    Assert.Equal(light.Box.Volume * 8, corners.Length);
    foreach (var cell in light.Box.Cells())
    for (var i = 0; i < 8; i++)
    {
      var (x, y, z) = (i & 1, i >> 1 & 1, i >> 2);
      var index = 2 * (cell.X - min.X) + x + 2 * size.X * (2 * (cell.Y - min.Y) + y + 2 * size.Y * (2 * (cell.Z - min.Z) + z));
      Assert.True(corners[index] / 255f == light.GetCorner(cell, x, y, z), $"Corner {i} of {cell} differs.");
    }
  }

  #endregion

  #region Groups and general

  [Fact]
  public void Calculate_AnotherBuilding_DoesntChangeAnything()
  {
    // Arrange: A room, alone and next to another one with other windows.
    var window = new LilFaceRect(EnDimension.X, 2, 3, 2, 1, 1);
    var alone = new Scene(Box(0, 0, 0, 16, 10, 5));
    alone.Room(RoomBox);
    alone.Opening(EnOpeningKind.Window, window);
    var both = new Scene(Box(0, 0, 0, 16, 10, 5));
    both.Room(RoomBox);
    both.Opening(EnOpeningKind.Window, window);
    both.Room(Box(9, 1, 1, 14, 6, 4));
    both.Opening(EnOpeningKind.Arch, new LilFaceRect(EnDimension.X, 9, 3, 1, 2, 2));

    // Act.
    var (first, second) = (alone.Calculate(), both.Calculate());

    // Assert: Exactly the same in the first room.
    foreach (var cell in RoomBox.Cells()) Assert.Equal(CornersOf(first, cell), CornersOf(second, cell));
  }

  [Fact]
  public void Calculate_Twice_GivesTheSame()
  {
    // Arrange.
    var scene = TwoRooms(EnOpeningKind.Doorway);

    // Assert.
    Assert.Equal(scene.Calculate().Corners.ToArray(), scene.Calculate().Corners.ToArray());
  }

  [Fact]
  public void Calculate_LongWindingCorridor_FadesToTheEnd()
  {
    // Arrange: One cell wide and 60 long, lit at one end: the slowest case to calculate.
    var scene = new Scene(Box(0, 0, 0, 62, 3, 3));
    scene.Room(Box(1, 1, 1, 61, 2, 2));
    scene.Opening(EnOpeningKind.Arch, new LilFaceRect(EnDimension.X, 1, 1, 1, 1, 1));

    // Act.
    var light = scene.Calculate();

    // Assert: Never brighter farther in, and dark at the end.
    for (var x = 2; x < 61; x++)
      Assert.True(light.GetCell(new LilPoint(x, 1, 1)) <= light.GetCell(new LilPoint(x - 1, 1, 1)), $"Cell {x} should not be brighter than the one before.");
    Assert.Equal(0f, light.GetCell(new LilPoint(60, 1, 1)));
  }

  [Fact]
  public void Calculate_NegativeCoordinates_GiveTheSame()
  {
    // Arrange: The same room at the origin and far on the minus side, across chunks.
    var move = new LilPoint(-37, -21, -6);
    var here = new Scene(Box(0, 0, 0, 10, 10, 5));
    here.Room(RoomBox);
    here.Opening(EnOpeningKind.Window, new LilFaceRect(EnDimension.X, 2, 3, 2, 1, 1));
    var there = new Scene(new LilBox(move, new LilPoint(10, 10, 5)));
    there.Room(new LilBox(new LilPoint(2 + move.X, 2 + move.Y, 1 + move.Z), RoomBox.Size));
    there.Opening(EnOpeningKind.Window, new LilFaceRect(EnDimension.X, 2 + move.X, 3 + move.Y, 2 + move.Z, 1, 1));

    // Assert.
    Assert.Equal(here.Calculate().Corners.ToArray(), there.Calculate().Corners.ToArray());
  }

  [Fact]
  public void Calculate_EmptySpace_HasFreeSkyAndNoValues()
  {
    // Arrange: A space without any cell in use.
    var map = new LilMap { Spaces = [new LilSpace { Id = 1 }] };

    // Act.
    var light = SkyLight.Calculate(map, 1);

    // Assert.
    Assert.False(light.Box.IsValid, "There is no cell to cover.");
    Assert.True(light.Corners.IsEmpty, "There are no values.");
    Assert.Equal(1f, light.GetCell(default));
  }

  [Fact]
  public void Calculate_WrongInput_Throws()
  {
    // Arrange: A map with one live and one removed space.
    var map = new LilMap { Spaces = [new LilSpace { Id = 1 }, new LilSpace { Id = 2, Removed = true }] };

    // Assert: No map, no such space, a removed one, and one that is far too large.
    Assert.Throws<ArgumentNullException>(() => SkyLight.Calculate(null!, 1));
    Assert.Throws<ArgumentOutOfRangeException>(() => SkyLight.Calculate(map, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => SkyLight.Calculate(map, 2));
    Assert.Throws<ArgumentOutOfRangeException>(() => SkyLight.Calculate(map, 3));
    map.Spaces[0].Bounds = Box(-4000, -4000, 0, 4000, 4000, 10);
    Assert.Throws<ArgumentException>(() => SkyLight.Calculate(map, 1));
  }

  [Fact]
  public void Calculate_MissingReferences_Throw()
  {
    // Arrange: One face with an unknown boundary type, one with an unknown opening.
    var type = new Scene(Box(0, 0, 0, 3, 3, 3));
    type.Faces(new LilFaceRect(EnDimension.X, 1, 1, 1, 1, 1), 99);
    var opening = new Scene(Box(0, 0, 0, 3, 3, 3));
    opening.Space.WriteFace(new LilFaceRef(new LilPoint(1, 1, 1), EnDimension.X), new LilFace(Wall, 0, 0, 7));

    // Assert.
    Assert.Throws<InvalidOperationException>(type.Calculate);
    Assert.Throws<InvalidOperationException>(opening.Calculate);
  }

  [Fact]
  public void Calculate_Cancelled_Throws()
  {
    // Arrange.
    using var source = new CancellationTokenSource();
    source.Cancel();

    // Assert.
    Assert.Throws<OperationCanceledException>(() => SkyLight.Calculate(TwoRooms(EnOpeningKind.Arch).Map, 1, source.Token));
  }

  [Fact]
  public void GetCorner_NoSuchCorner_Throws()
  {
    // Arrange.
    var light = TwoRooms(EnOpeningKind.Arch).Calculate();

    // Assert.
    Assert.Throws<ArgumentOutOfRangeException>(() => light.GetCorner(default, 2, 0, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => light.GetCorner(default, 0, -1, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => light.GetCorner(default, 0, 0, 2));
  }

  #endregion

  #region Helpers

  /// <summary>The room of most tests: 4 × 4 × 3 cells.</summary>
  private static readonly LilBox RoomBox = Box(2, 2, 1, 6, 6, 4);

  /// <summary>Box from its minimum corner (inclusive) and its maximum corner (exclusive).</summary>
  private static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) => new(new LilPoint(x0, y0, z0), new LilPoint(x1 - x0, y1 - y0, z1 - z0));

  /// <summary>Light in the middle of <see cref="RoomBox"/> with some openings.</summary>
  private static float Lit(params (EnOpeningKind Kind, LilFaceRect Rect, LilInset Inset)[] openings)
  {
    var scene = new Scene(Box(0, 0, 0, 10, 10, 5));
    scene.Room(RoomBox);
    foreach (var (kind, rect, inset) in openings) scene.Opening(kind, rect, inset);
    return scene.Calculate().GetCell(new LilPoint(3, 3, 2));
  }

  /// <summary>Two rooms side by side along X, the first with a window, with an opening between them at X = 5, Y = 3.</summary>
  private static Scene TwoRooms(EnOpeningKind between)
  {
    var scene = new Scene(Box(0, 0, 0, 11, 7, 5));
    scene.Room(Box(2, 2, 1, 5, 5, 4));
    scene.Room(Box(5, 2, 1, 8, 5, 4));
    scene.Opening(EnOpeningKind.Window, new LilFaceRect(EnDimension.X, 2, 3, 2, 1, 1));
    scene.Opening(between, new LilFaceRect(EnDimension.X, 5, 3, 1, 1, 2));
    return scene;
  }

  /// <summary>The eight corner values of a cell.</summary>
  private static float[] CornersOf(LilSkyLight light, LilPoint cell) =>
    Enumerable.Range(0, 8).Select(i => light.GetCorner(cell, i & 1, i >> 1 & 1, i >> 2)).ToArray();

  /// <summary>A map with one space, written raw, so also maps that no builder makes are covered.</summary>
  private sealed class Scene
  {
    /// <summary>Create a space with empty cells.</summary>
    public Scene(LilBox bounds)
    {
      Space = new LilSpace { Id = 1, Bounds = bounds };
      Map = new LilMap { Spaces = [Space] };
      const EnBoundaryFlags opaque = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight;
      Map.BoundaryTypes.Add(new LilBoundaryType { Id = Wall, Kind = EnBoundaryKind.Wall, Flags = opaque });
      Map.BoundaryTypes.Add(new LilBoundaryType { Id = Slab, Kind = EnBoundaryKind.Slab, Flags = opaque });
      Map.BoundaryTypes.Add(new LilBoundaryType { Id = Glass, Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement });
      Map.BoundaryTypes.Add(new LilBoundaryType { Id = Railing, Kind = EnBoundaryKind.Railing, Flags = EnBoundaryFlags.BlocksMovement });
      Map.BoundaryTypes.Add(new LilBoundaryType { Id = Grating, Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement });
    }

    /// <summary>The map.</summary>
    public LilMap Map { get; }

    /// <summary>Its only space.</summary>
    public LilSpace Space { get; }

    /// <summary>Calculate the light.</summary>
    public LilSkyLight Calculate() => SkyLight.Calculate(Map, 1);

    /// <summary>Put a boundary on some faces.</summary>
    public void Faces(LilFaceRect rect, ushort type) => Space.FillFaces(rect, new LilFace(type, 0, 0, 0));

    /// <summary>Close a box of cells with walls, a floor and a ceiling.</summary>
    public void Room(LilBox box)
    {
      var (min, max, size) = (box.Min, box.Max, box.Size);
      foreach (var x in new[] { min.X, max.X }) Faces(new LilFaceRect(EnDimension.X, x, min.Y, min.Z, size.Y, size.Z), Wall);
      foreach (var y in new[] { min.Y, max.Y }) Faces(new LilFaceRect(EnDimension.Y, y, min.X, min.Z, size.X, size.Z), Wall);
      foreach (var z in new[] { min.Z, max.Z }) Faces(new LilFaceRect(EnDimension.Z, z, min.X, min.Y, size.X, size.Y), Slab);
    }

    /// <summary>Cut an opening.</summary>
    public void Opening(EnOpeningKind kind, LilFaceRect rect, LilInset inset = default)
    {
      var opening = new LilOpening { Id = Map.Openings.Count + 1, SpaceId = 1, Kind = kind, Rect = rect, Inset = inset };
      Map.Openings.Add(opening);
      Space.FillFaces(rect, new LilFace(rect.Axis == EnDimension.Z ? Slab : Wall, 0, 0, opening.Id));
    }
  }

  #endregion
}
