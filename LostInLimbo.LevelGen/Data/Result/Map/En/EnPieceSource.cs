namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>Kind of geometry element a realization piece was generated from. Stored in map data as one byte.</summary>
public enum EnPieceSource : byte
{
  /// <summary>Not tied to one geometry element.</summary>
  None = 0,
  /// <summary>A box of cells (<see cref="LilPieceSource.Box"/>).</summary>
  Cells = 1,
  /// <summary>A rectangle of faces (<see cref="LilPieceSource.Rect"/>).</summary>
  Faces = 2,
  /// <summary>An opening (<see cref="LilPieceSource.Id"/>).</summary>
  Opening = 3,
  /// <summary>A feature (<see cref="LilPieceSource.Id"/>).</summary>
  Feature = 4,
  /// <summary>An entity (<see cref="LilPieceSource.Id"/>).</summary>
  Entity = 5,
}
