using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// A declared connection between two areas, planned by a parent builder and realized by child
/// builders (D5). Ties a graph edge to the openings, features or portals that implement it.
/// </summary>
public sealed record LilPassage : IMapObject
{
  /// <inheritdoc/>
  public int Id { get; set; }

  /// <inheritdoc/>
  public bool Removed { get; set; }

  /// <summary>First area; for one-way passages the side the passage leads from.</summary>
  public int AreaA { get; set; }

  /// <summary>Second area; for one-way passages the side the passage leads to.</summary>
  public int AreaB { get; set; }

  /// <summary>Faces (in <see cref="AreaA"/>'s space) where it should be realized; <see langword="null"/> = anywhere on the shared boundary.</summary>
  public LilFaceRect? Region { get; set; }

  /// <summary>How it is realized.</summary>
  public EnPassageKind Kind { get; set; }

  /// <summary>Bidirectional or one-way (<see cref="AreaA"/> → <see cref="AreaB"/>).</summary>
  public EnPassageDirection Direction { get; set; }

  /// <summary>Whether it must be realized.</summary>
  public bool Required { get; set; }

  /// <summary>Must be concealed; copied from the graph edge when linked.</summary>
  public bool Secret { get; set; }

  /// <summary>Graph edge it realizes; <see langword="null"/> = purely architectural.</summary>
  public Guid? GraphEdgeId { get; set; }

  /// <summary>Planned or realized.</summary>
  public EnPassageState State { get; set; }

  /// <summary>Openings realizing it, ascending.</summary>
  public List<int> OpeningIds { get; set; } = new();

  /// <summary>Features realizing it, ascending.</summary>
  public List<int> FeatureIds { get; set; } = new();

  /// <summary>Portals realizing it, ascending.</summary>
  public List<int> PortalIds { get; set; } = new();
}
