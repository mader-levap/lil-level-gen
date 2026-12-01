using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddPortal"/>: the caller-set fields of a new
/// <see cref="LilPortal"/>. The editor sets the id and updates its portal index.
/// </summary>
public sealed record LilPortalSpec
{
  /// <summary>Entry end: the player walks into its faces from its side.</summary>
  public LilPortalEnd From { get; init; }

  /// <summary>Exit end (also an entry when bidirectional); its size equals <see cref="From"/>'s under <see cref="Turn"/>.</summary>
  public LilPortalEnd To { get; init; }

  /// <summary>In-plane rotation of <see cref="To"/> relative to <see cref="From"/>, counter-clockwise seen from <see cref="To"/>'s side.</summary>
  public EnQuarterTurn Turn { get; init; }

  /// <summary>Bidirectional, or one-way (<see cref="From"/> → <see cref="To"/>); equals the passage's direction when linked.</summary>
  public EnPassageDirection Direction { get; init; }

  /// <summary>Id of a live passage the portal realizes; 0 = none.</summary>
  public int PassageId { get; init; }
}
