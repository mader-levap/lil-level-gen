using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;

namespace LostInLimbo.LevelGen.Pictures.Scenes;

/// <summary>
/// A small arrangement of walls, slabs and openings, and the boxes the library makes of it. The boxes come from the
/// library's own realization of a real map, so a picture shows what the editor app would draw. Deterministic.
/// </summary>
internal sealed class Scene
{
  /// <summary>Cells the map owns around the outermost faces.</summary>
  private const int Margin = 2;

  /// <summary>Id of the map's only space.</summary>
  private const int SpaceId = 1;

  /// <summary>Panels, by face.</summary>
  private readonly Dictionary<LilFaceRef, PanelType> _panels = new();

  /// <summary>The panels' faces in the order added (a dictionary's order isn't promised).</summary>
  private readonly List<LilFaceRef> _order = [];

  /// <summary>Openings.</summary>
  private readonly List<(LilFaceRect Rect, EnOpeningKind Kind)> _openings = [];

  /// <summary>Create an empty scene.</summary>
  /// <param name="name">Name, unique in its picture; without white space.</param>
  public Scene(string name)
  {
    if (string.IsNullOrEmpty(name) || name.Any(char.IsWhiteSpace)) throw new ArgumentException($"Scene name '{name}' is empty or has white space.", nameof(name));
    Name = name;
  }

  /// <summary>Name of the scene.</summary>
  public string Name { get; }

  /// <summary>Add walls and slabs.</summary>
  /// <param name="faces">Their faces; none may be there already.</param>
  /// <param name="type">Their type; null for <see cref="PanelType.Wall"/> and <see cref="PanelType.Slab"/> by direction.</param>
  /// <returns>This scene.</returns>
  public Scene Add(IEnumerable<LilFaceRef> faces, PanelType? type = null)
  {
    foreach (var face in faces)
    {
      if (!_panels.TryAdd(face, type ?? (face.Axis == EnDimension.Z ? PanelType.Slab : PanelType.Wall)))
        throw new ArgumentException($"Scene '{Name}' already has a panel at {face}.", nameof(faces));
      _order.Add(face);
    }
    return this;
  }

  /// <summary>Take walls and slabs out again.</summary>
  /// <param name="faces">Their faces; each must be there.</param>
  /// <returns>This scene.</returns>
  public Scene Remove(IEnumerable<LilFaceRef> faces)
  {
    foreach (var face in faces)
    {
      if (!_panels.Remove(face)) throw new ArgumentException($"Scene '{Name}' has no panel to remove at {face}.", nameof(faces));
      _order.Remove(face);
    }
    return this;
  }

  /// <summary>Cut a hole, door or window.</summary>
  /// <param name="rect">Its faces; each must have a panel.</param>
  /// <param name="kind">Its kind.</param>
  /// <returns>This scene.</returns>
  public Scene Cut(LilFaceRect rect, EnOpeningKind kind)
  {
    _openings.Add((rect, kind));
    return this;
  }

  /// <summary>Build the map, realize it and collect its boxes.</summary>
  /// <returns>One box per panel, door, window and filler, in the library's order.</returns>
  /// <exception cref="InvalidOperationException">The scene is empty, or an opening lies where a panel is missing.</exception>
  public IReadOnlyList<SceneBox> Boxes()
  {
    if (_order.Count == 0) throw new InvalidOperationException($"Scene '{Name}' is empty.");
    var editor = new LevelMapEditor(new LilMap(), SpaceId);
    var area = editor.AddArea(new LilAreaSpec { SpaceId = editor.AddSpace(), Tags = ["room"] });
    editor.FillOwners(SpaceId, Bounds(), area);
    var types = _order.Select(face => _panels[face]).Distinct().ToDictionary(type => type, type => AddType(editor, type));
    foreach (var face in _order) editor.SetFace(SpaceId, face, types[_panels[face]]);
    foreach (var (rect, kind) in _openings)
    {
      for (var v = rect.MinV; v < rect.MaxV; v++)
        for (var u = rect.MinU; u < rect.MaxU; u++)
          if (!_panels.ContainsKey(rect.GetFace(u, v))) throw new InvalidOperationException($"Scene '{Name}' has no panel at {rect.GetFace(u, v)} for its {kind}.");
      editor.AddOpening(new LilOpeningSpec { SpaceId = SpaceId, Rect = rect, Kind = kind });
    }
    MapRealizerPlaceholder.Realize(editor);
    return editor.Map.Pieces.Select(piece => ToBox(editor.Map, piece)).ToList();
  }

  #region Helpers

  /// <summary>The cells around every face, with a margin.</summary>
  private LilBox Bounds()
  {
    var (min, max) = (_order[0].Cell, _order[0].Cell);
    foreach (var face in _order)
    {
      min = new LilPoint(Math.Min(min.X, face.Cell.X), Math.Min(min.Y, face.Cell.Y), Math.Min(min.Z, face.Cell.Z));
      max = new LilPoint(Math.Max(max.X, face.Cell.X), Math.Max(max.Y, face.Cell.Y), Math.Max(max.Z, face.Cell.Z));
    }
    const int grow = 2 * Margin + 1;
    return new LilBox(new LilPoint(min.X - Margin, min.Y - Margin, min.Z - Margin), new LilPoint(max.X - min.X + grow, max.Y - min.Y + grow, max.Z - min.Z + grow));
  }

  /// <summary>Add a panel type to the map; returns a face of it.</summary>
  private LilFace AddType(LevelMapEditor editor, PanelType type)
  {
    var isSlab = _panels.Any(panel => panel.Value == type && panel.Key.Axis == EnDimension.Z);
    var id = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = type.Key, Kind = isSlab ? EnBoundaryKind.Slab : EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = type.Thickness,
    });
    return new LilFace(id, editor.AddFinish(type.FinishMinus), editor.AddFinish(type.FinishPlus), 0);
  }

  /// <summary>The box of a piece.</summary>
  private static SceneBox ToBox(LilMap map, LilPiece piece)
  {
    var key = map.Strings[piece.AssetKey];
    string Finish(ushort finish) => map.Strings[map.Finishes[finish].Key];
    if (key is MapRealizerPlaceholder.FillerKey or MapRealizerPlaceholder.Filler3Key)
      return new SceneBox(EnBoxKind.Filler, piece.Position, piece.Position + piece.Scale, Finish(piece.Finishes.X), Finish(piece.Finishes.Y), Finish(piece.Finishes.Z));

    var isOpening = piece.Source.Kind == EnPieceSource.Opening;
    var rect = isOpening ? map.Openings[piece.Source.Id - 1].Rect : piece.Source.Rect!.Value; // a face's piece always has its rect
    var space = map.Spaces[piece.SpaceId - 1];
    // An opening is as deep as the thickest panel it cuts.
    var half = (from v in Enumerable.Range(rect.MinV, rect.SizeV) from u in Enumerable.Range(rect.MinU, rect.SizeU)
      select map.BoundaryTypes[space.GetFace(rect.GetFace(u, v)).BoundaryType].Thickness / 2).Max();
    var min = piece.Position - Unit(rect.Axis) * half;
    var max = piece.Position + Unit(rect.Axis) * half + Unit(rect.Axis.GetU()) * piece.Scale.X + Unit(rect.Axis.GetV()) * piece.Scale.Z;
    // Views look from plus, so they show the plus side.
    var finish = isOpening ? map.Openings[piece.Source.Id - 1].Kind == EnOpeningKind.Doorway ? "door" : "window" : Finish(space.GetFace(rect.GetFace(rect.MinU, rect.MinV)).FinishB);
    return new SceneBox(isOpening ? EnBoxKind.Opening : EnBoxKind.Panel, min, max, finish, finish, finish);
  }

  /// <summary>Unit vector along an axis.</summary>
  private static Vector3 Unit(EnDimension axis) => axis switch
  {
    EnDimension.X => Vector3.UnitX,
    EnDimension.Y => Vector3.UnitY,
    _ => Vector3.UnitZ,
  };

  #endregion
}
