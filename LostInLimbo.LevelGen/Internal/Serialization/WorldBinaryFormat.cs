using System.Text;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Constants of the binary world format shared by <see cref="WorldBinaryWriter"/> and
/// <see cref="WorldBinaryReader"/>.
/// </summary>
/// <remarks>
/// <para>Layout (all multi-byte values little-endian, as <c>BinaryWriter</c> always writes):</para>
/// <list type="bullet">
/// <item>Header: <see cref="Magic"/> (4 bytes), <see cref="FormatVersion"/> (<c>ushort</c>).</item>
/// <item>Sections, each exactly once and in <see cref="EnSection"/> order: section id (<c>byte</c>),
/// payload length in bytes (<c>int</c>), payload.</item>
/// <item>End marker: <see cref="EnSection.End"/> (<c>byte</c>).</item>
/// </list>
/// <para>
/// Versioning rule (the one place it is stated; other comments refer here): readers accept only
/// their own version. Until Early Access there is no saved-data compatibility, so
/// <see cref="FormatVersion"/> stays at 1 and a change to the layout or to a payload only updates
/// the pinned-bytes test. From Early Access on, every such change bumps <see cref="FormatVersion"/>.
/// </para>
/// </remarks>
internal static class WorldBinaryFormat
{
  /// <summary>File signature: ASCII <c>"LILW"</c>.</summary>
  public static readonly byte[] Magic = [0x4C, 0x49, 0x4C, 0x57];

  /// <summary>Version of the format written and accepted by this library.</summary>
  public const ushort FormatVersion = 1;

  /// <summary>Size of a serialized <see cref="System.Guid"/> in bytes.</summary>
  public const int GuidSize = 16;

  /// <summary>Size of a serialized <c>int</c> in bytes.</summary>
  public const int IntSize = 4;

  /// <summary>Size of a serialized element count (<c>int</c>) in bytes.</summary>
  public const int CountSize = IntSize;

  /// <summary>Size of a serialized flag in bytes.</summary>
  public const int FlagSize = 1;

  /// <summary>Size of a serialized enum value in bytes.</summary>
  public const int EnumSize = 1;

  #region Graph sizes

  /// <summary>
  /// Smallest serialized node: id, relative size, max edges, secret flag, style-group presence
  /// flag, POI count, reach count, open-reach count and build order.
  /// </summary>
  public const int MinNodeSize = GuidSize + IntSize + IntSize + FlagSize + FlagSize + CountSize + CountSize + CountSize + IntSize;

  /// <summary>Smallest serialized POI: id, type and name presence flag.</summary>
  public const int MinPoiSize = GuidSize + EnumSize + FlagSize;

  /// <summary>Smallest serialized reach entry: key and the count of its list.</summary>
  public const int MinReachEntrySize = GuidSize + CountSize;

  /// <summary>Smallest serialized edge: id, from, to, direction, chokepoint and secret flags, condition count.</summary>
  public const int MinEdgeSize = GuidSize * 3 + EnumSize + FlagSize + FlagSize + CountSize;

  /// <summary>Serialized condition (always this size): type and required POI.</summary>
  public const int MinConditionSize = EnumSize + GuidSize;

  #endregion

  #region Map sizes

  /// <summary>Size of a serialized <c>ushort</c> in bytes.</summary>
  public const int UShortSize = 2;

  /// <summary>Size of a serialized <c>long</c> in bytes.</summary>
  public const int LongSize = 8;

  /// <summary>Size of a serialized <c>float</c> in bytes.</summary>
  public const int FloatSize = 4;

  /// <summary>Serialized <c>LilPoint</c>: X, Y, Z.</summary>
  public const int PointSize = IntSize * 3;

  /// <summary>Serialized <c>LilBox</c>: min and size.</summary>
  public const int BoxSize = PointSize * 2;

  /// <summary>Serialized <c>LilFaceRect</c>: axis, plane, min U, min V, size U, size V.</summary>
  public const int FaceRectSize = EnumSize + IntSize * 5;

  /// <summary>Serialized <c>LilInset</c>: four floats.</summary>
  public const int InsetSize = FloatSize * 4;

  /// <summary>Serialized <c>Vector3</c>.</summary>
  public const int Vector3Size = FloatSize * 3;

  /// <summary>Serialized <c>Quaternion</c>.</summary>
  public const int QuaternionSize = FloatSize * 4;

  /// <summary>Serialized <c>LilPortalEnd</c>: space id, rect, side.</summary>
  public const int PortalEndSize = IntSize + FaceRectSize + EnumSize;

  /// <summary>Smallest serialized string: an empty string's one-byte length prefix.</summary>
  public const int MinStringSize = 1;

  /// <summary>Serialized boundary type: kind, flags, thickness, key.</summary>
  public const int BoundaryTypeSize = EnumSize + EnumSize + FloatSize + IntSize;

  /// <summary>Serialized finish: key.</summary>
  public const int FinishSize = IntSize;

  /// <summary>Smallest serialized entity type: box, inner box, map collision count, occupancy, rest faces, key, surface count, hold count.</summary>
  public const int MinEntityTypeSize = Vector3Size * 4 + EnumSize * 2 + IntSize + CountSize * 3;

  /// <summary>Serialized map collision box: min and max corner, clear flag.</summary>
  public const int MapCollisionSize = Vector3Size * 2 + FlagSize;

  /// <summary>Serialized entity surface: min and max corner, face.</summary>
  public const int EntitySurfaceSize = Vector3Size * 2 + EnumSize;

  /// <summary>
  /// Smallest serialized space: removed flag, bounds presence flag, and the three counts of its grid block
  /// (geometry chunks, owner chunks, chunk revisions; written after the objects, but part of the same section).
  /// </summary>
  public const int MinSpaceSize = FlagSize + FlagSize + CountSize * 3;

  /// <summary>
  /// Smallest serialized area: removed, parent, depth, priority, space, role, bounds presence,
  /// theme, subtheme, zone, builder, seed, five list counts, state, stage, degeneration and wear presence.
  /// </summary>
  public const int MinAreaSize = FlagSize + IntSize * 4 + EnumSize + FlagSize + IntSize * 4 + LongSize + CountSize * 5 + EnumSize + IntSize + FlagSize * 2;

  /// <summary>Smallest serialized facade: rect, front, bay count.</summary>
  public const int MinFacadeSize = FaceRectSize + EnumSize + CountSize;

  /// <summary>
  /// Smallest serialized opening: removed, space, rect, kind, inset, frame, frame protrusion, passage, lock count, secret,
  /// passable-from, asset, front, mirrored, two dressings and their depths.
  /// </summary>
  public const int MinOpeningSize = FlagSize + IntSize + FaceRectSize + EnumSize + InsetSize * 2 + FloatSize + IntSize + CountSize + FlagSize + EnumSize
    + IntSize + EnumSize + FlagSize + IntSize * 2 + FloatSize * 2;

  /// <summary>
  /// Smallest serialized feature: removed, space, kind, box, direction presence, mount, shape, outer min, outer max,
  /// inner min, inner max.
  /// </summary>
  public const int MinFeatureSize = FlagSize + IntSize + EnumSize + BoxSize + FlagSize + EnumSize + EnumSize + Vector3Size * 4;

  /// <summary>
  /// Smallest serialized passage: removed, two areas, region presence, kind, direction, required,
  /// secret, edge presence, state, three list counts.
  /// </summary>
  public const int MinPassageSize = FlagSize + IntSize * 2 + FlagSize + EnumSize * 2 + FlagSize * 2 + FlagSize + EnumSize + CountSize * 3;

  /// <summary>Serialized portal: removed, two ends, turn, direction.</summary>
  public const int PortalSize = FlagSize + PortalEndSize * 2 + EnumSize * 2;

  /// <summary>Smallest serialized entity: removed, kind, type, space, position, rotation, anchor, mount, support, hold, POI and variant presence.</summary>
  public const int MinEntitySize = FlagSize + EnumSize + UShortSize + IntSize + Vector3Size + QuaternionSize + PointSize + EnumSize + IntSize + FlagSize * 3;

  /// <summary>Serialized object reference: object kind, id.</summary>
  public const int ObjectRefSize = EnumSize + IntSize;

  /// <summary>Serialized object link: removed, kind, two object references.</summary>
  public const int ObjectLinkSize = FlagSize + EnumSize + ObjectRefSize * 2;

  /// <summary>
  /// Smallest serialized piece: asset key, variant, space, position, rotation, scale, and its source
  /// (kind, box and rect presence flags, id), then its three finishes, color seed and hidden sides.
  /// </summary>
  public const int MinPieceSize = IntSize * 3 + Vector3Size + QuaternionSize + Vector3Size + EnumSize + FlagSize * 2 + IntSize + UShortSize * 3 + IntSize + EnumSize;

  /// <summary>Serialized cell: fill, shape, material, feature.</summary>
  public const int CellSize = EnumSize + EnumSize + UShortSize + IntSize;

  /// <summary>Serialized face: boundary type, finish A, finish B, dominant side, opening (11 bytes; 12 in memory with padding).</summary>
  public const int FaceSize = UShortSize * 3 + EnumSize + IntSize;

  /// <summary>Byte of a face without a dominant side of its own.</summary>
  public const byte FaceDominantNone = 0;

  /// <summary>Byte of a face whose side A is dominant.</summary>
  public const byte FaceDominantA = 1;

  /// <summary>Byte of a face whose side B is dominant.</summary>
  public const byte FaceDominantB = 2;

  /// <summary>Serialized owner id.</summary>
  public const int OwnerSize = IntSize;

  /// <summary>Body of a geometry chunk: all cells, then all faces.</summary>
  public const int GeometryBodySize = ChunkAddressing.CellsPerChunk * CellSize + ChunkAddressing.FacesPerChunk * FaceSize;

  /// <summary>Body of an owner chunk: all owner ids.</summary>
  public const int OwnerBodySize = ChunkAddressing.CellsPerChunk * OwnerSize;

  /// <summary>Serialized geometry chunk: key and body.</summary>
  public const int GeometryChunkSize = PointSize + GeometryBodySize;

  /// <summary>Serialized owner chunk: key and body.</summary>
  public const int OwnerChunkSize = PointSize + OwnerBodySize;

  /// <summary>Serialized chunk revision: key and revision.</summary>
  public const int ChunkRevisionSize = PointSize + LongSize;

  #endregion

  /// <summary>
  /// Strings longer than this many bytes are read in chunks of this size, so memory grows only as
  /// bytes actually arrive (a declared section length is not proof that the bytes exist).
  /// </summary>
  public const int StringChunkSize = 4096;

  /// <summary>
  /// Largest initial capacity reserved for a list read from data. Larger lists still load, but
  /// grow as elements actually arrive, so a corrupt count cannot force a huge allocation.
  /// </summary>
  public const int MaxInitialCapacity = 1024;

  /// <summary>Byte value of a <see langword="false"/> flag.</summary>
  public const byte FlagFalse = 0;

  /// <summary>Byte value of a <see langword="true"/> flag.</summary>
  public const byte FlagTrue = 1;

  /// <summary>
  /// UTF-8 without byte order mark that throws on invalid bytes, so corrupt strings are reported
  /// instead of silently replaced.
  /// </summary>
  public static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

  /// <summary>Section identifiers, in the order the sections appear in the data.</summary>
  public enum EnSection : byte
  {
    /// <summary>End marker after the last section; carries no length or payload.</summary>
    End = 0,
    /// <summary>World-level values: <c>LilWorld.Phase</c>.</summary>
    World = 1,
    /// <summary>
    /// What the world was generated from: <c>LilWorldMeta.Props</c>, then <c>LilWorldMeta.Config</c>, each a presence flag
    /// and, when present, a string with its JSON on one line (see <see cref="Api.Serializers.LevelGenSerializer"/>). Last
    /// <c>LilWorldMeta.Catalog</c>: a presence flag and, when present, such strings for its assets and degeneration, then the
    /// number of themes and one string per theme, in key order.
    /// </summary>
    Meta = 2,
    /// <summary>
    /// Statistics: <c>LilStats.Steps</c>, <c>LilStats.GraphFallbacks</c>, <c>LilStats.PortalFallbacks</c>,
    /// <c>LilStats.FixturesLeftOut</c>.
    /// </summary>
    Stats = 3,
    /// <summary>Level graph: nodes with their POIs and reach metadata, then edges.</summary>
    Graph = 4,
    /// <summary>
    /// Map: strings, tables, space headers, object lists, then the chunk grids of every space
    /// (bulk last). See <see cref="MapBinaryWriter"/>.
    /// </summary>
    Map = 5,
  }
}
