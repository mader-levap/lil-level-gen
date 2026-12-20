using System.Numerics;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Images;

/// <summary>
/// The colour of a roof's edge on a lower part of a house: roof-coloured however short its free edge is, since nothing
/// closes it above; only where walls are missing under a roof, the same corner takes the wall's colour.
/// </summary>
internal sealed class SmallAnnex : IPicture
{
  /// <inheritdoc/>
  public string Name => "small-annex";

  /// <inheritdoc/>
  public string Description => "Colour of the roof's edge on annexes with 4 and 5 blocks of free edge, and of a corner open under a roof.";

  /// <summary>The walls of the corner x ≥ 3, y ≥ 3 of a 5 × 5 house on the layers of its upper storey.</summary>
  private static IEnumerable<LilFaceRef> OpenCorner() =>
    from z in Enumerable.Range(0, 2) from i in new[] { 3, 4 } from face in new[] { Faces.X(5, i, z), Faces.Y(i, 5, z) } select face;

  /// <inheritdoc/>
  public IReadOnlyList<Scene> Scenes() =>
  [
    new Scene("corner4").Add(Faces.HouseWithLowerPart(5, 5, 2, 2, (x, y) => x >= 3 && y >= 3)),
    new Scene("corner5").Add(Faces.HouseWithLowerPart(5, 5, 2, 2, (x, y) => x >= 3 && y >= 2)),
    new Scene("between4").Add(Faces.HouseWithLowerPart(7, 7, 2, 2, (x, y) => x == 6 && y is >= 2 and < 6)),
    new Scene("between5").Add(Faces.HouseWithLowerPart(7, 7, 2, 2, (x, y) => x == 6 && y is >= 1 and < 6)),
    new Scene("open-corner").Add(Faces.HouseWithLowerPart(5, 5, 2, 2, (_, _) => false)).Remove(OpenCorner()),
  ];

  /// <inheritdoc/>
  public Sheet Layout(PictureBoxes boxes)
  {
    Figure Annex(string scene, string heading, Vector3 centre) => new(heading, boxes.Now(scene))
    {
      Caption = "Edge roof-coloured: open to the sky above", CloseUp = new CloseUp(centre, 3),
    };
    var (corner, side) = (new Vector3(5.25f, 4.3f, 0), new Vector3(7.25f, 5.1f, 0));
    var open = new Figure("The same 2 × 2 m corner, walls missing under the roof", boxes.Now("open-corner"))
    {
      Caption = "Edge wall-coloured: the roof closes the gap", CaptionColour = Palette.Red, CloseUp = new CloseUp(corner, 3),
    };
    return new Sheet("A small annex has a roof band like a larger one",
      "Walls 0.5 m, roofs 0.4 m thick, seen from outside, with a close-up beside each. Drawn from the library’s own boxes and colours.",
      [
        new SheetRow("1. Annex in the corner of a taller house",
          [Annex("corner4", "2 × 2 m: free roof edge 2 + 2 = 4 blocks", corner), Annex("corner5", "2 × 3 m: free roof edge 2 + 3 = 5 blocks", corner)]),
        new SheetRow("2. Annex between two taller parts", [Annex("between4", "4 blocks long", side), Annex("between5", "5 blocks long", side)]),
        new SheetRow("3. A gap in the wall instead", [open]),
      ],
      Palette.SceneLegend());
  }
}
