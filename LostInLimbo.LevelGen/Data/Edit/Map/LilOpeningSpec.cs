using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddOpening"/>: the caller-set fields of a new
/// <see cref="LilOpening"/>. The editor sets the id, stamps the faces and stores a sorted copy of the locks.
/// </summary>
public sealed record LilOpeningSpec
{
  /// <summary>Id of the live space the opening lies in.</summary>
  public int SpaceId { get; init; }

  /// <summary>Faces the opening cuts; within the coordinate limits and the space's bounds.</summary>
  public LilFaceRect Rect { get; init; }

  /// <summary>Kind: what passes, and on which faces it may lie.</summary>
  public EnOpeningKind Kind { get; init; }

  /// <summary>Clear area inside <see cref="Rect"/>; must be valid for it (<see cref="LilInset.IsValidFor"/>).</summary>
  public LilInset Inset { get; init; }

  /// <summary>
  /// Width of the frame on each side of the clear area, in the plane of the faces, meters: finite, at least 0 and at most
  /// <see cref="Inset"/> on that side. 0 = no frame there. Clear area and frame are what the opening takes of its faces.
  /// </summary>
  public LilInset Frame { get; init; }

  /// <summary>
  /// How far the frame stands out of the wall's surface, the same on both sides, meters: finite, at least 0 and below
  /// 0.5. 0 = flush, or no frame.
  /// </summary>
  public float FrameProtrusion { get; init; }

  /// <summary>Conditions required to pass; no repeats. Empty = open.</summary>
  public IReadOnlyList<LilCondition> Locks { get; init; } = [];

  /// <summary>Concealed; required when the passage is secret.</summary>
  public bool Secret { get; init; }

  /// <summary>
  /// Side(s) from which it can be passed; must match the passage's direction. <see cref="EnOpeningPass.None"/> only without a
  /// passage and locks. An arch is passable from both sides, without locks and not secret.
  /// </summary>
  public EnOpeningPass PassableFrom { get; init; }

  /// <summary>Id of a live passage the opening realizes; 0 = none.</summary>
  public int PassageId { get; init; }

  /// <summary>
  /// Key of the opening asset in the theme catalog; <see langword="null"/> or empty = the theme's default for the kind. The
  /// editor doesn't know the catalog, so whether the asset fits isn't checked.
  /// </summary>
  public string? Asset { get; init; }

  /// <summary>Side the asset's front looks toward.</summary>
  public EnFaceSide Front { get; init; }

  /// <summary>Whether the asset's mirrored twin is used, if it has one.</summary>
  public bool Mirrored { get; init; }

  /// <summary>Key of the dressing asset on the <see cref="Front"/> side; <see langword="null"/> or empty = none. Not on a secret opening.</summary>
  public string? DressingFront { get; init; }

  /// <summary>Key of the dressing asset on the other side; <see langword="null"/> or empty = none. Not on a secret opening.</summary>
  public string? DressingBack { get; init; }

  /// <summary>
  /// How far <see cref="DressingFront"/> stands out of the wall's surface, meters: finite, at least 0 and below 0.5; 0 without
  /// one. The editor doesn't know the catalog, so it isn't compared with the asset.
  /// </summary>
  public float DressingFrontDepth { get; init; }

  /// <summary>The same for <see cref="DressingBack"/>, on the other side.</summary>
  public float DressingBackDepth { get; init; }
}
