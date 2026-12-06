namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Finishes of a <see cref="LilPiece"/>'s sides, one per local axis: <see cref="X"/> colours both sides perpendicular to
/// local X, and so on. Each is an index into <see cref="LilMap.Finishes"/>; 0 = none/theme default. Used by pieces whose
/// source gives no finish, e.g. notch fillers, which close the gap where panels meet at an edge or corner.
/// </summary>
/// <param name="X">Finish of the sides perpendicular to local X.</param>
/// <param name="Y">Finish of the sides perpendicular to local Y.</param>
/// <param name="Z">Finish of the sides perpendicular to local Z.</param>
public readonly record struct LilPieceFinishes(ushort X, ushort Y, ushort Z)
{
  /// <summary>The same finish on every side.</summary>
  /// <param name="finish">Finish index; 0 = none.</param>
  /// <returns>Finishes with <paramref name="finish"/> on all three axes.</returns>
  public static LilPieceFinishes All(ushort finish) => new(finish, finish, finish);
}