using System;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddPassage"/>: the caller-set fields of a new
/// <see cref="LilPassage"/>. The editor sets the id, the state (<see cref="EnPassageState.Planned"/>) and
/// the element lists (filled later by passing the passage's id when adding openings, features and portals).
/// </summary>
public sealed record LilPassageSpec
{
  /// <summary>First area; for a one-way passage the side it leads from. A live area.</summary>
  public int AreaA { get; init; }

  /// <summary>Second area; for a one-way passage the side it leads to. A live area other than <see cref="AreaA"/>.</summary>
  public int AreaB { get; init; }

  /// <summary>Faces (in <see cref="AreaA"/>'s space) where it should be realized; <see langword="null"/> = anywhere on the shared boundary.</summary>
  public LilFaceRect? Region { get; init; }

  /// <summary>How it is realized.</summary>
  public EnPassageKind Kind { get; init; }

  /// <summary>Bidirectional or one-way (<see cref="AreaA"/> → <see cref="AreaB"/>); must be allowed for <see cref="Kind"/>.</summary>
  public EnPassageDirection Direction { get; init; }

  /// <summary>Whether it must be realized.</summary>
  public bool Required { get; init; }

  /// <summary>Must be concealed.</summary>
  public bool Secret { get; init; }

  /// <summary>Graph edge it realizes; <see langword="null"/> = purely architectural. Never <see cref="Guid.Empty"/>.</summary>
  public Guid? GraphEdgeId { get; init; }
}
