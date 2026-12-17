using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Pictures;

/// <summary>
/// The colour of a roof's edge on a lower part of a house: up to 4 blocks of free edge it looks like a gap in the higher
/// part's wall and takes the wall's colour.
/// </summary>
internal sealed class SmallAnnex : IPicture
{
  /// <inheritdoc/>
  public string Name => "small-annex";

  /// <inheritdoc/>
  public string Description => "Colour of the roof's edge on an annex with 4 and with 5 blocks of free edge.";

  /// <inheritdoc/>
  public IReadOnlyList<Scene> Scenes() =>
  [
    new Scene("corner4").Add(Faces.HouseWithLowerPart(5, 5, 2, 2, (x, y) => x >= 3 && y >= 3)),
    new Scene("corner5").Add(Faces.HouseWithLowerPart(5, 5, 2, 2, (x, y) => x >= 3 && y >= 2)),
    new Scene("between4").Add(Faces.HouseWithLowerPart(7, 7, 2, 2, (x, y) => x == 6 && y is >= 2 and < 6)),
    new Scene("between5").Add(Faces.HouseWithLowerPart(7, 7, 2, 2, (x, y) => x == 6 && y is >= 1 and < 6)),
  ];

  /// <inheritdoc/>
  public Sheet Layout(PictureBoxes boxes)
  {
    Figure Small(string scene, string heading, Vector3 centre) => new(heading, boxes.Now(scene))
    {
      Caption = "Edge wall-coloured: no roof band", CaptionColour = Palette.Red, CloseUp = new CloseUp(centre, 3),
    };
    Figure Larger(string scene, string heading, Vector3 centre) => new(heading, boxes.Now(scene))
    {
      Caption = "Edge roof-coloured, as on any larger annex", CloseUp = new CloseUp(centre, 3),
    };
    var (corner, side) = (new Vector3(5.25f, 4.3f, 0), new Vector3(7.25f, 5.1f, 0));
    return new Sheet("A very small annex: the edge of its roof takes the wall’s colour",
      "Walls 0.5 m, roofs 0.4 m thick, seen from outside, with a close-up beside each. Drawn from the library’s own boxes and colours.",
      [
        new SheetRow("1. Annex in the corner of a taller house",
          [Small("corner4", "2 × 2 m: free roof edge 2 + 2 = 4 blocks", corner), Larger("corner5", "2 × 3 m: free roof edge 2 + 3 = 5 blocks", corner)]),
        new SheetRow("2. Annex between two taller parts", [Small("between4", "4 blocks long", side), Larger("between5", "5 blocks long", side)]),
      ],
      [new LegendEntry("walls", Palette.Of(PanelType.WallFinish).Left), new LegendEntry("floor and roofs", Palette.Of(PanelType.SlabTopFinish).Right)]);
  }
}
