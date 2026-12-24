using System;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;

/// <summary>What the boxes of a placeholder piece are (see <see cref="PlaceholderPieceBoxes"/>).</summary>
internal enum EnPieceShape : byte
{
  /// <summary>No box that covers or can be covered: a feature, an entity, or a piece the realizer doesn't make.</summary>
  None = 0,

  /// <summary>A wall or slab: its face rect by its boundary's thickness.</summary>
  Panel = 1,

  /// <summary>A notch or strip filler: its position and scale.</summary>
  Filler = 2,

  /// <summary>A door or window: the frame around its clear area.</summary>
  Opening = 3,
}

/// <summary>
/// The boxes that the placeholder realizer's pieces fill, for <see cref="HiddenSides"/>: panels, fillers and the frames of
/// doors and windows. Reads pieces, so it works for those of earlier realizations too.
/// </summary>
/// <remarks>
/// A frame is the band between the edge of an opening's piece and its clear area (<see cref="LilOpening.Inset"/>, less
/// what the piece is trimmed), as deep as the wall: that is what a consumer's frame must fill or close off, so nothing
/// behind it can be seen. A window part has none on a side joined to its neighbor. What stands out of the wall
/// (<see cref="LilOpening.FrameProtrusion"/>) isn't counted, and neither is glass.
/// </remarks>
internal sealed class PlaceholderPieceBoxes
{
  /// <summary>How far a panel, door or window may reach to each side of its plane, meters: boundaries are under 1 m thick.</summary>
  private const float MaxHalfDepth = 0.5f;

  /// <summary>Id no string has.</summary>
  private const int NoString = -1;

  /// <summary>Per panel axis and set of sides along the world axes, the same sides along the panel's local axes.</summary>
  private static readonly EnPieceSides[][] LocalSides = CreateLocalSides();

  /// <summary>The map.</summary>
  private readonly LilMap _map;

  /// <summary>String ids of the filler keys; <see cref="NoString"/> when not in the table.</summary>
  private readonly int _filler, _filler3;

  /// <summary>String ids of the keys of joined window parts; <see cref="NoString"/> when not in the table.</summary>
  private readonly int _windowLeft, _windowMiddle, _windowRight;

  /// <summary>Create for a map; only pieces whose keys are already in its string table are recognized.</summary>
  /// <param name="editor">Editor of the map.</param>
  public PlaceholderPieceBoxes(LevelMapEditor editor)
  {
    _map = editor.Map;
    int IdOf(string key) => editor.TryGetStringId(key, out var id) ? id : NoString;
    (_filler, _filler3) = (IdOf(MapRealizerPlaceholder.FillerKey), IdOf(MapRealizerPlaceholder.Filler3Key));
    (_windowLeft, _windowMiddle, _windowRight) =
      (IdOf(MapRealizerPlaceholder.WindowLeftKey), IdOf(MapRealizerPlaceholder.WindowMiddleKey), IdOf(MapRealizerPlaceholder.WindowRightKey));
  }

  /// <summary>What a piece's boxes are.</summary>
  /// <param name="piece">A piece.</param>
  /// <returns>Its shape; <see cref="EnPieceShape.None"/> also for one turned as the realizer turns none.</returns>
  public EnPieceShape ShapeOf(LilPiece piece)
  {
    var isFiller = piece.AssetKey == _filler || piece.AssetKey == _filler3;
    return piece.Source.Kind switch
    {
      EnPieceSource.Faces => piece.Source.Rect is { } rect && piece.Rotation == MapRealizerPlaceholder.PanelRotation(rect.Axis)
        ? EnPieceShape.Panel
        : EnPieceShape.None,
      EnPieceSource.Cells or EnPieceSource.Opening when isFiller => piece.Rotation == Quaternion.Identity ? EnPieceShape.Filler : EnPieceShape.None,
      EnPieceSource.Opening => PanelAxis(piece.Rotation) is not null ? EnPieceShape.Opening : EnPieceShape.None,
      _ => EnPieceShape.None,
    };
  }

  /// <summary>A box around all of a piece's boxes, from the piece alone: its source may be gone.</summary>
  /// <param name="piece">A piece.</param>
  /// <param name="shape">Its shape, not <see cref="EnPieceShape.None"/>.</param>
  /// <returns>Minimum and maximum corner, meters; a panel's depth is the greatest possible.</returns>
  public static (Vector3 Min, Vector3 Max) Around(LilPiece piece, EnPieceShape shape)
  {
    var (position, scale) = (piece.Position, piece.Scale);
    if (shape == EnPieceShape.Filler || PanelAxis(piece.Rotation) is not { } axis) return (position, position + scale);
    return (position + ToWorld(axis, -MaxHalfDepth, 0, 0), position + ToWorld(axis, MaxHalfDepth, scale.X, scale.Z));
  }

  /// <summary>Add a panel or filler to the boxes.</summary>
  /// <param name="boxes">Receives the box.</param>
  /// <param name="faces">Reader of the piece's space.</param>
  /// <param name="piece">A piece.</param>
  /// <param name="shape">Its shape: <see cref="EnPieceShape.Panel"/> or <see cref="EnPieceShape.Filler"/>.</param>
  /// <returns>Its index in <paramref name="boxes"/>; -1 for a panel without a valid boundary.</returns>
  public int Add(HiddenSides boxes, ref SpaceAccessor faces, LilPiece piece, EnPieceShape shape)
  {
    if (shape == EnPieceShape.Filler) return boxes.Add(piece.Position, piece.Position + piece.Scale, EnCoverRole.Opaque, piece.Finishes);
    var rect = piece.Source.Rect!.Value; // a panel's shape needs one
    if (BoundaryOf(ref faces, rect) is not { } type) return -1;
    var half = type.Thickness / 2;
    var role = (type.Flags & EnBoundaryFlags.BlocksSight) != 0 ? EnCoverRole.Opaque : EnCoverRole.SeeThrough;
    return boxes.Add(
      ToWorld(rect.Axis, rect.Plane - half, rect.MinU, rect.MinV), ToWorld(rect.Axis, rect.Plane + half, rect.MaxU, rect.MaxV), role, piece.Finishes);
  }

  /// <summary>
  /// Add the frame of a door or window to the boxes: jambs over the full height, sill and lintel between them. Nothing
  /// for one that can't be drawn (gone, no valid boundary, or no clear area).
  /// </summary>
  /// <param name="boxes">Receives up to four boxes.</param>
  /// <param name="faces">Reader of the piece's space.</param>
  /// <param name="piece">A piece of shape <see cref="EnPieceShape.Opening"/>.</param>
  public void AddFrame(HiddenSides boxes, ref SpaceAccessor faces, LilPiece piece)
  {
    var id = piece.Source.Id;
    if (id < 1 || id > _map.Openings.Count) return;
    var opening = _map.Openings[id - 1];
    var rect = opening.Rect;
    if (opening.Removed || opening.SpaceId != piece.SpaceId || !opening.Inset.IsValidFor(rect)) return;
    if (BoundaryOf(ref faces, rect) is not { } type) return;

    var (axis, half) = (rect.Axis, type.Thickness / 2);
    var (_, minU, minV) = ToPanel(axis, piece.Position);
    var (maxU, maxV) = (minU + piece.Scale.X, minV + piece.Scale.Z);
    var (joinedMin, joinedMax) = JoinedSides(piece.AssetKey);
    // The clear area lies the inset inside the rect, or at the piece's edge where that is trimmed further.
    var clearMinU = joinedMin ? minU : MathF.Max(minU, rect.MinU + opening.Inset.MinU);
    var clearMaxU = joinedMax ? maxU : MathF.Min(maxU, rect.MaxU - opening.Inset.MaxU);
    var clearMinV = MathF.Max(minV, rect.MinV + opening.Inset.MinV);
    var clearMaxV = MathF.Min(maxV, rect.MaxV - opening.Inset.MaxV);
    if (!(clearMinU < clearMaxU && clearMinV < clearMaxV)) return;

    void Band(float fromU, float toU, float fromV, float toV)
    {
      if (toU <= fromU || toV <= fromV) return;
      boxes.Add(ToWorld(axis, rect.Plane - half, fromU, fromV), ToWorld(axis, rect.Plane + half, toU, toV), EnCoverRole.Frame);
    }
    Band(minU, clearMinU, minV, maxV);
    Band(clearMaxU, maxU, minV, maxV);
    Band(clearMinU, clearMaxU, minV, clearMinV);
    Band(clearMinU, clearMaxU, clearMaxV, maxV);
  }

  /// <summary>Turn sides along the world axes into a piece's own.</summary>
  /// <param name="sides">Sides along the world axes.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="shape">Its shape.</param>
  /// <returns>The same sides along its local axes.</returns>
  public static EnPieceSides ToLocal(EnPieceSides sides, LilPiece piece, EnPieceShape shape) =>
    shape == EnPieceShape.Panel ? LocalSides[(int)piece.Source.Rect!.Value.Axis][(int)sides] : sides;

  /// <summary>The boundary type of a rect's first face (all faces of a panel or opening share one); null without a valid one.</summary>
  private LilBoundaryType? BoundaryOf(ref SpaceAccessor faces, LilFaceRect rect)
  {
    var type = faces.GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType;
    return type > 0 && type < _map.BoundaryTypes.Count ? _map.BoundaryTypes[type] : null;
  }

  /// <summary>Whether a window's key names a part joined to a neighbor at its minimum-U and maximum-U side.</summary>
  private (bool Min, bool Max) JoinedSides(int key) =>
    (key == _windowMiddle || key == _windowRight, key == _windowMiddle || key == _windowLeft);

  /// <summary>The normal of a panel turned by a rotation; null when no panel is turned that way.</summary>
  private static EnDimension? PanelAxis(Quaternion rotation)
  {
    foreach (var axis in NotchFillers.Axes)
      if (rotation == MapRealizerPlaceholder.PanelRotation(axis)) return axis;
    return null;
  }

  /// <summary>A point from its coordinate along a normal and the in-plane U and V (as <see cref="FaceAddressing.ToPoint"/>), meters.</summary>
  private static Vector3 ToWorld(EnDimension normal, float n, float u, float v) => normal switch
  {
    EnDimension.X => new Vector3(n, u, v),
    EnDimension.Y => new Vector3(u, n, v),
    _ => new Vector3(u, v, n),
  };

  /// <summary>The coordinates of a point along a normal and the in-plane U and V: the inverse of <see cref="ToWorld"/>.</summary>
  private static (float N, float U, float V) ToPanel(EnDimension normal, Vector3 point) => normal switch
  {
    EnDimension.X => (point.X, point.Y, point.Z),
    EnDimension.Y => (point.Y, point.X, point.Z),
    _ => (point.Z, point.X, point.Y),
  };

  /// <summary>Build <see cref="LocalSides"/> from the panel rotations.</summary>
  private static EnPieceSides[][] CreateLocalSides()
  {
    var result = new EnPieceSides[NotchFillers.Axes.Length][];
    foreach (var axis in NotchFillers.Axes)
    {
      var table = result[(int)axis] = new EnPieceSides[(int)EnPieceSides.All + 1];
      var rotation = MapRealizerPlaceholder.PanelRotation(axis);
      for (var localAxis = 0; localAxis < NotchFillers.Axes.Length; localAxis++)
      for (var end = 0; end < 2; end++)
      {
        var outward = localAxis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };
        var world = SideToward(Vector3.Transform(end == 0 ? -outward : outward, rotation));
        for (var sides = 0; sides < table.Length; sides++)
          if ((sides & (int)world) != 0) table[sides] |= (EnPieceSides)(1 << (2 * localAxis + end));
      }
    }
    return result;
  }

  /// <summary>The side facing a direction along an axis.</summary>
  private static EnPieceSides SideToward(Vector3 direction)
  {
    const float along = 0.5f; // tells an axis direction from the two others in spite of rounding
    if (direction.X < -along) return EnPieceSides.MinX;
    if (direction.X > along) return EnPieceSides.MaxX;
    if (direction.Y < -along) return EnPieceSides.MinY;
    if (direction.Y > along) return EnPieceSides.MaxY;
    return direction.Z < 0 ? EnPieceSides.MinZ : EnPieceSides.MaxZ;
  }
}
