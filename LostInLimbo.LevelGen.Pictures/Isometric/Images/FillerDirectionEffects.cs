using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Isometric.Images;

/// <summary>
/// Three places where the library once filled and colored walls otherwise than floors and roofs. Given boxes of such an
/// older version, it shows both, with the notches marked in the older one.
/// </summary>
internal sealed class FillerDirectionEffects : IScenePicture
{
  /// <inheritdoc/>
  public string Name => "filler-direction-effects";

  /// <inheritdoc/>
  public string Description => "Wall ends filled like the edges of floors and roofs, and wall color beside gaps (older boxes: before and now).";

  /// <inheritdoc/>
  public bool ShowsBefore => true;

  /// <inheritdoc/>
  public IReadOnlyList<Scene> Scenes() =>
  [
    new Scene("edge").Add(Faces.House(4, 4, 4)).Remove(from x in Enumerable.Range(0, 4) from face in new[] { Faces.Z(x, 3, 0), Faces.Y(x, 4, -1) } select face),
    new Scene("tall-hole").Add(Faces.House(4, 4, 5)).Remove(from y in Enumerable.Range(2, 2) from z in Enumerable.Range(-4, 3) select Faces.X(4, y, z)),
    new Scene("top-hole").Add(Faces.House(4, 4, 5)).Remove([Faces.X(4, 3, -1)]),
  ];

  /// <inheritdoc/>
  public Sheet Layout(PictureBoxes boxes)
  {
    var edge = new CloseUp(new Vector3(4.1f, 3.9f, -0.35f), 2.5f);
    var tall = new CloseUp(new Vector3(4.1f, 3.3f, -2.5f), 1.6f);
    var top = new CloseUp(new Vector3(4.2f, 3.5f, -0.45f), 2.7f);
    var rows = new[]
    {
      Row("1. Roof and side wall missing along a corner, 1 wide × 4 long", "edge", edge,
        "The front wall’s end keeps a notch",
        [
          new Mark(new Vector3(3.75f, 3, 0), new Vector3(4.25f, 4.25f, 0.2f), Palette.Red),
          new Mark(new Vector3(3.75f, 4, -1), new Vector3(4.25f, 4.25f, 0), Palette.Red),
        ],
        "Filled, around the corner too", new Mark(new Vector3(3.75f, 3, -1), new Vector3(4.25f, 4.25f, 0.2f), Palette.Purple)),
      Row("2. A hole 3 high × 2 wide beside a wall, one layer below the roof", "tall-hole", tall,
        "The side wall’s end keeps a notch", [new Mark(new Vector3(4, 3.75f, -4), new Vector3(4.25f, 4.25f, -1), Palette.Red)],
        "Filled, as when the hole touches the roof", new Mark(new Vector3(3.75f, 3.75f, -4), new Vector3(4.25f, 4.25f, -1), Palette.Purple)),
      Row("3. A 1 × 1 hole that touches the roof (fillers in their own colors)", "top-hole", top,
        "The strip above the hole is roof-colored on the wall", [], "The strip takes the wall’s color; its underside stays ceiling", null),
    };
    return new Sheet("Walls filled like floors and roofs, and wall color beside gaps",
      "House of 4 × 4 m, walls 0.5 m, floor and roof 0.4 m thick, seen from outside, with a close-up beside each. Drawn from the library’s own boxes.",
      rows,
      [
        .. Palette.SceneLegend(),
        new LegendEntry("filled at the gap (colored in 1 and 2 only)", Palette.Of(Palette.MarkFinish).Right),
        .. boxes.HasBefore ? [new LegendEntry("notch", "#f4b9b9", Palette.Red)] : Array.Empty<LegendEntry>(),
      ])
    {
      Width = boxes.HasBefore ? 1500 : 800,
    };

    // The older version, when given, with its notches marked, on the left of this one, whose fillers within the region
    // 'filled' are recolored.
    SheetRow Row(string title, string scene, CloseUp closeUp, string beforeCaption, IReadOnlyList<Mark> notches, string nowCaption, Mark? filled)
    {
      var now = boxes.Now(scene)
        .Select(box => filled is not null && box.Kind == EnBoxKind.Filler && box.IsWithin(filled.Min, filled.Max) ? box.WithFinish(Palette.MarkFinish) : box)
        .ToList();
      var nowFigure = new IsometricFigure("Now", now) { Caption = nowCaption, CaptionColor = filled?.Color ?? Palette.Ink, CloseUp = closeUp };
      if (!boxes.HasBefore) return new SheetRow(title, [nowFigure]);
      return new SheetRow(title,
      [
        new IsometricFigure("Before", boxes.Before(scene)) { Caption = beforeCaption, CaptionColor = Palette.Red, Marks = notches, CloseUp = closeUp },
        nowFigure,
      ]);
    }
  }
}
