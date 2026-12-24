namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>What decides which look an asset is drawn with: the area whose pieces share it.</summary>
/// <param name="AreaId">Id of the area.</param>
/// <param name="Seed">Seed of the area.</param>
/// <param name="Degeneration">Degeneration of the area, in config units; finite and at least 0.</param>
/// <param name="Path">Theme path of the area.</param>
internal sealed record LookScope(int AreaId, long Seed, float Degeneration, ResolvedPath Path);
