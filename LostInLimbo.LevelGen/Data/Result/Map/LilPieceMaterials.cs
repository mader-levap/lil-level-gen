namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Up to three materials of a <see cref="LilPiece"/>, for the material slots of its asset that read from the piece
/// (<see cref="Theme.En.EnThmMaterialSource.Piece"/>, <see cref="Theme.En.EnThmMaterialSource.Wall"/>). Each is an index into <see cref="LilMap.Finishes"/>; 0 = none. What a
/// number means depends on the asset's kind:
/// <list type="bullet">
/// <item>a panel of a whole wall or slab: <see cref="M0"/> its local −Y side, <see cref="M1"/> its +Y side;</item>
/// <item>a half panel, which has one surface: <see cref="M0"/>;</item>
/// <item>a filler: its sides perpendicular to local X (<see cref="M0"/>), Y (<see cref="M1"/>) and Z (<see cref="M2"/>);</item>
/// <item>a seam along an edge: the surfaces on its local −Z (<see cref="M0"/>) and +Z side (<see cref="M1"/>);</item>
/// <item>a seam that is the threshold of a door: the floors on its local −Y (<see cref="M0"/>) and +Y side (<see cref="M1"/>);</item>
/// <item>an entity with a slot that takes the finish of a wall: that finish (<see cref="M0"/>), 0 where it touches none;</item>
/// <item>every other kind has materials of its own, so all are 0.</item>
/// </list>
/// </summary>
/// <param name="M0">Material 0.</param>
/// <param name="M1">Material 1.</param>
/// <param name="M2">Material 2.</param>
public readonly record struct LilPieceMaterials(ushort M0, ushort M1, ushort M2)
{
  /// <summary>The same material for every number.</summary>
  /// <param name="finish">Finish index; 0 = none.</param>
  /// <returns>Materials that are all <paramref name="finish"/>.</returns>
  public static LilPieceMaterials All(ushort finish) => new(finish, finish, finish);
}
