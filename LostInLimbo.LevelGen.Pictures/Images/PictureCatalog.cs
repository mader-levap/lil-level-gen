using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Images;

/// <summary>Every picture the tool can draw.</summary>
internal static class PictureCatalog
{
  /// <summary>The pictures, in the order listed.</summary>
  public static readonly IReadOnlyList<IPicture> All =
  [
    new SmallAnnex(), new FillerDirectionEffects(), new RoofBandCases(), new HiddenSidesOfACorner(), new Seams(), new FurnishedRooms(), new LargeRooms(),
  ];

  /// <summary>The picture with a name; null when there is none.</summary>
  public static IPicture? Find(string name) => All.FirstOrDefault(picture => picture.Name == name);

  /// <summary>The boxes of a picture's scenes, by scene name, made by this version of the library.</summary>
  public static IReadOnlyDictionary<string, IReadOnlyList<SceneBox>> BoxesOf(IPicture picture) =>
    picture.Scenes().ToDictionary(scene => scene.Name, scene => scene.Boxes());

  /// <summary>Draw a picture.</summary>
  /// <param name="picture">The picture.</param>
  /// <param name="before">
  /// Boxes of an older library version, by scene name; null for none. Without <see cref="IPicture.ShowsBefore"/> they change
  /// nothing.
  /// </param>
  /// <returns>The finished picture.</returns>
  public static RenderedSheet Draw(IPicture picture, IReadOnlyDictionary<string, IReadOnlyList<SceneBox>>? before = null) =>
    SheetRenderer.Render(picture.Layout(new PictureBoxes(BoxesOf(picture), before)));
}
