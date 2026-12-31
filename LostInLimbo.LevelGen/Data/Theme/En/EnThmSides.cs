using System;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>
/// Upright sides of an entity asset's box, named by their outward normal in the asset's own frame. Its front is +Y, so its back is
/// <see cref="YMinus"/>. To somebody looking at the front, <see cref="XPlus"/> is on the left.
/// </summary>
/// <remarks>Used for the walls a version of an asset needs (<see cref="ThmAsset.NeedsWalls"/>).</remarks>
[Flags]
public enum EnThmSides : byte
{
  /// <summary>No side.</summary>
  None = 0,
  /// <summary>The side with outward normal −X.</summary>
  XMinus = 1,
  /// <summary>The side with outward normal +X.</summary>
  XPlus = 2,
  /// <summary>The side with outward normal −Y: the back.</summary>
  YMinus = 4,
  /// <summary>The side with outward normal +Y: the front.</summary>
  YPlus = 8,
}
