using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>A material slot of a model and where its material comes from.</summary>
public sealed record ThmMaterialSlot
{
  /// <summary>Name of the slot in the model; non-empty.</summary>
  public string Slot { get; init; } = "";

  /// <summary>
  /// Where the material comes from. Only panels, half panels, fillers and seams may use
  /// <see cref="EnThmMaterialSource.Piece"/>, and only entities <see cref="EnThmMaterialSource.Wall"/>.
  /// </summary>
  public EnThmMaterialSource From { get; init; }

  /// <summary>
  /// Material key, for <see cref="EnThmMaterialSource.Fixed"/>, and for <see cref="EnThmMaterialSource.Wall"/> the one without a wall; otherwise null.
  /// </summary>
  public string? Material { get; init; }

  /// <summary>
  /// Which material of the piece (0 to 2), for <see cref="EnThmMaterialSource.Piece"/>. A two-sided panel has 0 on its −Y and 1
  /// on its +Y side, a half panel 0, a filler one per axis, a seam its two sides.
  /// </summary>
  public int Index { get; init; }
}
