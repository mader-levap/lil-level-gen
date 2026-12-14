using System;

namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Faces of an entity type's local box that a carried entity may rest on (<see cref="LilEntity.Support"/>): the face
/// turned down onto the support's surface. Faces are named by their outward normal in the type's local frame (Z up).
/// Stored in map data as one byte.
/// </summary>
[Flags]
public enum EnRestFaces : byte
{
  /// <summary>Never carried.</summary>
  None = 0,
  /// <summary>The bottom face (outward normal −Z): standing upright.</summary>
  Bottom = 1,
  /// <summary>The top face (outward normal +Z): upside down.</summary>
  Top = 2,
  /// <summary>The face with outward normal −X.</summary>
  XMinus = 4,
  /// <summary>The face with outward normal +X.</summary>
  XPlus = 8,
  /// <summary>The face with outward normal −Y.</summary>
  YMinus = 16,
  /// <summary>The face with outward normal +Y.</summary>
  YPlus = 32,
}
