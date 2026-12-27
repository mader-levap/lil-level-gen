using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Isometric;
using LostInLimbo.LevelGen.Pictures.Isometric.Images;
using LostInLimbo.LevelGen.Pictures.Scenes;
using LostInLimbo.LevelGen.Pictures.TopDown.Images;

namespace LostInLimbo.LevelGen.Pictures.Images;

/// <summary>Every picture the tool can draw, of every kind.</summary>
internal static class PictureCatalog
{
  /// <summary>The pictures, in the order listed.</summary>
  public static readonly IReadOnlyList<IPicture> All =
  [
    new SmallAnnex(), new FillerDirectionEffects(), new RoofBandCases(), new HiddenSidesOfACorner(), new Seams(), new FurnishedRooms(), new LargerRooms(), new LargeRooms(),
  ];

  /// <summary>The picture with a name; null when there is none.</summary>
  public static IPicture? Find(string name) => All.FirstOrDefault(picture => picture.Name == name);

  /// <summary>Draw a picture.</summary>
  public static RenderedSheet Draw(IPicture picture) => SheetRenderer.Render(picture.Layout());

  /// <summary>Draw a picture beside an older version of the library.</summary>
  /// <param name="picture">The picture.</param>
  /// <param name="before">
  /// Boxes of the older version, by scene name. Without <see cref="IScenePicture.ShowsBefore"/> they change nothing.
  /// </param>
  /// <returns>The finished picture.</returns>
  public static RenderedSheet Draw(IScenePicture picture, IReadOnlyDictionary<string, IReadOnlyList<SceneBox>> before) =>
    SheetRenderer.Render(picture.Layout(new PictureBoxes(PictureBoxes.Of(picture), before)));
}
