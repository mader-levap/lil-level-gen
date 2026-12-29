using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// How much light of the sky reaches each cell of one space, 0 (none) to 1 (free sky). Calculated by
/// <see cref="Api.Map.SkyLight"/>, never stored in the map. Immutable, so any number of threads may read it.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="GetCell"/> is for questions about places. <see cref="Corners"/> is for drawing: blending the values of neighboring cells
/// would let light leak through walls, so every cell has a value for each of its eight corners instead. A consumer blends only the
/// eight of the cell a surface lies in. Cells with nothing between them have the same values at the corners they share, so the light
/// changes smoothly from one to the next.
/// </para>
/// </remarks>
public sealed class LilSkyLight
{
  /// <summary>Corner values per cell along each axis.</summary>
  public const int CornersPerAxis = 2;

  /// <summary>Value of the stored bytes that stands for 1.</summary>
  private const float One = byte.MaxValue;

  /// <summary>Values of the cells, X fastest, then Y, then Z.</summary>
  private readonly byte[] _cells;

  /// <summary>Backing array of <see cref="Corners"/>.</summary>
  private readonly byte[] _corners;

  /// <summary>Create from finished values; the arrays are kept, not copied.</summary>
  /// <param name="box">Cells covered; not valid (<c>default</c>) for a space without cells.</param>
  /// <param name="cells">One value per cell, X fastest, then Y, then Z.</param>
  /// <param name="corners">Values as <see cref="Corners"/> describes.</param>
  internal LilSkyLight(LilBox box, byte[] cells, byte[] corners)
  {
    Box = box;
    _cells = cells;
    _corners = corners;
  }

  /// <summary>
  /// The cells covered: the bounds of the space. Everything outside has free sky. Not valid (<c>default</c>) when the space has no cells.
  /// </summary>
  public LilBox Box { get; }

  /// <summary>
  /// Values at the corners of the cells, 0 to 255 for 0 to 1: a block of 2 × 2 × 2 per cell, so twice as many as <see cref="Box"/> has
  /// cells along each axis. X runs fastest, then Y, then Z; the corner of a cell toward plus has the odd index. Ready to be copied into
  /// a 3D texture. Read it within one block only: at a place <c>f</c> (0 to 1) of a cell, that is <c>0.5 + f</c> texels into its block.
  /// </summary>
  public ReadOnlyMemory<byte> Corners => _corners;

  /// <summary>Get the light of a cell.</summary>
  /// <param name="cell">Cell coordinates; any value.</param>
  /// <returns>0 to 1; 1 outside of <see cref="Box"/>, 0 for a solid cell.</returns>
  public float GetCell(LilPoint cell) => Box.Contains(cell) ? _cells[IndexIn(cell, 1, 0, 0, 0)] / One : 1f;

  /// <summary>Get the light at one corner of a cell, as seen from inside of that cell.</summary>
  /// <param name="cell">Cell coordinates; any value.</param>
  /// <param name="x">0 for the corner toward minus X, 1 for plus.</param>
  /// <param name="y">0 for the corner toward minus Y, 1 for plus.</param>
  /// <param name="z">0 for the corner toward minus Z, 1 for plus.</param>
  /// <returns>0 to 1; 1 outside of <see cref="Box"/>.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="x"/>, <paramref name="y"/> or <paramref name="z"/> is not 0 or 1.</exception>
  public float GetCorner(LilPoint cell, int x, int y, int z)
  {
    CheckCorner(x, nameof(x));
    CheckCorner(y, nameof(y));
    CheckCorner(z, nameof(z));
    return Box.Contains(cell) ? _corners[IndexIn(cell, CornersPerAxis, x, y, z)] / One : 1f;
  }

  /// <summary>Index of a value in an array that has the same number of values per cell along each axis.</summary>
  private int IndexIn(LilPoint cell, int perAxis, int x, int y, int z)
  {
    var (min, size) = (Box.Min, Box.Size);
    var column = (cell.X - min.X) * perAxis + x;
    var row = (cell.Y - min.Y) * perAxis + y;
    var layer = (cell.Z - min.Z) * perAxis + z;
    return column + size.X * perAxis * (row + size.Y * perAxis * layer);
  }

  /// <summary>Throw when a number doesn't name a corner.</summary>
  private static void CheckCorner(int value, string paramName)
  {
    if (value is < 0 or >= CornersPerAxis) throw new ArgumentOutOfRangeException(paramName, value, "A corner is 0 or 1 along each axis.");
  }
}
