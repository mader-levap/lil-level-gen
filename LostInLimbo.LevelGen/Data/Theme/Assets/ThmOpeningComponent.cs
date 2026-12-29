using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// A further piece of an opening besides its own model: a back face, a lining, a sill, a leaf, a portcullis. By default it
/// takes the look drawn for its opening.
/// </summary>
public sealed record ThmOpeningComponent
{
  /// <summary>Key of an <see cref="EnThmAssetKind.OpeningPart"/> asset; non-empty. Several openings may share one.</summary>
  public string Asset { get; init; } = "";

  /// <summary>Where it stands in the wall.</summary>
  public EnOpeningPlace Place { get; init; }

  /// <summary>
  /// Edges of the opening it covers through the whole wall, so the wall's thickness isn't drawn there. Only for
  /// <see cref="EnOpeningPlace.Through"/>.
  /// </summary>
  public EnOpeningEdges Closes { get; init; }

  /// <summary>
  /// Where the pivot sits in the clear area, as fractions (0 to 1) of its width and height; null for the outline's minimum
  /// corner, as for the opening's own model. A leaf's pivot is its hinge, so rotating the piece swings it; when the hinge isn't
  /// right there, <see cref="Hinge"/> says how far away it is.
  /// </summary>
  public Vector2? Anchor { get; init; }

  /// <summary>
  /// Whether the game may move it. It is always placed closed, and never hides anything behind it. How it turns says
  /// <see cref="Hinge"/>; any other way to move is up to the game.
  /// </summary>
  public bool Moves { get; init; }

  /// <summary>
  /// Where its hinge is and how far it opens; only for one that <see cref="Moves"/> and has an <see cref="Anchor"/>. Null when it
  /// doesn't turn or nothing is known. Parts that move together, such as a leaf and its handle, need the same one.
  /// </summary>
  public ThmHinge? Hinge { get; init; }

  /// <summary>
  /// Other assets that may be drawn instead of <see cref="Asset"/>; empty for none. Everything else about the component stays the
  /// same. Which one it is follows from seeds and the order of this list, so a mirrored twin needs the same list of its own parts.
  /// </summary>
  public IReadOnlyList<ThmAlternative> Alternatives { get; init; } = [];

  /// <summary>Which openings share the asset drawn among the <see cref="Alternatives"/>.</summary>
  public EnAlternativeScope AlternativeScope { get; init; }

  /// <summary>Lists every asset the component may be drawn with.</summary>
  /// <returns>Keys: <see cref="Asset"/>, then those of the <see cref="Alternatives"/>.</returns>
  public IEnumerable<string> GetAssets() => Alternatives.Select(alternative => alternative.Asset).Prepend(Asset);
}
