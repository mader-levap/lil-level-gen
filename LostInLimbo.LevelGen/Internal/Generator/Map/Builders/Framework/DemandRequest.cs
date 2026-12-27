using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>An area that doesn't exist yet, described to the builder that would build it (<see cref="AMapBuilder.Demand"/>).</summary>
internal sealed record DemandRequest
{
  /// <summary>Graph nodes the area would hold, ascending; empty for none.</summary>
  public IReadOnlyList<Guid> NodeIds { get; init; } = [];

  /// <summary>Theme path it would have; null for none.</summary>
  public ThmPath? Path { get; init; }

  /// <summary>Area tags it would have.</summary>
  public IReadOnlyList<string> Tags { get; init; } = [];
}
