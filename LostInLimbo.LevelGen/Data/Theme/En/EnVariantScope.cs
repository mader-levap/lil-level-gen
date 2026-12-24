namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>Which pieces of an asset share a drawn look.</summary>
public enum EnVariantScope : byte
{
  /// <summary>One look per room, or per building for exterior sides.</summary>
  Area = 0,
  /// <summary>Every piece draws its own look (books, bottles, plates).</summary>
  Piece = 1,
}
