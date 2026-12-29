using System;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Light;

/// <summary>
/// What the light of the sky meets in one space: how much passes each face, and which cells have free sky. Covers the space's bounds
/// and one more layer of cells around them, which always has free sky.
/// </summary>
internal sealed class SkyLightGrid
{
  /// <summary>Share of light that passes the clear area of an opening that is usually closed.</summary>
  public const float ClosedShare = 0.1f;

  /// <summary>Width of the layer around the bounds, in cells.</summary>
  public const int Border = 1;

  /// <summary>Create an empty grid.</summary>
  /// <param name="box">Bounds of the space.</param>
  private SkyLightGrid(LilBox box)
  {
    Box = box;
    SizeX = box.Size.X + 2 * Border;
    SizeY = box.Size.Y + 2 * Border;
    SizeZ = box.Size.Z + 2 * Border;
    Steps = new[] { 1, SizeX, SizeX * SizeY };
    var count = SizeX * SizeY * SizeZ;
    Passes = new[] { new float[count], new float[count], new float[count] };
    IsOpen = new[] { new bool[count], new bool[count], new bool[count] };
    HasSky = new bool[count];
  }

  /// <summary>Bounds of the space.</summary>
  public LilBox Box { get; }

  /// <summary>Cells along X, with the border.</summary>
  public int SizeX { get; }

  /// <summary>Cells along Y, with the border.</summary>
  public int SizeY { get; }

  /// <summary>Cells along Z, with the border.</summary>
  public int SizeZ { get; }

  /// <summary>Number of cells, with the border.</summary>
  public int Count => HasSky.Length;

  /// <summary>Per axis, how far apart the indices of neighbors are.</summary>
  public int[] Steps { get; }

  /// <summary>Per axis and cell, the share of light that passes the cell's face toward minus, 0 to 1.</summary>
  public float[][] Passes { get; }

  /// <summary>Per axis and cell, whether nothing stands in the cell's face toward minus, so that light changes smoothly across it.</summary>
  public bool[][] IsOpen { get; }

  /// <summary>Per cell, whether it has free sky.</summary>
  public bool[] HasSky { get; }

  /// <summary>Index of a cell.</summary>
  /// <param name="x">Position along X, counted from the border.</param>
  /// <param name="y">Position along Y, counted from the border.</param>
  /// <param name="z">Position along Z, counted from the border.</param>
  /// <returns>The index.</returns>
  public int IndexOf(int x, int y, int z) => x + SizeX * (y + SizeY * z);

  /// <summary>Read a space.</summary>
  /// <param name="map">The map.</param>
  /// <param name="space">One of its spaces.</param>
  /// <param name="bounds">Bounds of the space; valid.</param>
  /// <param name="cancellationToken">Stops it between layers of cells.</param>
  /// <returns>The grid.</returns>
  /// <exception cref="InvalidOperationException">A face refers to a missing boundary type or opening.</exception>
  public static SkyLightGrid Read(LilMap map, LilSpace space, LilBox bounds, CancellationToken cancellationToken)
  {
    var grid = new SkyLightGrid(bounds);
    grid.ReadFaces(map, space, cancellationToken);
    grid.FindSky(space);
    return grid;
  }

  /// <summary>Fill <see cref="Passes"/> and <see cref="IsOpen"/>.</summary>
  private void ReadFaces(LilMap map, LilSpace space, CancellationToken cancellationToken)
  {
    // One accessor per cell of a pair: neighbors often lie in different chunks.
    var accessor = space.CreateAccessor();
    var behind = space.CreateAccessor();
    for (var z = 0; z < SizeZ; z++)
    {
      cancellationToken.ThrowIfCancellationRequested();
      for (var y = 0; y < SizeY; y++)
      for (var x = 0; x < SizeX; x++)
      {
        var index = IndexOf(x, y, z);
        var cell = CellAt(x, y, z);
        var isSolid = accessor.GetCell(cell).Fill == EnCellFill.Solid;
        for (var axis = EnDimension.X; axis <= EnDimension.Z; axis++)
        {
          if ((axis switch { EnDimension.X => x, EnDimension.Y => y, _ => z }) == 0) continue; // nothing lies behind it
          if (isSolid || behind.GetCell(cell.Move(axis, -1)).Fill == EnCellFill.Solid) continue;
          var face = new LilFaceRef(cell, axis);
          (Passes[(int)axis][index], IsOpen[(int)axis][index]) = Of(map, accessor.GetFace(face), face);
        }
      }
    }
  }

  /// <summary>How much passes a face between two cells that aren't solid.</summary>
  private static (float Share, bool IsOpen) Of(LilMap map, LilFace value, LilFaceRef face)
  {
    if (value.BoundaryType == 0) return (1f, true);
    if (value.BoundaryType >= map.BoundaryTypes.Count)
      throw new InvalidOperationException(Invariant($"Face {face} refers to missing boundary type {value.BoundaryType}."));
    if ((map.BoundaryTypes[value.BoundaryType].Flags & EnBoundaryFlags.BlocksSight) == 0) return (1f, true);
    if (value.Opening == 0) return (0f, false);
    if (value.Opening < 0 || value.Opening > map.Openings.Count)
      throw new InvalidOperationException(Invariant($"Face {face} refers to missing opening {value.Opening}."));

    var opening = map.Openings[value.Opening - 1];
    var clear = ClearShare(opening);
    return opening.Kind switch
    {
      EnOpeningKind.Arch or EnOpeningKind.Hole => (clear, clear > 0f),
      EnOpeningKind.Window => (clear, false),
      EnOpeningKind.Doorway or EnOpeningKind.Hatch or EnOpeningKind.Vent => (clear * ClosedShare, false),
      _ => throw new InvalidOperationException(Invariant($"Opening {opening.Id} has unknown kind {opening.Kind}.")),
    };
  }

  /// <summary>Share of an opening's rect that is clear, 0 to 1; 0 when its inset doesn't fit the rect (a broken map).</summary>
  private static float ClearShare(LilOpening opening)
  {
    var (rect, inset) = (opening.Rect, opening.Inset);
    if (!rect.IsValid || !inset.IsValidFor(rect)) return 0f;
    return (rect.SizeU - inset.MinU - inset.MaxU) * (rect.SizeV - inset.MinV - inset.MaxV) / rect.Count;
  }

  /// <summary>Fill <see cref="HasSky"/>: the border, and in each column the cells from the top down to the first thing in the way.</summary>
  private void FindSky(LilSpace space)
  {
    var accessor = space.CreateAccessor();
    var downward = IsOpen[(int)EnDimension.Z];
    var layer = Steps[(int)EnDimension.Z];
    for (var y = 0; y < SizeY; y++)
    for (var x = 0; x < SizeX; x++)
    {
      var isBorder = x == 0 || y == 0 || x == SizeX - 1 || y == SizeY - 1;
      var isFree = true;
      for (var z = SizeZ - 1; z >= 0; z--)
      {
        var index = IndexOf(x, y, z);
        // An opening above is no free sky, not even a hole.
        isFree = isFree && (z == SizeZ - 1 || downward[index + layer] && accessor.GetFace(new LilFaceRef(CellAt(x, y, z + 1), EnDimension.Z)).Opening == 0);
        HasSky[index] = isBorder || z == 0 || isFree;
      }
    }
  }

  /// <summary>The cell at a position counted from the border.</summary>
  private LilPoint CellAt(int x, int y, int z) => new(Box.Min.X + x - Border, Box.Min.Y + y - Border, Box.Min.Z + z - Border);
}
