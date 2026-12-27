using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// A hole through a rectangle of faces in a wall, floor or ceiling: doorway, window, arch, vent,
/// hatch. Graph locks end up here: a locked door is an opening with conditions. Every face of
/// <see cref="Rect"/> has <see cref="LilFace.Opening"/> equal to <see cref="Id"/>.
/// </summary>
public sealed record LilOpening : IMapObject
{
  /// <inheritdoc/>
  public int Id { get; set; }

  /// <inheritdoc/>
  public bool Removed { get; set; }

  /// <summary>Id of the space the opening lies in.</summary>
  public int SpaceId { get; set; }

  /// <summary>Faces the opening cuts, e.g. 1×2 door, 3×2 arch, 1×1 trapdoor.</summary>
  public LilFaceRect Rect { get; set; }

  /// <summary>Kind: what passes and on which faces it may lie.</summary>
  public EnOpeningKind Kind { get; set; }

  /// <summary>Clear area inside <see cref="Rect"/> (door jambs, window sill and lintel, trapdoor frame).</summary>
  public LilInset Inset { get; set; }

  /// <summary>
  /// Width of the frame on each side of the clear area, in the plane of the faces, meters: finite, at least 0 and at most
  /// <see cref="Inset"/> on that side. 0 = no frame there. Clear area and frame are what the opening takes of its faces.
  /// </summary>
  public LilInset Frame { get; set; }

  /// <summary>
  /// How far the frame stands out of the wall's surface, the same on both sides, meters: finite, at least 0 and below
  /// 0.5. 0 = flush, or no frame. Things beside the opening are drawn clear of it.
  /// </summary>
  public float FrameProtrusion { get; set; }

  /// <summary>Id of the passage it realizes; 0 = not linked yet.</summary>
  public int PassageId { get; set; }

  /// <summary>Conditions required to pass (the opening's own copy); empty = open; sorted by type, then POI.</summary>
  public List<LilCondition> Locks { get; set; } = new();

  /// <summary>Concealed (secret door, hatch...); how it is disguised is realization's choice.</summary>
  public bool Secret { get; set; }

  /// <summary>
  /// Side(s) from which it can be passed (one-way door or grate), if any. An arch is always passable from both sides, not locked
  /// and not secret.
  /// </summary>
  public EnOpeningPass PassableFrom { get; set; }

  /// <summary>Opening asset (string id of its key in the theme catalog); 0 = the theme's default for the kind.</summary>
  public int Asset { get; set; }

  /// <summary>Side the asset's front looks toward: the street side of a front door, the outer side of a window.</summary>
  public EnFaceSide Front { get; set; }

  /// <summary>Whether the asset's mirrored twin is used (hinges on the other side), if it has one.</summary>
  public bool Mirrored { get; set; }

  /// <summary>Dressing asset on the <see cref="Front"/> side, e.g. a number plate (string id of its key); 0 = none. Look only.</summary>
  public int DressingFront { get; set; }

  /// <summary>Dressing asset on the other side, e.g. a curtain (string id of its key); 0 = none. Look only.</summary>
  public int DressingBack { get; set; }

  /// <summary>
  /// How far <see cref="DressingFront"/> stands out of the wall's surface, meters: finite, at least 0 and below 0.5; 0 without
  /// one. Nothing stands in it.
  /// </summary>
  public float DressingFrontDepth { get; set; }

  /// <summary>The same for <see cref="DressingBack"/>, on the other side.</summary>
  public float DressingBackDepth { get; set; }
}
