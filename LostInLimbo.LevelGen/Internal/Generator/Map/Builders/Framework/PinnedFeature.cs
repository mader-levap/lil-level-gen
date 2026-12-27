using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// Stairs or a ladder that already stand in an area or are stepped on from it. The cells of each list must stay together in one
/// part of the area when it is split, with no wall between them.
/// </summary>
/// <param name="Feature">The feature.</param>
/// <param name="Foot">Cells of the area that the feature fills, and those from which it is climbed; in (Z, Y, X) order, may be empty.</param>
/// <param name="Arrival">Cells of the area it arrives at; in (Z, Y, X) order, may be empty.</param>
internal sealed record PinnedFeature(LilFeature Feature, IReadOnlyList<LilPoint> Foot, IReadOnlyList<LilPoint> Arrival);
