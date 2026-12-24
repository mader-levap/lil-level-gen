using System.Numerics;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Images;

/// <summary>
/// Gaps in walls on a roof or floor that show the slab's band, as a small annex does (<see cref="SmallAnnex"/>): nothing
/// closes them within 3 layers. Each stands beside the same gap closed by a slab, where the band takes the wall's color.
/// </summary>
internal sealed class RoofBandCases : IPicture
{
  /// <inheritdoc/>
  public string Name => "roof-band-cases";

  /// <inheritdoc/>
  public string Description => "Gaps in a parapet and a storey's open corner: a band where nothing closes them above, wall color where something does.";

  /// <summary>A 1 m parapet on the roof of a 4 × 4 house along x = 4 and y = 4, without the given blocks.</summary>
  private static IEnumerable<LilFaceRef> Parapet(params LilFaceRef[] gap) =>
    Enumerable.Range(0, 4).SelectMany(i => new[] { Faces.X(4, i, 0), Faces.Y(i, 4, 0) }).Except(gap);

  /// <summary>The blocks of a straight gap in the parapet, 2 long, and of one around its corner, 1 along each side.</summary>
  private static readonly LilFaceRef[] StraightGap = [Faces.X(4, 1, 0), Faces.X(4, 2, 0)], CornerGap = [Faces.X(4, 3, 0), Faces.Y(3, 4, 0)];

  /// <summary>A 4 × 4 house with a storey above Z = 0 of the given layers, its walls missing at the corner (4, 4), 2 blocks along each side.</summary>
  private static Scene OpenStorey(string name, int layers) =>
    new Scene(name).Add(Faces.HouseWithLowerPart(4, 4, 1, layers, (_, _) => false))
      .Remove(from z in Enumerable.Range(0, layers) from i in new[] { 2, 3 } from face in new[] { Faces.X(4, i, z), Faces.Y(i, 4, z) } select face);

  /// <inheritdoc/>
  public IReadOnlyList<Scene> Scenes() =>
  [
    new Scene("straight").Add(Faces.House(4, 4, 2)).Add(Parapet(StraightGap)),
    new Scene("straight-canopy").Add(Faces.House(4, 4, 2)).Add(Parapet(StraightGap)).Add([Faces.Z(3, 1, 1), Faces.Z(3, 2, 1)]),
    new Scene("corner").Add(Faces.House(4, 4, 2)).Add(Parapet(CornerGap)),
    new Scene("corner-canopy").Add(Faces.House(4, 4, 2)).Add(Parapet(CornerGap)).Add([Faces.Z(3, 3, 1)]),
    OpenStorey("storey4", 4),
    OpenStorey("storey3", 3),
  ];

  /// <inheritdoc/>
  public Sheet Layout(PictureBoxes boxes)
  {
    Figure Band(string scene, string heading, Vector3 center, string why, string band = "Roof") => new(heading, boxes.Now(scene))
    {
      Caption = $"{band} band: {why}", CaptionColor = Palette.Purple, CloseUp = new CloseUp(center, 3),
    };
    Figure Wall(string scene, string heading, Vector3 center, string why) => new(heading, boxes.Now(scene))
    {
      Caption = $"Wall color: {why}", CloseUp = new CloseUp(center, 3),
    };
    var (side, corner) = (new Vector3(4.25f, 2.6f, 0), new Vector3(4.25f, 3.3f, 0));
    return new Sheet("Gaps that now show the roof’s or floor’s band",
      "4 × 4 m houses, walls 0.5 m, slabs 0.4 m thick, seen from outside, with a close-up beside each. " +
      "A missing wall block counts only when something closes it within 3 layers. Drawn from the library’s own boxes and colors.",
      [
        new SheetRow("1. A 2 m gap in a 1 m parapet",
          [Band("straight", "Open above", side, "nothing closes the gap"), Wall("straight-canopy", "Under a canopy", side, "the canopy closes the gap")]),
        new SheetRow("2. A parapet open around the corner, 1 m along each side",
          [Band("corner", "Open above", corner, "nothing closes the gap"), Wall("corner-canopy", "Under a canopy", corner, "the canopy closes the gap")]),
        new SheetRow("3. A storey’s corner open from floor to roof, 2 m along each side",
          [Band("storey4", "4 m high", corner, "the roof is out of reach", "Floor"), Wall("storey3", "3 m high", corner, "the roof closes the gap")]),
      ],
      Palette.SceneLegend());
  }
}
