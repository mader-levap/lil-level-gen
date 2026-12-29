using System;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Light;

/// <summary>
/// Turns the calculated light into what consumers get: bytes per cell, and per corner of each cell the average of the cells around it
/// that are joined to that cell with nothing in between.
/// </summary>
internal static class SkyLightValues
{
  /// <summary>Cells around a corner. Bit 0 of a number is X, bit 1 Y, bit 2 Z; set for the cell toward plus.</summary>
  private const int Around = 8;

  /// <summary>Finish the values of a space.</summary>
  /// <param name="grid">The space.</param>
  /// <param name="light">Light per cell of the grid.</param>
  /// <returns>The result.</returns>
  public static LilSkyLight Finish(SkyLightGrid grid, float[] light)
  {
    var size = grid.Box.Size;
    var cells = new byte[size.X * size.Y * size.Z];
    var next = 0;
    for (var z = 0; z < size.Z; z++)
    for (var y = 0; y < size.Y; y++)
    for (var x = 0; x < size.X; x++)
    {
      cells[next++] = ToByte(light[grid.IndexOf(x + SkyLightGrid.Border, y + SkyLightGrid.Border, z + SkyLightGrid.Border)]);
    }
    return new LilSkyLight(grid.Box, cells, Corners(grid, light));
  }

  /// <summary>The values of <see cref="LilSkyLight.Corners"/>.</summary>
  private static byte[] Corners(SkyLightGrid grid, float[] light)
  {
    var size = grid.Box.Size;
    var (width, depth) = (size.X * LilSkyLight.CornersPerAxis, size.Y * LilSkyLight.CornersPerAxis);
    var corners = new byte[width * depth * size.Z * LilSkyLight.CornersPerAxis];
    Span<int> around = stackalloc int[Around];
    Span<int> joined = stackalloc int[Around];

    // Each corner of the grid lies between eight cells, some of them perhaps in the border. (x, y, z) is the cell toward plus.
    for (var z = 0; z <= size.Z; z++)
    for (var y = 0; y <= size.Y; y++)
    for (var x = 0; x <= size.X; x++)
    {
      for (var i = 0; i < Around; i++) around[i] = grid.IndexOf(x + (i & 1), y + (i >> 1 & 1), z + (i >> 2));
      Join(grid, around, joined);
      for (var i = 0; i < Around; i++)
      {
        // The cell's own position without the border, and which of its corners this is.
        var (cellX, cellY, cellZ) = (x + (i & 1) - SkyLightGrid.Border, y + (i >> 1 & 1) - SkyLightGrid.Border, z + (i >> 2) - SkyLightGrid.Border);
        if (cellX < 0 || cellY < 0 || cellZ < 0 || cellX >= size.X || cellY >= size.Y || cellZ >= size.Z) continue;
        var sum = 0f;
        var count = 0;
        for (var other = 0; other < Around; other++)
        {
          if (joined[other] != joined[i]) continue;
          sum += light[around[other]];
          count++;
        }
        var column = cellX * LilSkyLight.CornersPerAxis + 1 - (i & 1);
        var row = cellY * LilSkyLight.CornersPerAxis + 1 - (i >> 1 & 1);
        var layer = cellZ * LilSkyLight.CornersPerAxis + 1 - (i >> 2);
        corners[column + width * (row + depth * layer)] = ToByte(sum / count);
      }
    }
    return corners;
  }

  /// <summary>Find which of the cells around a corner are joined through open faces.</summary>
  /// <param name="grid">The space.</param>
  /// <param name="around">The cells.</param>
  /// <param name="joined">Gets the same number for cells that are joined.</param>
  private static void Join(SkyLightGrid grid, ReadOnlySpan<int> around, Span<int> joined)
  {
    for (var i = 0; i < Around; i++) joined[i] = i;
    for (var axis = 0; axis < grid.Steps.Length; axis++)
    {
      var bit = 1 << axis;
      var isOpen = grid.IsOpen[axis];
      for (var i = 0; i < Around; i++)
      {
        if ((i & bit) == 0 || !isOpen[around[i]]) continue;
        var (from, to) = (joined[i], joined[i ^ bit]);
        if (from == to) continue;
        for (var other = 0; other < Around; other++) if (joined[other] == from) joined[other] = to;
      }
    }
  }

  /// <summary>Convert 0 to 1 to a byte.</summary>
  private static byte ToByte(float value) => (byte)(Math.Clamp(value, 0f, 1f) * byte.MaxValue + 0.5f);
}
