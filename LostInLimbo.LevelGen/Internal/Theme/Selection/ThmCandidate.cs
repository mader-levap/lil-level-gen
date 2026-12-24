namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>An asset or material that answers a query.</summary>
/// <typeparam name="T">Type of the catalog entry.</typeparam>
/// <param name="Key">Its key.</param>
/// <param name="Entry">The catalog entry.</param>
/// <param name="Weight">Its weight in a draw; at least 1.</param>
internal readonly record struct ThmCandidate<T>(string Key, T Entry, int Weight) where T : notnull;
