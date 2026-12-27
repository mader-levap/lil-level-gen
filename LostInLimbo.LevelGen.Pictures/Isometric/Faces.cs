using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Pictures.Isometric;

/// <summary>
/// Shorthands for faces and lists of them. Cells are 1 m and Z is up; a house has its roof on Z = 0 unless said otherwise.
/// </summary>
internal static class Faces
{
  /// <summary>A wall face ⊥X: between the cells x − 1 and x.</summary>
  public static LilFaceRef X(int x, int y, int z) => new(new LilPoint(x, y, z), EnDimension.X);

  /// <summary>A wall face ⊥Y: between the cells y − 1 and y.</summary>
  public static LilFaceRef Y(int x, int y, int z) => new(new LilPoint(x, y, z), EnDimension.Y);

  /// <summary>A slab face ⊥Z: under the cell, between the cells z − 1 and z.</summary>
  public static LilFaceRef Z(int x, int y, int z) => new(new LilPoint(x, y, z), EnDimension.Z);

  /// <summary>A house on the cells from (0, 0): floor, outer walls, and a roof on Z = 0.</summary>
  /// <param name="sizeX">Size along X, cells; at least 1.</param>
  /// <param name="sizeY">Size along Y, cells; at least 1.</param>
  /// <param name="height">Height of the walls, cells; at least 1. The floor lies this far below Z = 0.</param>
  /// <returns>Its faces.</returns>
  /// <exception cref="ArgumentException">A size is too small. Thrown when the faces are enumerated.</exception>
  public static IEnumerable<LilFaceRef> House(int sizeX, int sizeY, int height) =>
    Outline(sizeX, sizeY, height, (_, _) => 0, hasStorey: false);

  /// <summary>
  /// A house with a lower part: the lower part's roof lies on Z = 0, the rest goes on above it, with a floor inside at that
  /// height unless told otherwise.
  /// </summary>
  /// <param name="sizeX">Size along X, cells; at least 1.</param>
  /// <param name="sizeY">Size along Y, cells; at least 1.</param>
  /// <param name="below">Height of the lower part, and of the rest below Z = 0, cells; at least 1.</param>
  /// <param name="above">Height of the rest above Z = 0, cells; not negative.</param>
  /// <param name="isLower">Whether the cell column (x, y) belongs to the lower part.</param>
  /// <param name="hasStorey">Whether the higher part has a floor on Z = 0.</param>
  /// <returns>Its faces.</returns>
  /// <exception cref="ArgumentException">A size or <paramref name="below"/> is too small. Thrown when the faces are enumerated.</exception>
  public static IEnumerable<LilFaceRef> HouseWithLowerPart(int sizeX, int sizeY, int below, int above, Func<int, int, bool> isLower, bool hasStorey = true) =>
    Outline(sizeX, sizeY, below, (x, y) => isLower(x, y) ? 0 : above, hasStorey);

  /// <summary>
  /// The floor, outer walls and roofs of a block whose columns end at the height <paramref name="topOf"/> gives, and with
  /// <paramref name="hasStorey"/> a floor on Z = 0 under the columns that rise above it. Each face once.
  /// </summary>
  private static IEnumerable<LilFaceRef> Outline(int sizeX, int sizeY, int below, Func<int, int, int> topOf, bool hasStorey)
  {
    if (sizeX <= 0 || sizeY <= 0 || below <= 0) throw new ArgumentException($"A house needs a size and height above 0, got {sizeX} × {sizeY} × {below}.");
    // Null outside the block. The loops go one cell past it, for the walls on its far sides.
    int? Top(int x, int y) => x >= 0 && y >= 0 && x < sizeX && y < sizeY ? topOf(x, y) : null;
    bool IsInside(int x, int y, int z) => Top(x, y) is { } top && z >= -below && z < top;
    for (var x = 0; x <= sizeX; x++)
    {
      for (var y = 0; y <= sizeY; y++)
      {
        if (Top(x, y) is { } top)
        {
          yield return Z(x, y, -below);
          yield return Z(x, y, top);
          if (hasStorey && top > 0) yield return Z(x, y, 0);
        }
        var highest = Math.Max(Top(x, y) ?? 0, Math.Max(Top(x - 1, y) ?? 0, Top(x, y - 1) ?? 0));
        for (var z = -below; z < highest; z++)
        {
          if (IsInside(x, y, z) != IsInside(x - 1, y, z)) yield return X(x, y, z);
          if (IsInside(x, y, z) != IsInside(x, y - 1, z)) yield return Y(x, y, z);
        }
      }
    }
  }
}
