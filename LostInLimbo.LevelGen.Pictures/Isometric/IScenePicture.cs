using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Images;

namespace LostInLimbo.LevelGen.Pictures.Isometric;

/// <summary>
/// A picture of small scenes put together by hand: the scenes it needs and how they are laid out. The scenes can be saved as a map, and
/// their boxes compared with those of an older library version.
/// </summary>
internal interface IScenePicture : IPicture
{
  /// <summary>
  /// Whether it shows the boxes of an older library version beside this one's when they are given. If not, the command line
  /// refuses them.
  /// </summary>
  bool ShowsBefore => false;

  /// <summary>Build its scenes.</summary>
  /// <returns>The scenes; names are unique.</returns>
  IReadOnlyList<Scene> Scenes();

  /// <summary>Lay it out.</summary>
  /// <param name="boxes">The boxes of its scenes.</param>
  /// <returns>The sheet.</returns>
  Sheet Layout(PictureBoxes boxes);

  /// <inheritdoc/>
  Sheet IPicture.Layout() => Layout(new PictureBoxes(PictureBoxes.Of(this), null));
}
