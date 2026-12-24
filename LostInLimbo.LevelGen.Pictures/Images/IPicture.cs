using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Images;

/// <summary>One picture: the scenes it needs and how they are laid out. Register it in <see cref="PictureCatalog"/>.</summary>
internal interface IPicture
{
  /// <summary>Unique name on the command line and of the files: lowercase words joined by hyphens.</summary>
  string Name { get; }

  /// <summary>What it shows, one line.</summary>
  string Description { get; }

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
}

/// <summary>Boxes of a picture's scenes, made by this version of the library and perhaps by an older one.</summary>
/// <param name="now">Boxes by scene name, from this version.</param>
/// <param name="before">The same from the older version, read from a <see cref="BoxFile"/>; null when none was given.</param>
internal sealed class PictureBoxes(IReadOnlyDictionary<string, IReadOnlyList<SceneBox>> now, IReadOnlyDictionary<string, IReadOnlyList<SceneBox>>? before)
{
  /// <summary>Whether there are boxes of an older version.</summary>
  public bool HasBefore => before is not null;

  /// <summary>The boxes of a scene from this version.</summary>
  /// <exception cref="ArgumentException">The picture has no scene with this name.</exception>
  public IReadOnlyList<SceneBox> Now(string scene) =>
    now.TryGetValue(scene, out var boxes) ? boxes : throw new ArgumentException($"The picture has no scene '{scene}'.", nameof(scene));

  /// <summary>The boxes of a scene from the older version.</summary>
  /// <exception cref="ArgumentException">The older boxes have no scene with this name, or none were given.</exception>
  public IReadOnlyList<SceneBox> Before(string scene) =>
    before is not null && before.TryGetValue(scene, out var boxes)
      ? boxes
      : throw new ArgumentException($"The older boxes have no scene '{scene}'.", nameof(scene));
}
