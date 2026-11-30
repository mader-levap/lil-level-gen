namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// One surface finish (plaster, tile, brick...), used for face sides (<see cref="LilFace.FinishA"/>,
/// <see cref="LilFace.FinishB"/>) and solid cells (<see cref="LilCell.Material"/>). Semantic; theme data
/// maps <see cref="Key"/> to assets.
/// </summary>
/// <remarks>Entry 0 of <see cref="LilMap.Finishes"/> is the fixed "no finish / theme default" entry (key 0).</remarks>
public sealed record LilFinish
{
  /// <summary>Index in <see cref="LilMap.Finishes"/>.</summary>
  public ushort Id { get; set; }

  /// <summary>Semantic key (index into <see cref="LilMap.Strings"/>), e.g. "tile.bathroom"; the entry's identity.</summary>
  public int Key { get; set; }
}
