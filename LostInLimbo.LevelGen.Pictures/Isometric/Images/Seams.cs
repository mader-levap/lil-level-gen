using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Isometric.Images;

/// <summary>
/// Where two looks meet: seams on a floor and on a wall, one piece per block of the border, and the two kinds of threshold that
/// fill the gap under a door.
/// </summary>
internal sealed class Seams : IScenePicture
{
  /// <summary>Colors: two floors, two walls and the ground before a facade.</summary>
  private const string Wood = SceneFinish.FloorColor, Tiles = "#7fa7d6", Plaster = SceneFinish.WallColor, Brick = "#c98a6b", Ground = "#d5d0c4";

  /// <summary>Color of the debug theme's threshold.</summary>
  private const string ThresholdColor = "#7D5A3A";

  /// <summary>Middle of the threshold.</summary>
  private static readonly Vector3 AtDoor = new(1.5f, 2f, 0.4f);

  /// <inheritdoc/>
  public string Name => "seams";

  /// <inheritdoc/>
  public string Description => "Seams where a floor and a wall change their look, and the thresholds of doors.";

  /// <summary>A 4 × 4 floor on Z = 0, wood before y = 2 and tiles from there.</summary>
  private static Scene Floor(string name) => new Scene(name) { ShowsSeams = true }.Add(FloorOf(0, 4))
    .Paint(FloorOf(0, 2), EnFaceSide.B, Wood).Paint(FloorOf(2, 4), EnFaceSide.B, Tiles);

  /// <summary>The floor with a wall over the border and a door in it.</summary>
  private static Scene Door(string name, string? asset) => Floor(name)
    .Add(from x in Enumerable.Range(0, 4) from z in Enumerable.Range(0, 3) select Faces.Y(x, 2, z), PanelType.ThinWall)
    .Cut(new LilFaceRect(EnDimension.Y, 2, 1, 0, 1, 2), EnOpeningKind.Doorway, asset);

  /// <summary>The slabs of a 4 m deep floor from a row to before another.</summary>
  private static IEnumerable<LilFaceRef> FloorOf(int minY, int endY) =>
    from x in Enumerable.Range(0, 4) from y in Enumerable.Range(minY, endY - minY) select Faces.Z(x, y, 0);

  /// <summary>A 3 m high wall on x = 0 from a column to before another.</summary>
  private static IEnumerable<LilFaceRef> WallOf(int minY, int endY) =>
    from y in Enumerable.Range(minY, endY - minY) from z in Enumerable.Range(0, 3) select Faces.X(0, y, z);

  /// <inheritdoc/>
  public IReadOnlyList<Scene> Scenes()
  {
    var ground = (from x in Enumerable.Range(0, 2) from y in Enumerable.Range(0, 5) select Faces.Z(x, y, 0)).ToList();
    return
    [
      Floor("floor").Add([Faces.Y(0, 2, 0)], PanelType.ThinWall),
      new Scene("wall") { ShowsSeams = true }.Add(ground).Add(WallOf(0, 5)).Paint(ground, EnFaceSide.B, Ground)
        .Paint(WallOf(0, 3), EnFaceSide.B, Brick).Paint(WallOf(3, 5), EnFaceSide.B, Plaster)
        .Cut(new LilFaceRect(EnDimension.X, 0, 1, 1, 2, 1), EnOpeningKind.Window),
      Door("own", null),
      Door("floors", SceneCatalog.FloorThresholdDoor),
    ];
  }

  /// <inheritdoc/>
  public Sheet Layout(PictureBoxes boxes)
  {
    // Seams stand out in one color; a threshold keeps its materials, which are the point.
    IReadOnlyList<SceneBox> Marked(string scene) =>
      boxes.Now(scene).Select(box => box.Kind == EnBoxKind.Seam ? box.WithFinish(Palette.MarkFinish) : box).ToList();
    IsometricFigure Threshold(string heading, string scene, string caption) =>
      new(heading, Marked(scene).Where(box => box.Kind != EnBoxKind.Opening).ToList()) { Caption = caption, CloseUp = new CloseUp(AtDoor, 4) };
    return new Sheet("Seams and thresholds where two looks meet",
      "Slabs 0.4 m, facade 0.5 m, inner walls 0.2 m thick. Seams are one piece per block of the border, drawn with the debug theme’s flat strip; " +
      "a real theme brings its own model. Drawn from the library’s own boxes and colors.",
      [
        new SheetRow("1. Seams",
          [
            new IsometricFigure("Two floors", Marked("floor"))
            {
              Caption = "None under the wall, which hides the border there", CloseUp = new CloseUp(new Vector3(1.2f, 2f, 0.2f), 3),
            },
            new IsometricFigure("Two facades", Marked("wall"))
            {
              Caption = "Also beside a window, on the wall around it", CloseUp = new CloseUp(new Vector3(0.25f, 3f, 1.5f), 3),
            },
          ]),
        new SheetRow("2. A threshold fills the 1.5 cm between floor and door (doors hidden to show it)",
          [
            Threshold("In a material of its own", "own", "Divides the floors itself, so no seam"),
            Threshold("Continuing both floors", "floors", "Each half is like the floor on its side; the floors’ seam lies across it"),
          ]),
      ],
      [
        new("seams", Palette.Of(Palette.MarkFinish).Top), new("wood", Palette.Of(SceneFinish.Custom(Wood)).Top), new("tiles", Palette.Of(SceneFinish.Custom(Tiles)).Top),
        new("threshold’s own material", Palette.Of(SceneFinish.Custom(ThresholdColor)).Top),
        new("brick", Palette.Of(SceneFinish.Custom(Brick)).Left), new("plaster", Palette.Of(SceneFinish.Custom(Plaster)).Left),
      ]);
  }
}
