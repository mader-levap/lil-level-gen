using System.Collections.Generic;
using System.Numerics;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// Pictures of the same size in one image, of which every piece shows one (<see cref="ThmAssets.TextureSets"/>), such as labels of bottles.
/// The image itself belongs to the consumer: the material that names the set says where it is.
/// </summary>
/// <remarks>
/// On a model, the picture lies with its lower left corner at 0, 0 of the texture coordinates, which are in meters, and reaches to
/// <see cref="Size"/>.
/// </remarks>
public sealed record ThmTextureSet
{
  /// <summary>Size of the whole image, to which the places of the pictures refer.</summary>
  public ThmPixelSize Image { get; init; }

  /// <summary>Width and height of each picture on a thing, meters; both greater than 0.</summary>
  public Vector2 Size { get; init; }

  /// <summary>The pictures; not null.</summary>
  public IReadOnlyList<ThmTexture> Textures { get; init; } = [];
}
