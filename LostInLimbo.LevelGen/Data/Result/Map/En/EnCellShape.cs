namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Shape of a cell. Only <see cref="Full"/> exists for now; diagonal shapes (D2) will be allowed
/// on solid cells only.
/// </summary>
public enum EnCellShape : byte
{
  /// <summary>The whole cube; the default.</summary>
  Full = 0,
}
