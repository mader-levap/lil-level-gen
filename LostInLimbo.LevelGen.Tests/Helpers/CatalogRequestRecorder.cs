using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Collects the catalog queries of a run that found nothing. Each is a gap in the catalog, unless a test says it is meant to be
/// there, such as an item that only rich homes have.
/// </summary>
internal sealed class CatalogRequestRecorder
{
  /// <summary>Gaps by name, each with its first query as text.</summary>
  private readonly SortedDictionary<string, string> _gaps = new(StringComparer.Ordinal);

  /// <summary>
  /// Names of the gaps, ordinal order: what was asked for and the tags it had to have, such as <c>Entity t.bidet</c> or
  /// <c>Material f.wall t.tile</c>.
  /// </summary>
  public IReadOnlyCollection<string> Gaps => _gaps.Keys;

  /// <summary>Take note of a query without candidates; fits <see cref="ThemeSelector"/>.</summary>
  /// <param name="query">The query.</param>
  /// <param name="isMaterial">Whether it asked for materials.</param>
  public void Record(ThmQuery query, bool isMaterial)
  {
    var name = string.Join(" ", query.Require.Order(StringComparer.Ordinal).Prepend(isMaterial ? "Material" : query.Kind.ToString()));
    _gaps.TryAdd(name,
      $"{name}, for {query.Path}, without [{string.Join(", ", query.Exclude)}], box {query.MaxBox}, slot {query.OpeningSlot}, dresses {query.Dresses}");
  }

  /// <summary>Assert that every gap is intended.</summary>
  /// <param name="intended">Names of the gaps that may be there (see <see cref="Gaps"/>).</param>
  public void AssertOnly(params string[] intended)
  {
    var others = _gaps.Where(gap => !intended.Contains(gap.Key)).Select(gap => gap.Value).ToList();
    Assert.True(others.Count == 0, "The catalog has nothing for:\n" + string.Join("\n", others));
  }
}
