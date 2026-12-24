using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;

namespace LostInLimbo.LevelGen.Pictures.Scenes;

/// <summary>
/// A small arrangement of walls, slabs and openings, and the boxes the library makes of it. The boxes come from the
/// library's own realization of a real map, so a picture shows what the editor app would draw. Deterministic.
/// </summary>
/// <remarks>
/// Finishes are custom colors (<see cref="SceneFinish"/>): walls the wall's on both sides; a slab's top the floor's with
/// inside above it, else the roof's; its bottom the ceiling's with inside below it, else the fundament's (under a ground
/// floor or a canopy). A panel shows each side's finish on its own half of its thickness, as the editor app draws it.
/// Inside are the cells the faces ever added enclose: panels taken out again leave holes in the house, not outside. A
/// scene that encloses nothing is all outside.
/// </remarks>
internal sealed class Scene
{
  /// <summary>Cells a scene's area owns around its outermost faces.</summary>
  private const int Margin = 2;

  /// <summary>Smallest gap between scenes in one map, cells: their areas, margins included, must not overlap.</summary>
  public const int MinGap = 2 * Margin + 1;

  /// <summary>Id of the map's only space.</summary>
  private const int SpaceId = 1;

  /// <summary>Panels, by face.</summary>
  private readonly Dictionary<LilFaceRef, PanelType> _panels = new();

  /// <summary>The panels' faces in the order added (a dictionary's order isn't promised).</summary>
  private readonly List<LilFaceRef> _order = [];

  /// <summary>Every face ever added, also those removed again: what tells inside from outside.</summary>
  private readonly HashSet<LilFaceRef> _shell = [];

  /// <summary>Openings in the order added; checked against the panels when the map is built.</summary>
  private readonly List<(LilFaceRect Rect, EnOpeningKind Kind)> _openings = [];

  /// <summary>Create an empty scene.</summary>
  /// <param name="name">Name, unique in its picture; without white space, which separates the fields of a <see cref="BoxFile"/>.</param>
  /// <exception cref="ArgumentException">The name is empty or has white space.</exception>
  public Scene(string name)
  {
    if (string.IsNullOrEmpty(name) || name.Any(char.IsWhiteSpace))
      throw new ArgumentException($"Scene name '{name}' is empty or has white space.", nameof(name));
    Name = name;
  }

  /// <summary>Name of the scene.</summary>
  public string Name { get; }

  /// <summary>Add walls and slabs.</summary>
  /// <param name="faces">Their faces; none may be there already.</param>
  /// <param name="type">Their type; null for <see cref="PanelType.Wall"/> and <see cref="PanelType.Slab"/> by direction.</param>
  /// <returns>This scene.</returns>
  /// <exception cref="ArgumentException">A face already has a panel, or the type is for faces of the other direction.</exception>
  public Scene Add(IEnumerable<LilFaceRef> faces, PanelType? type = null)
  {
    foreach (var face in faces)
    {
      var isSlab = face.Axis == EnDimension.Z;
      var panel = type ?? (isSlab ? PanelType.Slab : PanelType.Wall);
      if (panel.IsSlab != isSlab)
        throw new ArgumentException($"Scene '{Name}': panel type '{panel.Key}' is for {(panel.IsSlab ? "slabs" : "walls")}, not for {face}.", nameof(type));
      if (!_panels.TryAdd(face, panel))
        throw new ArgumentException($"Scene '{Name}' already has a panel at {face}.", nameof(faces));
      _order.Add(face);
      _shell.Add(face);
    }
    return this;
  }

  /// <summary>Take walls and slabs out again.</summary>
  /// <param name="faces">Their faces; each must be there.</param>
  /// <returns>This scene.</returns>
  /// <exception cref="ArgumentException">A face has no panel.</exception>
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
  /// <param name="rect">Its faces; each must have a panel, all of one type. Checked when the map is built, not here.</param>
  /// <param name="kind">Its kind.</param>
  /// <returns>This scene.</returns>
  public Scene Cut(LilFaceRect rect, EnOpeningKind kind)
  {
    _openings.Add((rect, kind));
    return this;
  }

  /// <summary>Build the map, realize it and collect its boxes.</summary>
  /// <returns>
  /// One box per door, window and filler, and per panel (two, split at its plane, where its sides' finishes differ), in the
  /// library's order. A hole has none.
  /// </returns>
  /// <exception cref="InvalidOperationException">The scene is empty, or an opening lies where a panel is missing or types mix.</exception>
  public IReadOnlyList<SceneBox> Boxes()
  {
    return BoxesOf(BuildMap([this], 0));
  }

  /// <summary>The boxes of a realized map's pieces, as <see cref="Boxes"/> gives them.</summary>
  /// <param name="map">A map from <see cref="BuildMap"/>.</param>
  /// <returns>The boxes, in the order of the pieces.</returns>
  public static IReadOnlyList<SceneBox> BoxesOf(LilMap map) =>
    map.Pieces.SelectMany((piece, index) => ToBoxes(map, piece).Select(box => box with { Piece = index })).ToList();

  /// <summary>
  /// Build one realized map of scenes set in a row along +X: the first stays where it is, each next one has its first
  /// faces <paramref name="gap"/> cells past the last ones of the scene before. All share one space; each scene has its
  /// own area, which owns the cells around its faces with a margin of <see cref="Margin"/>. Cells between those areas stay
  /// free void. Deterministic.
  /// </summary>
  /// <param name="scenes">Scenes, in order along +X; none may be empty.</param>
  /// <param name="gap">
  /// Empty cells between two scenes; one fewer after a scene that ends in a slab without a wall at its edge. At least
  /// <see cref="MinGap"/> when there are two or more scenes, otherwise at least 0.
  /// </param>
  /// <returns>The realized map.</returns>
  /// <exception cref="ArgumentException">No scenes, or the gap is too small.</exception>
  /// <exception cref="InvalidOperationException">
  /// A scene is empty, an opening lies where a panel is missing or types mix, or two different types share a key.
  /// </exception>
  public static LilMap BuildMap(IReadOnlyList<Scene> scenes, int gap)
  {
    if (scenes.Count == 0) throw new ArgumentException("A map needs a scene.", nameof(scenes));
    var minGap = scenes.Count > 1 ? MinGap : 0;
    if (gap < minGap) throw new ArgumentOutOfRangeException(nameof(gap), gap, $"The gap between scenes must be at least {minGap}.");
    var panels = new List<(LilFaceRef Face, PanelType Type, string FinishA, string FinishB)>();
    var extents = new List<LilBox>();
    var openings = new List<(LilFaceRect Rect, EnOpeningKind Kind)>();
    int? nextX = null;
    foreach (var scene in scenes)
    {
      if (scene._order.Count == 0) throw new InvalidOperationException($"Scene '{scene.Name}' is empty.");
      var (minX, maxX) = (scene._order.Min(face => face.Cell.X), scene._order.Max(face => face.Cell.X));
      var shift = nextX is { } x ? x - minX : 0;
      nextX = maxX + shift + gap;
      var inside = scene.Inside();
      foreach (var face in scene._order)
      {
        var (finishA, finishB) = Finishes(face, inside);
        panels.Add((Shift(face, shift), scene._panels[face], finishA, finishB));
      }
      extents.Add(Bounds(scene._order.Select(face => Shift(face, shift))));
      foreach (var (rect, kind) in scene._openings)
      {
        for (var v = rect.MinV; v < rect.MaxV; v++)
          for (var u = rect.MinU; u < rect.MaxU; u++)
            if (!scene._panels.ContainsKey(rect.GetFace(u, v)))
              throw new InvalidOperationException($"Scene '{scene.Name}' has no panel at {rect.GetFace(u, v)} for its {kind}.");
        openings.Add((LilFaceRect.FromFace(Shift(rect.GetFace(rect.MinU, rect.MinV), shift)) with { SizeU = rect.SizeU, SizeV = rect.SizeV }, kind));
      }
    }

    var editor = new LevelMapEditor(new LilMap(), SpaceId);
    editor.AddSpace();
    foreach (var extent in extents) editor.FillOwners(SpaceId, extent, editor.AddArea(new LilAreaSpec { SpaceId = SpaceId, Tags = ["s.room"] }));
    var types = panels.Select(panel => panel.Type).Distinct()
      .ToDictionary(type => type, type => AddType(editor, type));
    var looks = new Dictionary<(PanelType, string, string), LilFace>();
    foreach (var (face, type, finishA, finishB) in panels)
    {
      if (!looks.TryGetValue((type, finishA, finishB), out var look))
        looks[(type, finishA, finishB)] = look = new LilFace(types[type], editor.AddFinish(finishA), editor.AddFinish(finishB), 0);
      editor.SetFace(SpaceId, face, look);
    }
    foreach (var (rect, kind) in openings) editor.AddOpening(new LilOpeningSpec { SpaceId = SpaceId, Rect = rect, Kind = kind });
    MapRealizerPlaceholder.Realize(editor);
    return editor.Map;
  }

  #region Helpers

  /// <summary>A face moved along X.</summary>
  private static LilFaceRef Shift(LilFaceRef face, int x) => face with { Cell = face.Cell.Move(EnDimension.X, x) };

  /// <summary>The cells around every face, with a margin on each side; on the plus sides one cell more, past a wall's plane.</summary>
  private static LilBox Bounds(IEnumerable<LilFaceRef> faces)
  {
    var (min, max) = (new LilPoint(int.MaxValue, int.MaxValue, int.MaxValue), new LilPoint(int.MinValue, int.MinValue, int.MinValue));
    foreach (var face in faces)
    {
      min = new LilPoint(Math.Min(min.X, face.Cell.X), Math.Min(min.Y, face.Cell.Y), Math.Min(min.Z, face.Cell.Z));
      max = new LilPoint(Math.Max(max.X, face.Cell.X), Math.Max(max.Y, face.Cell.Y), Math.Max(max.Z, face.Cell.Z));
    }
    const int grow = 2 * Margin + 1;
    return new LilBox(
      new LilPoint(min.X - Margin, min.Y - Margin, min.Z - Margin),
      new LilPoint(max.X - min.X + grow, max.Y - min.Y + grow, max.Z - min.Z + grow));
  }

  /// <summary>
  /// The cells the shell encloses: those not reached from the edge of its bounds without crossing a face of the shell.
  /// </summary>
  private HashSet<LilPoint> Inside()
  {
    var bounds = Bounds(_shell);
    var max = new LilPoint(bounds.Min.X + bounds.Size.X, bounds.Min.Y + bounds.Size.Y, bounds.Min.Z + bounds.Size.Z);
    bool IsIn(LilPoint cell) =>
      cell.X >= bounds.Min.X && cell.Y >= bounds.Min.Y && cell.Z >= bounds.Min.Z && cell.X < max.X && cell.Y < max.Y && cell.Z < max.Z;
    // The bounds' corner lies in the margin, so outside every face.
    var outside = new HashSet<LilPoint> { bounds.Min };
    var todo = new Stack<LilPoint>([bounds.Min]);
    while (todo.Count > 0)
    {
      var cell = todo.Pop();
      foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
      {
        // Toward plus the face is the next cell's, toward minus this cell's.
        var (plus, minus) = (cell.Move(axis, 1), cell.Move(axis, -1));
        if (IsIn(plus) && !_shell.Contains(new LilFaceRef(plus, axis)) && outside.Add(plus)) todo.Push(plus);
        if (IsIn(minus) && !_shell.Contains(new LilFaceRef(cell, axis)) && outside.Add(minus)) todo.Push(minus);
      }
    }
    var inside = new HashSet<LilPoint>();
    for (var x = bounds.Min.X; x < max.X; x++)
      for (var y = bounds.Min.Y; y < max.Y; y++)
        for (var z = bounds.Min.Z; z < max.Z; z++)
          if (!outside.Contains(new LilPoint(x, y, z))) inside.Add(new LilPoint(x, y, z));
    return inside;
  }

  /// <summary>Finishes of a panel's minus (A) and plus (B) side, by whether the cell there is inside.</summary>
  private static (string A, string B) Finishes(LilFaceRef face, HashSet<LilPoint> inside)
  {
    // Walls have one color on both sides; a slab's top is a floor or a roof, its bottom a ceiling or the fundament, by
    // whether the cell on that side is inside.
    if (face.Axis != EnDimension.Z) return (SceneFinish.Wall, SceneFinish.Wall);
    var bottom = inside.Contains(face.Cell.Move(face.Axis, -1)) ? SceneFinish.Ceiling : SceneFinish.Fundament;
    return (bottom, inside.Contains(face.Cell) ? SceneFinish.Floor : SceneFinish.Roof);
  }

  /// <summary>Add a panel type to the map; returns its id.</summary>
  private static ushort AddType(LevelMapEditor editor, PanelType type) => editor.AddBoundaryType(new LilBoundaryTypeSpec
  {
    Key = type.Key, Kind = type.IsSlab ? EnBoundaryKind.Slab : EnBoundaryKind.Wall, Flags = PlaceholderRoom.ShellFlags, Thickness = type.Thickness,
  });

  /// <summary>The boxes of a piece: one, or a panel's two halves when its sides' finishes differ.</summary>
  private static IEnumerable<SceneBox> ToBoxes(LilMap map, LilPiece piece)
  {
    var key = map.Strings[piece.AssetKey];
    string Finish(ushort finish) => map.Strings[map.Finishes[finish].Key];
    if (key is MapRealizerPlaceholder.FillerKey or MapRealizerPlaceholder.Filler3Key)
      return
      [
        new SceneBox(EnBoxKind.Filler, piece.Position, piece.Position + piece.Scale,
          Finish(piece.Finishes.X), Finish(piece.Finishes.Y), Finish(piece.Finishes.Z)) { HiddenSides = piece.HiddenSides },
      ];

    var isOpening = piece.Source.Kind == EnPieceSource.Opening;
    var rect = isOpening ? map.Openings[piece.Source.Id - 1].Rect : piece.Source.Rect!.Value; // a face's piece always has its rect
    var space = map.Spaces[piece.SpaceId - 1];
    // All faces of a panel or an opening have one type, so the first one tells how deep the box is.
    var face = space.GetFace(rect.GetFace(rect.MinU, rect.MinV));
    var half = map.BoundaryTypes[face.BoundaryType].Thickness / 2;
    var min = piece.Position - Unit(rect.Axis) * half;
    var max = piece.Position + Unit(rect.Axis) * half + Unit(rect.Axis.GetU()) * piece.Scale.X + Unit(rect.Axis.GetV()) * piece.Scale.Z;
    if (isOpening)
    {
      var kind = map.Openings[piece.Source.Id - 1].Kind == EnOpeningKind.Doorway ? "door" : "window";
      return [new SceneBox(EnBoxKind.Opening, min, max, kind, kind, kind)];
    }
    // Each side's finish on its own half, minus side (A) below the plane, plus side (B) above it, as the editor draws it.
    var (minus, plus) = (Finish(face.FinishA), Finish(face.FinishB));
    var hidden = WorldSides(piece);
    if (minus == plus) return [new SceneBox(EnBoxKind.Panel, min, max, plus, plus, plus) { HiddenSides = hidden }];
    var (planeMin, planeMax) = (min + Unit(rect.Axis) * half, max - Unit(rect.Axis) * half);
    var (minusSide, plusSide) = rect.Axis switch
    {
      EnDimension.X => (EnPieceSides.MinX, EnPieceSides.MaxX),
      EnDimension.Y => (EnPieceSides.MinY, EnPieceSides.MaxY),
      _ => (EnPieceSides.MinZ, EnPieceSides.MaxZ),
    };
    return
    [
      new SceneBox(EnBoxKind.Panel, min, planeMax, minus, minus, minus) { HiddenSides = hidden | plusSide },
      new SceneBox(EnBoxKind.Panel, planeMin, max, plus, plus, plus) { HiddenSides = hidden | minusSide },
    ];
  }

  /// <summary>A panel's hidden sides along the world axes instead of its own.</summary>
  private static EnPieceSides WorldSides(LilPiece piece)
  {
    var result = EnPieceSides.None;
    for (var side = 1; side <= (int)EnPieceSides.MaxZ; side <<= 1)
      if ((PlaceholderPieceBoxes.ToLocal((EnPieceSides)side, piece, EnPieceShape.Panel) & piece.HiddenSides) != 0) result |= (EnPieceSides)side;
    return result;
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
