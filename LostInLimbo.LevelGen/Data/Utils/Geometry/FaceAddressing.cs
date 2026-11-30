using System;

namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Face addressing helpers: in-plane axes U and V, conversion between points and plane coordinates,
/// face sides and cell mounts. Pure functions. <see cref="GetU"/>, <see cref="GetV"/> and
/// <see cref="Opposite"/> are extension methods (<c>normal.GetU()</c>, <c>side.Opposite()</c>).
/// </summary>
/// <remarks>
/// In-plane axes are fixed per normal: X → (U = Y, V = Z), Y → (U = X, V = Z), Z → (U = X, V = Y),
/// so on walls V is always up. A cell owns its −X, −Y, −Z faces (see <see cref="LilFaceRef"/>).
/// </remarks>
public static class FaceAddressing
{
  /// <summary>Get the U axis of a plane.</summary>
  /// <param name="normal">Plane normal.</param>
  /// <returns>Y for normal X, X for normals Y and Z.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="normal"/> is not a defined value.</exception>
  public static EnDimension GetU(this EnDimension normal)
  {
    return normal switch
    {
      EnDimension.X => EnDimension.Y,
      EnDimension.Y => EnDimension.X,
      EnDimension.Z => EnDimension.X,
      _ => throw UnknownDimension(nameof(normal), normal),
    };
  }

  /// <summary>Get the V axis of a plane.</summary>
  /// <param name="normal">Plane normal.</param>
  /// <returns>Z for normals X and Y, Y for normal Z.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="normal"/> is not a defined value.</exception>
  public static EnDimension GetV(this EnDimension normal)
  {
    return normal switch
    {
      EnDimension.X => EnDimension.Z,
      EnDimension.Y => EnDimension.Z,
      EnDimension.Z => EnDimension.Y,
      _ => throw UnknownDimension(nameof(normal), normal),
    };
  }

  /// <summary>Compose a point from a coordinate along the normal and the in-plane U and V coordinates.</summary>
  /// <param name="normal">Plane normal.</param>
  /// <param name="plane">Coordinate along <paramref name="normal"/>.</param>
  /// <param name="u">Coordinate along U.</param>
  /// <param name="v">Coordinate along V.</param>
  /// <returns>The point.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="normal"/> is not a defined value.</exception>
  public static LilPoint ToPoint(EnDimension normal, int plane, int u, int v)
  {
    return normal switch
    {
      EnDimension.X => new LilPoint(plane, u, v),
      EnDimension.Y => new LilPoint(u, plane, v),
      EnDimension.Z => new LilPoint(u, v, plane),
      _ => throw UnknownDimension(nameof(normal), normal),
    };
  }

  /// <summary>Split a point into its coordinate along the normal and its in-plane U and V coordinates.</summary>
  /// <param name="normal">Plane normal.</param>
  /// <param name="point">The point.</param>
  /// <returns>The coordinate along <paramref name="normal"/>, then U, then V.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="normal"/> is not a defined value.</exception>
  public static (int Plane, int U, int V) FromPoint(EnDimension normal, LilPoint point)
  {
    return normal switch
    {
      EnDimension.X => (point.X, point.Y, point.Z),
      EnDimension.Y => (point.Y, point.X, point.Z),
      EnDimension.Z => (point.Z, point.X, point.Y),
      _ => throw UnknownDimension(nameof(normal), normal),
    };
  }

  /// <summary>Get the other side of a face.</summary>
  /// <param name="side">A face side.</param>
  /// <returns>B for A, A for B.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="side"/> is not a defined value.</exception>
  public static EnFaceSide Opposite(this EnFaceSide side)
  {
    return side switch
    {
      EnFaceSide.A => EnFaceSide.B,
      EnFaceSide.B => EnFaceSide.A,
      _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown EnFaceSide value."),
    };
  }

  /// <summary>
  /// Get the face a mount names on a cell, and the side of it that faces the cell. Minus faces
  /// (<see cref="EnMount.Floor"/>, <see cref="EnMount.XMinus"/>, <see cref="EnMount.YMinus"/>) are
  /// owned by the cell and face it from side B; plus faces are owned by the next cell and face it from side A.
  /// </summary>
  /// <param name="cell">The cell.</param>
  /// <param name="mount">One of the six faces; not <see cref="EnMount.None"/>.</param>
  /// <returns>The face and the side facing <paramref name="cell"/>.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="mount"/> is <see cref="EnMount.None"/> or not a defined value.</exception>
  public static (LilFaceRef Face, EnFaceSide Side) FaceOf(LilPoint cell, EnMount mount)
  {
    return mount switch
    {
      EnMount.Floor => (new LilFaceRef(cell, EnDimension.Z), EnFaceSide.B),
      EnMount.Ceiling => (new LilFaceRef(cell.Move(EnDimension.Z, 1), EnDimension.Z), EnFaceSide.A),
      EnMount.XMinus => (new LilFaceRef(cell, EnDimension.X), EnFaceSide.B),
      EnMount.XPlus => (new LilFaceRef(cell.Move(EnDimension.X, 1), EnDimension.X), EnFaceSide.A),
      EnMount.YMinus => (new LilFaceRef(cell, EnDimension.Y), EnFaceSide.B),
      EnMount.YPlus => (new LilFaceRef(cell.Move(EnDimension.Y, 1), EnDimension.Y), EnFaceSide.A),
      _ => throw new ArgumentOutOfRangeException(nameof(mount), mount, "Mount must name one of the six faces."),
    };
  }

  /// <summary>
  /// Inverse of <see cref="FaceOf"/>: the cell on one side of a face, and the mount naming that face
  /// as seen from the cell.
  /// </summary>
  /// <param name="face">The face.</param>
  /// <param name="side">Side of the face the cell lies on.</param>
  /// <returns>The cell on <paramref name="side"/> and the face as its mount.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The face's axis or <paramref name="side"/> is not a defined value.</exception>
  public static (LilPoint Cell, EnMount Mount) MountOf(LilFaceRef face, EnFaceSide side)
  {
    var cell = face.GetCell(side);
    var minusSide = side == EnFaceSide.B;
    var mount = face.Axis switch
    {
      EnDimension.X => minusSide ? EnMount.XMinus : EnMount.XPlus,
      EnDimension.Y => minusSide ? EnMount.YMinus : EnMount.YPlus,
      EnDimension.Z => minusSide ? EnMount.Floor : EnMount.Ceiling,
      _ => throw UnknownDimension(nameof(face), face.Axis),
    };
    return (cell, mount);
  }

  /// <summary>Exception for an undefined <see cref="EnDimension"/> value.</summary>
  private static ArgumentOutOfRangeException UnknownDimension(string paramName, EnDimension value)
  {
    return new ArgumentOutOfRangeException(paramName, value, "Unknown EnDimension value.");
  }
}
