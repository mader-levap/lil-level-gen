using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>A leaf area behind the outer faces of another area.</summary>
/// <param name="Area">The neighbor.</param>
/// <param name="Path">Its resolved theme path; null when it has no theme the catalog knows.</param>
internal sealed record BriefNeighbor(LilMapArea Area, ResolvedPath? Path);
