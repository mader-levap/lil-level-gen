using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Scenes;

/// <summary>Tests of <see cref="Scene"/> and <see cref="Faces"/>: the boxes the library makes of a scene.</summary>
public sealed class SceneTests
{
  /// <summary>A 2 × 2 × 2 house: 16 wall blocks, 4 floor and 4 roof blocks.</summary>
  private static Scene House() => new Scene("house").Add(Faces.House(2, 2, 2));

  /// <summary>Whether a box has these corners.</summary>
  private static bool IsAt(SceneBox box, Vector3 min, Vector3 max) => (box.Min - min).Length() < 1e-4f && (box.Max - max).Length() < 1e-4f;

  [Fact]
  public void Boxes_House_HasAPanelPerFaceAndFillersUpToTheOuterSides()
  {
    // Act
    var boxes = House().Boxes();

    // Assert: panels are centred on their planes, a wall 0.5 and a slab 0.4 m thick, each in its own finish.
    var panels = boxes.Where(box => box.Kind == EnBoxKind.Panel).ToList();
    Assert.True(panels.Count == 24, $"Expected 24 panels, got {panels.Count}.");
    Assert.True(panels.Single(box => IsAt(box, new Vector3(1.75f, 0, -1), new Vector3(2.25f, 1, 0))).FinishX == PanelType.WallFinish, "A wall has the wall's finish.");
    Assert.True(panels.Single(box => IsAt(box, new Vector3(0, 0, -0.2f), new Vector3(1, 1, 0.2f))).FinishZ == PanelType.SlabTopFinish, "A roof shows its top finish.");
    // Assert: with the fillers the house is one whole block.
    Assert.Contains(boxes, box => box.Kind == EnBoxKind.Filler);
    Assert.True(boxes.Aggregate(new Vector3(9), (low, box) => Vector3.Min(low, box.Min)) is { X: -0.25f, Y: -0.25f }, "The fillers reach the outer sides.");
  }

  [Fact]
  public void Boxes_AskedTwice_AreEqual() => Assert.True(House().Boxes().SequenceEqual(House().Boxes()), "The same scene gives the same boxes.");

  [Fact]
  public void Boxes_SmallAnnex_HasFillersWithWallSidesAndARoofTop()
  {
    // Arrange: a 2 × 2 annex in the corner of a taller house.
    var scene = new Scene("annex").Add(Faces.HouseWithLowerPart(5, 5, 2, 2, (x, y) => x >= 3 && y >= 3));

    // Act
    var corner = scene.Boxes().Single(box => IsAt(box, new Vector3(5, 5, 0), new Vector3(5.25f, 5.25f, 0.2f)));

    // Assert: each axis keeps its own finish.
    Assert.True((corner.Kind, corner.FinishX, corner.FinishY, corner.FinishZ) == (EnBoxKind.Filler, PanelType.WallFinish, PanelType.WallFinish, PanelType.SlabTopFinish), corner.ToString());
  }

  [Fact]
  public void Boxes_Hole_LosesItsPanel()
  {
    // Act
    var boxes = House().Cut(LilFaceRect.FromFace(Faces.X(2, 0, -1)), EnOpeningKind.Hole).Boxes();

    // Assert
    Assert.True(boxes.Count(box => box.Kind == EnBoxKind.Panel) == 23, "Only the holed panel is gone.");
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

    // Assert
    Assert.True(opening.FinishX == finish, $"Expected the finish {finish}, got {opening.FinishX}.");
    Assert.True(Math.Abs(opening.Max.X - opening.Min.X - 0.5f) < 1e-4f, "It is as deep as the wall.");
    Assert.True(opening.IsWithin(new Vector3(2.75f, 1, -2), new Vector3(3.25f, 2, 0)), $"It lies in its faces: {opening}.");
  }

  [Fact]
  public void HouseWithLowerPart_WithoutStorey_LeavesOutTheInnerFloorOnly()
  {
    // Act
    List<LilFaceRef> Of(bool hasStorey) => Faces.HouseWithLowerPart(3, 3, 2, 2, (x, _) => x == 2, hasStorey).ToList();
    var missing = Of(true).Except(Of(false)).ToList();

    // Assert: 2 × 3 cells of the higher part, on the lower roof's height.
    Assert.True(missing.Count == 6 && missing.All(face => face.Axis == EnDimension.Z && face.Cell is { Z: 0, X: < 2 }), string.Join(", ", missing));
    Assert.True(Of(true).Distinct().Count() == Of(true).Count, "No face is listed twice.");
  }

  [Fact]
  public void InvalidScenes_ThrowWithTheSceneOrFace()
  {
    // Assert: each mistake names what is wrong.
    Assert.Contains("already has a panel", Assert.Throws<ArgumentException>(() => House().Add([Faces.Z(0, 0, 0)])).Message);
    Assert.Contains("no panel to remove", Assert.Throws<ArgumentException>(() => House().Remove([Faces.Z(9, 0, 0)])).Message);
    Assert.Contains("no panel at", Assert.Throws<InvalidOperationException>(() => House().Cut(LilFaceRect.FromFace(Faces.X(9, 0, 0)), EnOpeningKind.Window).Boxes()).Message);
    Assert.Contains("is empty", Assert.Throws<InvalidOperationException>(() => new Scene("nothing").Boxes()).Message);
    Assert.Contains("white space", Assert.Throws<ArgumentException>(() => new Scene("two words")).Message);
    Assert.Contains("size and height", Assert.Throws<ArgumentException>(() => Faces.House(0, 2, 2).ToList()).Message);
  }
}
