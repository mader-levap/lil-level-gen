using System;
using System.Collections.Generic;
using System.Threading;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Light;

/// <summary>
/// Spreads the light of the sky from the cells that have it into all others, one group of joined cells after the other.
/// </summary>
/// <remarks>
/// A cell's light is the average over its six faces: what comes from the neighbor where light passes, and the cell's own light, less
/// <see cref="Swallowed"/>, where it doesn't. That is one linear equation per cell, solved by going over the cells again and again
/// (Gauss-Seidel with over-relaxation). Each group is solved on its own from zero and stops on its own, so its values never depend on another.
/// </remarks>
internal static class SkyLightSpread
{
  /// <summary>
  /// Share of the light on a wall, floor or ceiling that it doesn't throw back. Far less than real walls swallow, because light meets
  /// far more of them here: it wanders from cell to cell instead of crossing a room in a straight line. Chosen by eye.
  /// </summary>
  public const float Swallowed = 0.04f;

  /// <summary>A group is finished when no cell changes by more than this in one pass; far below what can be seen or stored.</summary>
  private const float Tolerance = 1f / 8192;

  /// <summary>Most passes over a group, each forward and backward.</summary>
  private const int MaxPasses = 500;

  /// <summary>How far each step goes beyond the calculated value, as a factor: the light gets around sooner.</summary>
  private const float Relaxation = 1.6f;

  /// <summary>Calculate the light of every cell.</summary>
  /// <param name="grid">The space.</param>
  /// <param name="cancellationToken">Stops it between passes.</param>
  /// <returns>Light per cell of the grid, 0 to 1.</returns>
  public static float[] Spread(SkyLightGrid grid, CancellationToken cancellationToken)
  {
    var light = new float[grid.Count];
    var isKnown = new bool[grid.Count];
    for (var index = 0; index < light.Length; index++)
    {
      if (!grid.HasSky[index]) continue;
      light[index] = 1f;
      isKnown[index] = true;
    }

    var group = new List<int>();
    for (var index = 0; index < light.Length; index++)
    {
      if (isKnown[index]) continue;
      var isLit = FindGroup(grid, isKnown, index, group);
      if (isLit) Solve(grid, light, group, cancellationToken);
    }
    return light;
  }

  /// <summary>Collect the cells that light can reach from a cell without crossing free sky, and mark them as known.</summary>
  /// <param name="grid">The space.</param>
  /// <param name="isKnown">Cells that are done.</param>
  /// <param name="start">First cell.</param>
  /// <param name="group">Gets the cells, by index.</param>
  /// <returns>Whether light of the sky gets into the group.</returns>
  private static bool FindGroup(SkyLightGrid grid, bool[] isKnown, int start, List<int> group)
  {
    group.Clear();
    group.Add(start);
    isKnown[start] = true;
    var isLit = false;
    for (var next = 0; next < group.Count; next++)
    {
      var index = group[next];
      for (var axis = 0; axis < grid.Steps.Length; axis++)
      {
        var step = grid.Steps[axis];
        var passes = grid.Passes[axis];
        if (passes[index] > 0f) Visit(index - step);
        if (passes[index + step] > 0f) Visit(index + step);
      }
    }
    group.Sort(); // so the result doesn't depend on where the search started
    return isLit;

    void Visit(int neighbor)
    {
      if (grid.HasSky[neighbor]) isLit = true;
      if (isKnown[neighbor]) return;
      isKnown[neighbor] = true;
      group.Add(neighbor);
    }
  }

  /// <summary>Solve the equations of one group.</summary>
  private static void Solve(SkyLightGrid grid, float[] light, List<int> group, CancellationToken cancellationToken)
  {
    var cells = group.ToArray();
    var (passX, passY, passZ) = (grid.Passes[0], grid.Passes[1], grid.Passes[2]);
    var (stepX, stepY, stepZ) = (grid.Steps[0], grid.Steps[1], grid.Steps[2]);
    const int faces = 6;
    var weights = new float[cells.Length];
    for (var i = 0; i < cells.Length; i++)
    {
      var index = cells[i];
      var passing = passX[index] + passX[index + stepX] + passY[index] + passY[index + stepY] + passZ[index] + passZ[index + stepZ];
      weights[i] = 1f / (passing + Swallowed * (faces - passing));
    }

    for (var pass = 0; pass < MaxPasses; pass++)
    {
      cancellationToken.ThrowIfCancellationRequested();
      var change = 0f;
      for (var i = 0; i < cells.Length; i++) change = MathF.Max(change, Update(i));
      for (var i = cells.Length - 1; i >= 0; i--) change = MathF.Max(change, Update(i));
      if (change < Tolerance) return;
    }

    float Update(int i)
    {
      var index = cells[i];
      var sum = passX[index] * light[index - stepX] + passX[index + stepX] * light[index + stepX]
        + passY[index] * light[index - stepY] + passY[index + stepY] * light[index + stepY]
        + passZ[index] * light[index - stepZ] + passZ[index + stepZ] * light[index + stepZ];
      var old = light[index];
      var value = old + Relaxation * (sum * weights[i] - old);
      light[index] = value;
      return MathF.Abs(value - old);
    }
  }
}
