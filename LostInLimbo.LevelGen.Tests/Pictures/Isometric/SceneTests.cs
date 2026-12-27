using System.Numerics;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Pictures.Isometric;
using LostInLimbo.LevelGen.Pictures.Scenes;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Pictures.Isometric;

/// <summary>Tests of <see cref="Scene"/> and <see cref="Faces"/>: the boxes the library makes of a scene.</summary>
public sealed class SceneTests
{
  /// <summary>A 2 × 2 × 2 house: 16 wall blocks, 4 floor and 4 roof blocks.</summary>
  private static Scene House() => new Scene("house").Add(Faces.House(2, 2, 2));

  /// <summary>Whether a box has these corners.</summary>
  private static bool IsAt(SceneBox box, Vector3 min, Vector3 max) => (box.Min - min).Length() < 1e-4f && (box.Max - max).Length() < 1e-4f;

  [Fact]
  public void Paint_ColorsOneSideOfItsFaces()
  {
    // Arrange: Two slabs, the top of one painted.
    const string color = "#7fa7d6";
    var scene = new Scene("test").Add([Faces.Z(0, 0, 0), Faces.Z(1, 0, 0)]).Paint([Faces.Z(1, 0, 0)], EnFaceSide.B, color);

    // Act: Its boxes, each slab in two halves.
    var finishes = scene.Boxes().Where(box => box.Kind == EnBoxKind.Panel).Select(box => box.FinishZ).ToList();

    // Assert: Only that half has the color.
    Assert.Equal([SceneFinish.Fundament, SceneFinish.Roof, SceneFinish.Fundament, SceneFinish.Custom(color)], finishes);
  }

  [Fact]
  public void Paint_WithoutAColor_Throws() =>
    // Act/Assert: Only #rrggbb is a color.
    Assert.Throws<ArgumentException>(() => new Scene("test").Paint([Faces.Z(0, 0, 0)], EnFaceSide.B, "blue"));

  [Theory]
  [InlineData(true, null)]
  [InlineData(true, SceneCatalog.FloorThresholdDoor)]
  [InlineData(false, null)]
  public void Seams_AreBoxesOnlyWhereShown(bool isShown, string? door)
  {
    // Arrange: A floor of two colors along y = 1, and a door in a wall across x = 2, whose floor is of one color, with either threshold.
    const string color = "#7fa7d6";
    var floor = (from x in Enumerable.Range(0, 4) from y in Enumerable.Range(0, 2) select Faces.Z(x, y, 0)).ToList();
    var scene = new Scene("test") { ShowsSeams = isShown }.Add(floor).Paint(floor.Where(face => face.Cell.Y == 1), EnFaceSide.B, color)
      .Add([Faces.X(2, 0, 0), Faces.X(2, 0, 1)], PanelType.ThinWall).Cut(new LilFaceRect(EnDimension.X, 2, 0, 0, 1, 2), EnOpeningKind.Doorway, door);

    // Act: Its boxes.
    var boxes = scene.Boxes();
    var (onFloor, below) = (boxes.Where(box => box.Kind == EnBoxKind.Seam).ToList(), boxes.Where(box => box.Kind == EnBoxKind.Threshold).ToList());
    var opening = Assert.Single(boxes, box => box.Kind == EnBoxKind.Opening);

    // Assert: The door stands on the plane, or over its threshold.
    Assert.True(isShown ? opening.Min.Z > 0.2f : opening.Min.Z == 0f, $"The door starts at {opening.Min.Z}.");
    if (!isShown)
    {
      Assert.Empty(onFloor);
      Assert.Empty(below);
      return;
    }

    // Assert: Four seams on the floor's border, each half on its own floor in that floor's color.
    Assert.True(onFloor.Count == 8, $"{onFloor.Count} halves of seams.");
    Assert.All(onFloor, box => Assert.True(MathF.Abs(box.Min.Z - 0.2f) < SceneBox.Tolerance, $"{box} should lie on the floor."));
    Assert.All(onFloor, box => Assert.Equal(box.Min.Y > 1f - SceneBox.Tolerance ? SceneFinish.Custom(color) : SceneFinish.Roof, box.FinishZ));
    // Assert: The threshold fills the wall's thickness from the floor to the door: one box in its own color, or halves in the floor's.
    Assert.True(below.Count == (door is null ? 1 : 2), $"{below.Count} parts of thresholds.");
    Assert.All(below, box => Assert.Equal(door is null ? SceneFinish.Custom("#7D5A3A") : SceneFinish.Roof, box.FinishZ));
    Assert.True(MathF.Abs(below.Min(box => box.Min.X) - 1.9f) < SceneBox.Tolerance && MathF.Abs(below.Max(box => box.Max.X) - 2.1f) < SceneBox.Tolerance,
      "The threshold should be as deep as the wall.");
    Assert.All(below, box => Assert.True(MathF.Abs(box.Min.Z - 0.2f) < SceneBox.Tolerance && MathF.Abs(box.Max.Z - opening.Min.Z) < SceneBox.Tolerance, $"{box} should fill the gap."));
  }

  [Fact]
  public void ThresholdBetweenTwoFloors_HasTheirSeamAcross()
  {
    // Arrange: Two floors that meet under a door whose threshold continues them.
    const string color = "#7fa7d6";
    var scene = new Scene("test") { ShowsSeams = true }.Add([Faces.Z(0, 0, 0), Faces.Z(0, 1, 0)]).Paint([Faces.Z(0, 1, 0)], EnFaceSide.B, color)
      .Add([Faces.Y(0, 1, 0), Faces.Y(0, 1, 1)], PanelType.ThinWall).Cut(new LilFaceRect(EnDimension.Y, 1, 0, 0, 1, 2), EnOpeningKind.Doorway, SceneCatalog.FloorThresholdDoor);

    // Act: Its boxes.
    var boxes = scene.Boxes();

    // Assert: The threshold's halves are like the floors on their sides, and a seam of two halves lies on top of them.
    string Side(SceneBox box) => box.Min.Y > 1f - SceneBox.Tolerance ? SceneFinish.Custom(color) : SceneFinish.Roof;
    var threshold = boxes.Where(box => box.Kind == EnBoxKind.Threshold).ToList();
    var seam = boxes.Where(box => box.Kind == EnBoxKind.Seam).ToList();
    Assert.Equal((2, 2), (threshold.Count, seam.Count));
    Assert.All(threshold.Concat(seam), box => Assert.Equal(Side(box), box.FinishZ));
    Assert.All(seam, box => Assert.True(MathF.Abs(box.Min.Z - threshold[0].Max.Z) < SceneBox.Tolerance, $"{box} should lie on the threshold."));
  }

  [Fact]
  public void Boxes_House_HasAPanelPerFace_TwoForTheFloor_AndFillersUpToTheOuterSides()
  {
    // Act: The boxes of the house.
    var boxes = House().Boxes();

    // Assert: Panels are centered on their planes, a wall 0.5 and a slab 0.4 m thick, each in its own finish; a slab, whose
    // sides always differ, in two halves: 16 walls, 2 × 4 roof and 2 × 4 floor boxes.
    var panels = boxes.Where(box => box.Kind == EnBoxKind.Panel).ToList();
    Assert.True(panels.Count == 32, $"Expected 32 panel boxes, got {panels.Count}.");
    Assert.True(panels.Single(box => IsAt(box, new Vector3(0, 0, -2.2f), new Vector3(1, 1, -2))).FinishZ == SceneFinish.Fundament,
      "The floor's bottom half is the fundament.");
    Assert.True(panels.Single(box => IsAt(box, new Vector3(0, 0, -2), new Vector3(1, 1, -1.8f))).FinishZ == SceneFinish.Floor,
      "The floor's top half is floor.");
    Assert.True(panels.Single(box => IsAt(box, new Vector3(1.75f, 0, -1), new Vector3(2.25f, 1, 0))).FinishX == SceneFinish.Wall,
      "A wall has the wall's finish.");
    Assert.True(panels.Single(box => IsAt(box, new Vector3(0, 0, -0.2f), new Vector3(1, 1, 0))).FinishZ == SceneFinish.Ceiling,
      "The roof's bottom half is ceiling.");
    Assert.True(panels.Single(box => IsAt(box, new Vector3(0, 0, 0), new Vector3(1, 1, 0.2f))).FinishZ == SceneFinish.Roof, "The roof's top half is roof.");
    // Assert: With the fillers the house is one whole block.
    Assert.Contains(boxes, box => box.Kind == EnBoxKind.Filler);
    Assert.True(boxes.Aggregate(new Vector3(9), (low, box) => Vector3.Min(low, box.Min)) is { X: -0.25f, Y: -0.25f }, "The fillers reach the outer sides.");
  }

  [Fact]
  public void Boxes_House_HaveTheirHiddenSidesAlongTheScenesAxes()
  {
    // Arrange: Without its roof, so that walls show their tops.
    var scene = House().Remove(from x in Enumerable.Range(0, 2) from y in Enumerable.Range(0, 2) select Faces.Z(x, y, 0));

    // Act: The panels of the scene.
    var panels = scene.Boxes().Where(box => box.Kind == EnBoxKind.Panel).ToList();
    void AssertSides(EnPieceSides expected, Vector3 min, Vector3 max, string what)
    {
      var box = panels.Single(panel => IsAt(panel, min, max));
      Assert.True(box.HiddenSides == expected, $"{what}: hidden {box.HiddenSides}, expected {expected}.");
    }

    // Assert: A wall block shows its large sides and its top; the floor's top half only its top.
    AssertSides(EnPieceSides.MinY | EnPieceSides.MaxY | EnPieceSides.MinZ, new Vector3(1.75f, 0, -1), new Vector3(2.25f, 1, 0), "Wall toward X");
    AssertSides(EnPieceSides.MinX | EnPieceSides.MaxX | EnPieceSides.MinZ, new Vector3(0, 1.75f, -1), new Vector3(1, 2.25f, 0), "Wall toward Y");
    AssertSides(EnPieceSides.All & ~EnPieceSides.MaxZ, new Vector3(0, 0, -2), new Vector3(1, 1, -1.8f), "Upper half of the floor");
    AssertSides(EnPieceSides.All & ~EnPieceSides.MinZ, new Vector3(0, 0, -2.2f), new Vector3(1, 1, -2), "Lower half of the floor");
    // Assert: Both halves belong to one piece.
    Assert.True(panels.GroupBy(box => box.Piece).Count(piece => piece.Count() == 2) == 4, "Each of the 4 floor blocks is one piece.");
  }

  [Fact]
  public void Boxes_SlabWithAnOutsideBottom_HasTwoHalvesInTheirSidesFinishes()
  {
    // Arrange: A 1 × 1 canopy over the house's roof; the cells under it are outside.
    var scene = House().Add([Faces.Z(0, 0, 1)]);

    // Act: The panels of the scene.
    var panels = scene.Boxes().Where(box => box.Kind == EnBoxKind.Panel).ToList();

    // Assert: The canopy's half below its plane shows its bottom (outside: fundament), the half above its top (roof).
    var below = panels.Single(box => IsAt(box, new Vector3(0, 0, 0.8f), new Vector3(1, 1, 1)));
    var above = panels.Single(box => IsAt(box, new Vector3(0, 0, 1), new Vector3(1, 1, 1.2f)));
    Assert.True((below.FinishX, below.FinishY, below.FinishZ) == (SceneFinish.Fundament, SceneFinish.Fundament, SceneFinish.Fundament), below.ToString());
    Assert.True((above.FinishX, above.FinishY, above.FinishZ) == (SceneFinish.Roof, SceneFinish.Roof, SceneFinish.Roof), above.ToString());
    // Assert: The walls, the same on both sides, stay one box each.
    Assert.Single(panels, box => IsAt(box, new Vector3(1.75f, 0, -1), new Vector3(2.25f, 1, 0)));
  }

  [Fact]
  public void Boxes_AskedTwice_AreEqual() =>
    // Act/Assert: Two houses built the same way have equal boxes in the same order.
    Assert.True(House().Boxes().SequenceEqual(House().Boxes()), "The same scene gives the same boxes.");

  [Fact]
  public void Boxes_SmallAnnex_HasARoofBand()
  {
    // Arrange: A 2 × 2 annex in the corner of a taller house.
    var scene = new Scene("annex").Add(Faces.HouseWithLowerPart(5, 5, 2, 2, (x, y) => x >= 3 && y >= 3));

    // Act: The filler at the annex's outer corner, in the upper half of its roof.
    var corner = scene.Boxes().Single(box => IsAt(box, new Vector3(5, 5, 0), new Vector3(5.25f, 5.25f, 0.2f)));

    // Assert: The corner of the roof's edge is roof-colored all round.
    Assert.True((corner.Kind, corner.FinishX, corner.FinishY, corner.FinishZ) == (EnBoxKind.Filler, SceneFinish.Roof, SceneFinish.Roof, SceneFinish.Roof),
      corner.ToString());
  }

  [Fact]
  public void Boxes_CornerOpenUnderTheRoof_HasFillersWithWallSidesAndARoofBottom()
  {
    // Arrange: A 5 × 5 house whose top layer of walls is missing at one corner, 2 blocks along each side.
    var open = new[] { 3, 4 }.SelectMany(i => new[] { Faces.X(5, i, -1), Faces.Y(i, 5, -1) });
    var scene = new Scene("open-corner").Add(Faces.House(5, 5, 2)).Remove(open);

    // Act: The filler at the open corner, in the lower half of the roof.
    var corner = scene.Boxes().Single(box => IsAt(box, new Vector3(5, 5, -0.2f), new Vector3(5.25f, 5.25f, 0)));

    // Assert: Each axis keeps its own finish: the walls go on in the gap, the roof over it.
    Assert.True((corner.Kind, corner.FinishX, corner.FinishY, corner.FinishZ) == (EnBoxKind.Filler, SceneFinish.Wall, SceneFinish.Wall, SceneFinish.Ceiling),
      corner.ToString());
  }

  [Fact]
  public void Boxes_Hole_LosesItsPanel()
  {
    // Act: Cut a hole of one face into a wall.
    var boxes = House().Cut(LilFaceRect.FromFace(Faces.X(2, 0, -1)), EnOpeningKind.Hole).Boxes();

    // Assert: One panel fewer, and nothing in its place.
    Assert.True(boxes.Count(box => box.Kind == EnBoxKind.Panel) == 31, "Only the holed panel is gone (slabs in two halves).");
    Assert.DoesNotContain(boxes, box => box.Kind == EnBoxKind.Opening);
  }

  [Theory]
  [InlineData(EnOpeningKind.Doorway, "door")]
  [InlineData(EnOpeningKind.Window, "window")]
  public void Boxes_DoorOrWindow_IsOneBoxAsDeepAsTheWall(EnOpeningKind kind, string finish)
  {
    // Act: 1 wide and 2 high, in the middle of a wall 3 long.
    var scene = new Scene("house").Add(Faces.House(3, 3, 2)).Cut(new LilFaceRect(EnDimension.X, 3, 1, -2, 1, 2), kind);
    var opening = Assert.Single(scene.Boxes(), box => box.Kind == EnBoxKind.Opening);

    // Assert: A box with the kind's finish, as deep as the wall and within the cut faces.
    Assert.True(opening.FinishX == finish, $"Expected the finish {finish}, got {opening.FinishX}.");
    Assert.True(Math.Abs(opening.Max.X - opening.Min.X - 0.5f) < 1e-4f, "It is as deep as the wall.");
    Assert.True(opening.IsWithin(new Vector3(2.75f, 1, -2), new Vector3(3.25f, 2, 0)), $"It lies in its faces: {opening}.");
  }

  [Fact]
  public void HouseWithLowerPart_WithoutStorey_LeavesOutTheInnerFloorOnly()
  {
    // Act: The faces that are missing without the storey.
    List<LilFaceRef> Of(bool hasStorey) => Faces.HouseWithLowerPart(3, 3, 2, 2, (x, _) => x == 2, hasStorey).ToList();
    var missing = Of(true).Except(Of(false)).ToList();

    // Assert: 2 × 3 cells of the higher part, on the lower roof's height.
    Assert.True(missing.Count == 6 && missing.All(face => face.Axis == EnDimension.Z && face.Cell is { Z: 0, X: < 2 }), string.Join(", ", missing));
    Assert.True(Of(true).Distinct().Count() == Of(true).Count, "No face is listed twice.");
  }

  [Fact]
  public void BuildMap_ThreeScenes_SetsThemInARowWithTheGapBetween()
  {
    // Arrange: Houses 2 and 3 cells long along X, the last with a window, which must move with it.
    var window = new LilFaceRect(EnDimension.Y, 0, 1, -2, 1, 2);
    Scene[] scenes = [House(), new Scene("long").Add(Faces.House(3, 2, 2)), new Scene("windowed").Add(Faces.House(2, 2, 2)).Cut(window, EnOpeningKind.Window)];

    // Act: Build one map of the three, 5 cells apart.
    var map = Scene.BuildMap(scenes, 5);

    // Assert: Outer walls at x = 0 and 2, then 7 and 10, then 15 and 17: 5 empty cells between houses.
    var walls = map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces && piece.Source.Rect!.Value.Axis == EnDimension.X)
      .Select(piece => piece.Source.Rect!.Value.Plane).Distinct().Order().ToList();
    Assert.True(walls.SequenceEqual([0, 2, 7, 10, 15, 17]), $"Wall planes: {string.Join(", ", walls)}.");
    // Assert: The window moved by 15 along X with its house.
    var opening = Assert.Single(map.Openings);
    Assert.True(opening.Rect == window with { MinU = window.MinU + 15 }, $"The window is at {opening.Rect}.");
  }

  [Fact]
  public void BuildMap_TwoScenes_EachHasItsOwnAreaAroundIt()
  {
    // Act: Houses at x 0..2 and 12..14.
    var map = Scene.BuildMap([House(), House()], 10);
    var space = map.Spaces[0];

    // Assert: Two areas; each owns the cells of its house and 2 around, the cells between stay free.
    Assert.True(map.Areas.Count == 2, $"Expected 2 areas, got {map.Areas.Count}.");
    var (first, second) = (space.GetOwner(new LilPoint(0, 0, -1)), space.GetOwner(new LilPoint(12, 0, -1)));
    Assert.True(first != 0 && second != 0 && first != second, $"The houses have areas {first} and {second}.");
    Assert.True(space.GetOwner(new LilPoint(4, 0, -1)) == first && space.GetOwner(new LilPoint(10, 0, -1)) == second,
      "Each area reaches 2 cells past its walls.");
    Assert.True(space.GetOwner(new LilPoint(7, 0, -1)) == 0, "A cell between the margins is free.");
  }

  [Fact]
  public void BuildMap_OneScene_MakesTheSameBoxesAsTheScene()
  {
    // Act: Build the map of one house.
    var map = Scene.BuildMap([House()], 10);

    // Assert: Boxes builds the same map.
    Assert.True(Scene.BoxesOf(map).SequenceEqual(House().Boxes()), "The map's boxes differ from the scene's.");
    Assert.True(map.Pieces.Min(piece => piece.Position.X) < 0, "A single scene isn't moved.");
  }

  [Fact]
  public void BuildMap_WrittenAndRead_KeepsItsPieces()
  {
    // Arrange: A map of two houses.
    var map = Scene.BuildMap([House(), House()], 10);
    using var stream = new MemoryStream();

    // Act: As the map command saves it and the editor reads it.
    LevelGenWorldSerializer.Write(new LilWorld { Map = map }, stream);
    stream.Position = 0;
    var read = LevelGenWorldSerializer.Read(stream).Map;

    // Assert: There are pieces, and each comes back unchanged and in order.
    Assert.NotEmpty(map.Pieces);
    DeepAssert.Equal(map.Pieces, read.Pieces);
  }

  [Fact]
  public void BuildMap_InvalidInput_Throws()
  {
    // Act/Assert: Each mistake names what is wrong.
    Assert.Contains("needs a scene", Assert.Throws<ArgumentException>(() => Scene.BuildMap([], 10)).Message);
    var negative = Assert.Throws<ArgumentOutOfRangeException>(() => Scene.BuildMap([House()], -1));
    Assert.Equal("gap", negative.ParamName);
    Assert.Contains("at least 0", negative.Message); // one scene needs no gap
    Assert.Contains($"at least {Scene.MinGap}", Assert.Throws<ArgumentOutOfRangeException>(() => Scene.BuildMap([House(), House()], Scene.MinGap - 1)).Message);
    Assert.Contains("'nothing' is empty", Assert.Throws<InvalidOperationException>(() => Scene.BuildMap([House(), new Scene("nothing")], 10)).Message);
  }

  /// <summary>Finish keys of a face's minus and plus side, as "A / B".</summary>
  private static string FinishesOf(LilMap map, LilFaceRef face)
  {
    var look = map.Spaces[0].GetFace(face);
    return $"{map.Strings[map.Finishes[look.FinishA].Key]} / {map.Strings[map.Finishes[look.FinishB].Key]}";
  }

  /// <summary>The finishes "A / B" by name: "wall", "floor", "ceiling", "roof" or "fundament".</summary>
  private static string Named(string minus, string plus)
  {
    static string Of(string name) => name switch
    {
      "wall" => SceneFinish.Wall, "floor" => SceneFinish.Floor, "ceiling" => SceneFinish.Ceiling, "roof" => SceneFinish.Roof,
      "fundament" => SceneFinish.Fundament, _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such finish."),
    };
    return $"{Of(minus)} / {Of(plus)}";
  }

  [Theory]
  [InlineData("outer wall", "X", 0, 1, -1, "wall", "wall")]
  [InlineData("ground floor, outside below", "Z", 1, 1, -2, "fundament", "floor")]
  [InlineData("upper floor", "Z", 0, 1, 0, "ceiling", "floor")]
  [InlineData("high roof", "Z", 0, 1, 2, "ceiling", "roof")]
  [InlineData("lower roof", "Z", 2, 1, 0, "ceiling", "roof")]
  [InlineData("wall above the lower roof", "X", 2, 1, 0, "wall", "wall")]
  public void BuildMap_ClosedHouse_FinishesEachSideByWhatLiesThere(string what, string axis, int x, int y, int z, string minus, string plus)
  {
    // Arrange: 3 × 3, 2 storeys; the column x = 2 is 1 storey lower.
    var scene = new Scene("house").Add(Faces.HouseWithLowerPart(3, 3, 2, 2, (column, _) => column == 2));

    // Act: The finishes of the face.
    var finishes = FinishesOf(Scene.BuildMap([scene], 0), new LilFaceRef(new LilPoint(x, y, z), Enum.Parse<EnDimension>(axis)));

    // Assert: Each side has the finish of what lies there.
    Assert.True(finishes == Named(minus, plus), $"The {what} has {finishes}.");
  }

  [Fact]
  public void BuildMap_RemovedPanel_KeepsTheInsideInside()
  {
    // Act: A wall block taken out of a closed house.
    var map = Scene.BuildMap([House().Remove([Faces.X(2, 0, -1)])], 0);

    // Assert: The house is still inside, so the roof above the hole keeps a ceiling below.
    Assert.True(FinishesOf(map, Faces.Z(1, 0, 0)) == Named("ceiling", "roof"), FinishesOf(map, Faces.Z(1, 0, 0)));
  }

  [Fact]
  public void BuildMap_OpenShape_IsAllOutside()
  {
    // Act: A lone wall and a lone slab enclose nothing.
    var map = Scene.BuildMap([new Scene("open").Add([Faces.X(0, 0, 0), Faces.Z(3, 0, 0)])], 0);

    // Assert: The slab has outside below and above it, like a canopy: fundament and roof.
    Assert.True(FinishesOf(map, Faces.X(0, 0, 0)) == Named("wall", "wall"), FinishesOf(map, Faces.X(0, 0, 0)));
    Assert.True(FinishesOf(map, Faces.Z(3, 0, 0)) == Named("fundament", "roof"), FinishesOf(map, Faces.Z(3, 0, 0)));
  }

  [Fact]
  public void BuildWorld_WrittenAndRead_HasEverythingNeededToDrawIt()
  {
    // Arrange: A door that only the scenes' catalog has, and a painted floor.
    const string color = "#7fa7d6";
    var scene = House().Add([Faces.X(1, 0, 0), Faces.X(1, 0, 1)], PanelType.ThinWall)
      .Cut(new LilFaceRect(EnDimension.X, 1, 0, 0, 1, 2), EnOpeningKind.Doorway, SceneCatalog.FloorThresholdDoor)
      .Paint([Faces.Z(0, 0, 0)], EnFaceSide.B, color);
    using var stream = new MemoryStream();

    // Act: As the map command saves it and the editor reads it.
    LevelGenWorldSerializer.Write(Scene.BuildWorld([scene], 0), stream);
    stream.Position = 0;
    var world = LevelGenWorldSerializer.Read(stream);

    // Assert: The catalog is valid and has every piece's asset.
    Assert.NotNull(world.Meta.Catalog);
    var assets = world.Meta.Catalog.Assets;
    var issues = ThemeCatalogValidation.Validate(world.Meta.Catalog).Issues;
    Assert.True(issues.Count == 0, $"Catalog: {string.Join("; ", issues)}.");
    var pieceKeys = world.Map.Pieces.Select(piece => world.Map.Strings[piece.AssetKey]).Distinct().ToList();
    Assert.Contains(SceneCatalog.FloorThresholdDoor, pieceKeys);
    Assert.True(pieceKeys.All(assets.Assets.ContainsKey), $"Piece keys: {string.Join(", ", pieceKeys)}.");

    // Assert: Every finish is a material in its color.
    var finishes = world.Map.Finishes.Skip(1).Select(finish => world.Map.Strings[finish.Key]).ToList();
    Assert.Contains(SceneFinish.Custom(color), finishes);
    Assert.All(finishes, finish => Assert.Equal(finish, SceneFinish.Custom(assets.Materials[finish].Params[DebugMaterials.ColorParam])));
  }

  [Fact]
  public void BuildMap_UsesOnlyKeysTheEditorDraws()
  {
    // Arrange: Every panel type, fillers, a door and a window.
    var scene = new Scene("all").Add(Faces.HouseWithLowerPart(4, 3, 2, 2, (x, _) => x == 3)).Add([Faces.Y(1, 1, -2), Faces.Y(1, 1, -1)], PanelType.ThinWall)
      .Cut(new LilFaceRect(EnDimension.X, 0, 1, -2, 1, 2), EnOpeningKind.Doorway).Cut(LilFaceRect.FromFace(Faces.Y(1, 0, -1)), EnOpeningKind.Window);

    // Act: Build the map.
    var map = Scene.BuildMap([scene], 0);

    // Assert: The keys of the placeholder room and realizer, and custom finishes, which get a material each when saved.
    string[] faceKeys = [DebugKeys.Wall, DebugKeys.ThickWall, DebugKeys.Slab];
    string[] finishKeys = [SceneFinish.Wall, SceneFinish.Floor, SceneFinish.Ceiling, SceneFinish.Roof, SceneFinish.Fundament];
    string[] otherKeys =
      [DebugKeys.Filler, DebugKeys.HalfPanel, DebugKeys.FillPanel, DebugKeys.Door, DebugKeys.DoorBack, DebugKeys.DoorLining, DebugKeys.DoorLeaf, DebugKeys.Window,
       DebugKeys.ThresholdSeam];
    var pieceKeys = map.Pieces.Select(piece => map.Strings[piece.AssetKey]).Distinct().ToList();
    Assert.True(pieceKeys.All(key => faceKeys.Contains(key) || otherKeys.Contains(key)), $"Piece keys: {string.Join(", ", pieceKeys)}.");
    Assert.True(faceKeys.All(pieceKeys.Contains), $"Every panel type is drawn: {string.Join(", ", pieceKeys)}.");
    var finishes = map.Finishes.Skip(1).Select(finish => map.Strings[finish.Key]).ToList();
    Assert.True(finishes.All(finishKeys.Contains) && finishKeys.All(finishes.Contains), $"Finishes: {string.Join(", ", finishes)}.");
    Assert.True(finishes.All(finish => SceneFinish.TryParse(finish, out _)), "Each finish is a custom color.");
  }

  [Fact]
  public void InvalidScenes_ThrowWithTheSceneOrFace()
  {
    // Act/Assert: Each mistake names what is wrong.
    Assert.Contains("already has a panel", Assert.Throws<ArgumentException>(() => House().Add([Faces.Z(0, 0, 0)])).Message);
    Assert.Contains("for slabs", Assert.Throws<ArgumentException>(() => new Scene("wall").Add([Faces.X(0, 0, 0)], PanelType.Slab)).Message);
    Assert.Contains("for walls", Assert.Throws<ArgumentException>(() => new Scene("slab").Add([Faces.Z(0, 0, 0)], PanelType.Wall)).Message);
    Assert.Contains("no panel to remove", Assert.Throws<ArgumentException>(() => House().Remove([Faces.Z(9, 0, 0)])).Message);
    Assert.Contains("no panel at",
      Assert.Throws<InvalidOperationException>(() => House().Cut(LilFaceRect.FromFace(Faces.X(9, 0, 0)), EnOpeningKind.Window).Boxes()).Message);
    Assert.Contains("is empty", Assert.Throws<InvalidOperationException>(() => new Scene("nothing").Boxes()).Message);
    Assert.Contains("white space", Assert.Throws<ArgumentException>(() => new Scene("two words")).Message);
    Assert.Contains("size and height", Assert.Throws<ArgumentException>(() => Faces.House(0, 2, 2).ToList()).Message);
  }
}
