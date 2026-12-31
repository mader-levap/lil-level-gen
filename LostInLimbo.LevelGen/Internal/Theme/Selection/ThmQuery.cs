using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// What a builder asks <see cref="ThemeSelector"/> for: a place and what it wants there. For materials only the place, its
/// degeneration, <see cref="Require"/> and <see cref="Exclude"/> count.
/// </summary>
internal sealed record ThmQuery
{
  /// <summary>Theme path of the place; null for none, which has no candidates.</summary>
  public ThmPath? Path { get; init; }

  /// <summary>Tags of the area; assets that share what it is for (<c>f.</c>, <c>m.</c>) are preferred.</summary>
  public IReadOnlyList<string> AreaTags { get; init; } = [];

  /// <summary>Degeneration of the place, in config units; finite and at least 0.</summary>
  public float Degeneration { get; init; }

  /// <summary>Kind of asset; required for assets, never <see cref="EnThmAssetKind.OpeningPart"/> or <see cref="EnThmAssetKind.EntityPart"/>, which only come with their asset.</summary>
  public EnThmAssetKind Kind { get; init; }

  /// <summary>Tags a candidate must have, all of them.</summary>
  public IReadOnlyList<string> Require { get; init; } = [];

  /// <summary>Tags a candidate must not have, any of them.</summary>
  public IReadOnlyList<string> Exclude { get; init; } = [];

  /// <summary>Entities only: size of the largest box that fits, along the asset's own axes, meters; null for any.</summary>
  public Vector3? MaxBox { get; init; }

  /// <summary>Openings only: the place in the wall; null for any.</summary>
  public OpeningSlot? OpeningSlot { get; init; }

  /// <summary>Dressing only: kind of the opening to dress; null for any.</summary>
  public EnOpeningKind? Dresses { get; init; }
}
