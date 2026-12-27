using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Isometric;

/// <summary>Boxes of a picture's scenes, made by this version of the library and perhaps by an older one.</summary>
/// <param name="now">Boxes by scene name, from this version.</param>
/// <param name="before">The same from the older version, read from a <see cref="BoxFile"/>; null when none was given.</param>
internal sealed class PictureBoxes(IReadOnlyDictionary<string, IReadOnlyList<SceneBox>> now, IReadOnlyDictionary<string, IReadOnlyList<SceneBox>>? before)
{
  /// <summary>The boxes of a picture's scenes, by scene name, made by this version of the library.</summary>
  public static IReadOnlyDictionary<string, IReadOnlyList<SceneBox>> Of(IScenePicture picture) =>
    picture.Scenes().ToDictionary(scene => scene.Name, scene => scene.Boxes());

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
