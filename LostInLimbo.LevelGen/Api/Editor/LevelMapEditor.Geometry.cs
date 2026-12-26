using System;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Geometry writes: cells (keeping space bounds tight) and faces.</summary>
public sealed partial class LevelMapEditor
{
  #region Cells

  /// <summary>Write one cell, keeping the space's bounds tight.</summary>
  /// <remarks>Feature cells are written only by features; a cell of a feature can't be overwritten (remove the feature first).</remarks>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="cell">Cell coordinates within the coordinate limits.</param>
  /// <param name="value">New cell: canonical, not <see cref="EnCellFill.Feature"/>, material within the finish table.</param>
  /// <exception cref="ArgumentException">The space is unknown or removed, or the cell is not canonical or is a feature cell.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The cell lies outside the coordinate limits, or the material outside the finish table.</exception>
  /// <exception cref="InvalidOperationException">The cell currently belongs to a feature.</exception>
  public void SetCell(int spaceId, LilPoint cell, LilCell value)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckCellInLimits(cell, nameof(cell));
    CheckCellValue(value, nameof(value));
    var current = space.GetCell(cell);
    CheckNotFeature(current, cell);
    WriteCellTracked(space, cell, current, value);
  }

  /// <summary>Write every cell of a box, keeping the space's bounds tight.</summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="box">Box within the coordinate limits.</param>
  /// <param name="value">New cell; see <see cref="SetCell"/>.</param>
  /// <exception cref="ArgumentException">The space is unknown or removed, the box is invalid or outside the limits, or
  /// the cell is not canonical or is a feature cell.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The material lies outside the finish table.</exception>
  /// <exception cref="InvalidOperationException">A cell of the box belongs to a feature.</exception>
  public void FillCells(int spaceId, LilBox box, LilCell value)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckBox(box, nameof(box));
    CheckCellValue(value, nameof(value));
    // A fast scan by chunk; only when it finds a feature cell, the scan in cell order names the first one.
    if (AnyFeatureCell(space, box))
      foreach (var cell in box.Cells()) CheckNotFeature(space.GetCell(cell), cell);

    // Everything is checked; from here on the call only writes.
    WriteCells(space, box, value, null);
  }

  /// <summary>Whether a box holds a feature cell.</summary>
  private static bool AnyFeatureCell(LilSpace space, LilBox box)
  {
    foreach (var (key, part) in ChunkAddressing.ChunkParts(box))
    {
      if (!space.Geometry.TryGet(key, out var chunk)) continue;
      var cells = chunk.Cells;
      var (min, max) = (part.Min, part.Max);
      for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
      {
        var row = ChunkAddressing.LocalIndex(new LilPoint(min.X, y, z));
        for (var index = row; index < row + max.X - min.X; index++)
          if (cells[index].Fill == EnCellFill.Feature) return true;
      }
    }
    return false;
  }

  /// <summary>
  /// Write a checked value to every cell of a box (or only to the cells equal to <paramref name="onlyWhere"/>), with
  /// the bookkeeping of <see cref="WriteCellTracked"/>: chunk part by chunk part, each chunk looked up once and
  /// stamped once if anything changed, bounds batched.
  /// </summary>
  private void WriteCells(LilSpace space, LilBox box, LilCell value, LilCell? onlyWhere)
  {
    _bounds.BeginBatch();
    try
    {
      foreach (var (key, part) in ChunkAddressing.ChunkParts(box)) WriteCellsInPart(space, key, part, value, onlyWhere);
    }
    finally
    {
      _bounds.EndBatch();
    }
  }

  /// <summary>The cells of one chunk part for <see cref="WriteCells"/>.</summary>
  private void WriteCellsInPart(LilSpace space, LilPoint key, LilBox part, LilCell value, LilCell? onlyWhere)
  {
    var cells = space.Geometry.TryGet(key, out var geometryChunk) ? geometryChunk.Cells : null;
    var owners = space.Owners.TryGet(key, out var ownerChunk) ? ownerChunk.Owner : null;
    var changed = false;
    var (min, max) = (part.Min, part.Max);
    for (var z = min.Z; z < max.Z; z++)
    for (var y = min.Y; y < max.Y; y++)
    {
      var row = ChunkAddressing.LocalIndex(new LilPoint(min.X, y, z)) - min.X;
      for (var x = min.X; x < max.X; x++)
      {
        var index = row + x;
        var current = cells is null ? default : cells[index];
        if (current == value || (onlyWhere is { } only && current != only)) continue;
        // A change from a missing chunk (empty cells) writes a non-empty cell, so the chunk is created only when needed.
        cells ??= space.Geometry.GetOrCreate(key).Cells;
        var owned = owners is not null && owners[index] != 0;
        cells[index] = value;
        _bounds.UpdateInUse(space, new LilPoint(x, y, z), current.Fill != EnCellFill.Empty || owned, value.Fill != EnCellFill.Empty || owned);
        changed = true;
      }
    }
    if (changed) space.MarkChunk(key, Map.Revision);
  }

  /// <summary>Write a checked cell and update the space's in-use counts.</summary>
  private void WriteCellTracked(LilSpace space, LilPoint cell, LilCell current, LilCell value)
  {
    if (current == value) return;
    var owned = space.GetOwner(cell) != 0;
    space.WriteCell(cell, value);
    _bounds.UpdateInUse(space, cell, current.Fill != EnCellFill.Empty || owned, value.Fill != EnCellFill.Empty || owned);
    Touch(space, cell);
  }

  /// <summary>Reject a cell value the editor can't write.</summary>
  private void CheckCellValue(LilCell value, string paramName)
  {
    if (!value.IsCanonical) throw new ArgumentException(Invariant($"Cell {value} is not canonical."), paramName);
    if (value.Fill == EnCellFill.Feature) throw new ArgumentException("Feature cells are written only by features.", paramName);
    if (value.Material >= Map.Finishes.Count)
      throw new ArgumentOutOfRangeException(paramName, value.Material,
        Invariant($"Material {value.Material} is outside the finish table ({Map.Finishes.Count} entries)."));
  }

  /// <summary>Reject overwriting a feature's cell.</summary>
  private static void CheckNotFeature(LilCell current, LilPoint cell)
  {
    if (current.Fill == EnCellFill.Feature)
      throw new InvalidOperationException(Invariant($"Cell {MapText.Format(cell)} belongs to feature {current.Feature}; remove the feature first."));
  }

  #endregion

  #region Faces

  /// <summary>Write one face's boundary type and finishes. Faces never change bounds.</summary>
  /// <remarks>Openings are stamped and cleared only by opening methods, so <paramref name="value"/> keeps the face's current opening.</remarks>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="face">Face within the coordinate limits (planes up to <c>MaxCoordinate</c>).</param>
  /// <param name="value">New face: table indices in range, <see cref="LilFace.Opening"/> equal to the face's current one.</param>
  /// <exception cref="ArgumentException">The space is unknown or removed, or <paramref name="value"/> changes the face's opening.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The face lies outside the limits or has an undefined axis, or a table index is out of range.</exception>
  public void SetFace(int spaceId, LilFaceRef face, LilFace value)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    LilSpace.CheckAxis(face.Axis, nameof(face));
    if (!face.IsWithinLimits) throw new ArgumentOutOfRangeException(nameof(face), face, "Face is outside the coordinate limits.");
    CheckFaceValue(value, nameof(value));
    CheckSameOpening(space.GetFace(face), value, face);
    space.WriteFace(face, value);
    Touch(space, face.Cell);
  }

  /// <summary>Write every face of a rect; see <see cref="SetFace"/>.</summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="rect">Rect within the coordinate limits.</param>
  /// <param name="value">New face; its opening must equal every face's current one.</param>
  /// <exception cref="ArgumentException">The space is unknown or removed, the rect is invalid, has an undefined axis or
  /// lies outside the limits, or <paramref name="value"/> changes a face's opening.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A table index is out of range.</exception>
  public void FillFaces(int spaceId, LilFaceRect rect, LilFace value)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckRect(rect, nameof(rect));
    CheckFaceValue(value, nameof(value));
    // A fast scan by chunk; only when it finds another opening, the scan in face order names the first face.
    if (AnyOtherOpening(space, rect, value.Opening))
      foreach (var face in rect.Faces()) CheckSameOpening(space.GetFace(face), value, face);
    space.FillFaces(rect, value);
    TouchFaces(space, rect);
  }

  /// <summary>Whether a face of a rect has an opening other than <paramref name="opening"/>.</summary>
  private static bool AnyOtherOpening(LilSpace space, LilFaceRect rect, int opening)
  {
    var axis = rect.Axis;
    // The faces of a rect are owned by the cells on its side B.
    foreach (var (key, part) in ChunkAddressing.ChunkParts(rect.GetCells(EnFaceSide.B)))
    {
      // A missing chunk holds open faces (opening 0).
      if (!space.Geometry.TryGet(key, out var chunk))
      {
        if (opening != 0) return true;
        continue;
      }
      var faces = chunk.Faces;
      var (min, max) = (part.Min, part.Max);
      for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
      {
        var row = ChunkAddressing.LocalIndex(new LilPoint(min.X, y, z));
        for (var index = row; index < row + max.X - min.X; index++)
          if (faces[LilGeometryChunk.FaceIndex(index, axis)].Opening != opening) return true;
      }
    }
    return false;
  }

  /// <summary>Reject a face value with a table index out of range.</summary>
  private void CheckFaceValue(LilFace value, string paramName)
  {
    if (value.BoundaryType >= Map.BoundaryTypes.Count)
      throw new ArgumentOutOfRangeException(paramName, value.BoundaryType,
        Invariant($"Boundary type {value.BoundaryType} is outside the table ({Map.BoundaryTypes.Count} entries)."));
    if (value.FinishA >= Map.Finishes.Count || value.FinishB >= Map.Finishes.Count)
      throw new ArgumentOutOfRangeException(paramName, value, Invariant($"A finish of {value} is outside the finish table ({Map.Finishes.Count} entries)."));
  }

  /// <summary>Reject a face write that would stamp or clear an opening.</summary>
  private static void CheckSameOpening(LilFace current, LilFace value, LilFaceRef face)
  {
    if (current.Opening != value.Opening)
      throw new ArgumentException(
        Invariant($"Face {MapText.Describe(face)} has opening {current.Opening}; face writes keep it (got {value.Opening})."), "value");
  }

  #endregion
}
