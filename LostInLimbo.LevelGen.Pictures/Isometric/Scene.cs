using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Pictures.Scenes;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Pictures.Isometric;

/// <summary>
/// A small arrangement of walls, slabs and openings, and the boxes the library makes of it. The boxes come from the
/// library's own realization of a real map, so a picture shows what the editor app would draw. Deterministic.
/// </summary>
/// <remarks>
/// The map is realized with the debug theme (<see cref="SceneCatalog"/>). Finishes are custom colors (<see cref="SceneFinish"/>): walls the wall's on both sides; a slab's top the floor's with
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
  private readonly List<(LilFaceRect Rect, EnOpeningKind Kind, string? Asset)> _openings = [];

  /// <summary>Finishes that replace the usual ones, by face and side.</summary>
  private readonly Dictionary<(LilFaceRef Face, EnFaceSide Side), string> _paint = new();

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

  /// <summary>
  /// Whether its boxes include seams and thresholds. A door's box then starts where its frame does instead of on the floor's plane, so
  /// it doesn't hide the threshold.
  /// </summary>
  public bool ShowsSeams { get; init; }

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

  /// <summary>Give one side of walls or slabs a color of its own.</summary>
  /// <param name="faces">Their faces; one without a panel when the map is built has no effect.</param>
  /// <param name="side">The side: A toward minus, B toward plus.</param>
  /// <param name="color">The color, <c>#rrggbb</c>.</param>
  /// <returns>This scene.</returns>
  /// <exception cref="ArgumentException">The color isn't <c>#rrggbb</c>.</exception>
  public Scene Paint(IEnumerable<LilFaceRef> faces, EnFaceSide side, string color)
  {
    var finish = SceneFinish.Custom(color);
    foreach (var face in faces) _paint[(face, side)] = finish;
    return this;
  }

  /// <summary>Cut a hole, door or window.</summary>
  /// <param name="rect">Its faces; each must have a panel, all of one type. Checked when the map is built, not here.</param>
  /// <param name="kind">Its kind.</param>
  /// <param name="asset">Key of its asset in the <see cref="SceneCatalog"/>; null for the theme's default.</param>
  /// <returns>This scene.</returns>
  public Scene Cut(LilFaceRect rect, EnOpeningKind kind, string? asset = null)
  {
    _openings.Add((rect, kind, asset));
    return this;
  }

  /// <summary>Build the map, realize it and collect its boxes.</summary>
  /// <returns>
  /// One box per door, window, filler and strip of wall beside a frame, and per panel (two, split at its plane, where its
  /// sides' finishes differ), in the library's order. A hole has none. The strips the library draws on visible rims are
  /// visible sides of the boxes.
  /// </returns>
  /// <exception cref="InvalidOperationException">The scene is empty, or an opening lies where a panel is missing or types mix.</exception>
  public IReadOnlyList<SceneBox> Boxes()
  {
    return BoxesOf(BuildMap([this], 0), ShowsSeams);
  }

  /// <summary>The boxes of a realized map's pieces, as <see cref="Boxes"/> gives them.</summary>
  /// <param name="map">A map from <see cref="BuildMap"/>.</param>
  /// <param name="showsSeams">Whether to include seams and thresholds (<see cref="ShowsSeams"/>).</param>
  /// <returns>The boxes, in the order of the pieces.</returns>
  public static IReadOnlyList<SceneBox> BoxesOf(LilMap map, bool showsSeams = false)
  {
    var strips = map.Pieces.Where(piece => IsRimStrip(map, piece)).ToLookup(piece => piece.Source);
    return map.Pieces.SelectMany((piece, index) => ToBoxes(map, piece, strips[piece.Source], showsSeams).Select(box => box with { Piece = index })).ToList();
  }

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
    var openings = new List<(LilFaceRect Rect, EnOpeningKind Kind, string? Asset)>();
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
        panels.Add((Shift(face, shift), scene._panels[face],
          scene._paint.GetValueOrDefault((face, EnFaceSide.A), finishA), scene._paint.GetValueOrDefault((face, EnFaceSide.B), finishB)));
      }
      extents.Add(Bounds(scene._order.Select(face => Shift(face, shift))));
      foreach (var (rect, kind, asset) in scene._openings)
      {
        for (var v = rect.MinV; v < rect.MaxV; v++)
          for (var u = rect.MinU; u < rect.MaxU; u++)
            if (!scene._panels.ContainsKey(rect.GetFace(u, v)))
              throw new InvalidOperationException($"Scene '{scene.Name}' has no panel at {rect.GetFace(u, v)} for its {kind}.");
        openings.Add((LilFaceRect.FromFace(Shift(rect.GetFace(rect.MinU, rect.MinV), shift)) with { SizeU = rect.SizeU, SizeV = rect.SizeV }, kind, asset));
      }
    }

    var editor = new LevelMapEditor(new LilMap(), SpaceId);
    editor.AddSpace();
    foreach (var extent in extents) editor.FillOwners(SpaceId, extent, editor.AddArea(new LilAreaSpec { SpaceId = SpaceId, Theme = DebugKeys.Theme, Tags = ["s.room"] }));
    var types = panels.Select(panel => panel.Type).Distinct()
      .ToDictionary(type => type, type => AddType(editor, type));
    var looks = new Dictionary<(PanelType, string, string), LilFace>();
    foreach (var (face, type, finishA, finishB) in panels)
    {
      if (!looks.TryGetValue((type, finishA, finishB), out var look))
        looks[(type, finishA, finishB)] = look = new LilFace(types[type], editor.AddFinish(finishA), editor.AddFinish(finishB), 0);
      editor.SetFace(SpaceId, face, look);
    }
    foreach (var (rect, kind, asset) in openings)
      editor.AddOpening(new LilOpeningSpec { SpaceId = SpaceId, Rect = rect, Kind = kind, Asset = asset, Inset = InsetOf(editor.Map, rect, kind, asset) });
    MapRealizer.Realize(editor, SceneCatalog.Shared);
    return editor.Map;
  }

  /// <summary>Build one realized map of several scenes (see <see cref="BuildMap"/>) with the catalog needed to draw it.</summary>
  /// <param name="scenes">Scenes, in order along +X; none may be empty.</param>
  /// <param name="gap">Empty cells between two scenes, as for <see cref="BuildMap"/>.</param>
  /// <returns>A world as the editor app opens it, without a configuration.</returns>
  /// <exception cref="ArgumentException">No scenes, or the gap is too small.</exception>
  /// <exception cref="InvalidOperationException">The scenes can't be built, see <see cref="BuildMap"/>.</exception>
  public static LilWorld BuildWorld(IReadOnlyList<Scene> scenes, int gap)
  {
    var map = BuildMap(scenes, gap);
    return new LilWorld { Map = map, Meta = new LilWorldMeta { Catalog = SceneCatalog.WithFinishesOf(map) } };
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
    Key = type.Key, Kind = type.IsSlab ? EnBoundaryKind.Slab : EnBoundaryKind.Wall, Flags = DebugStructure.ShellFlags, Thickness = type.Thickness,
  });

  /// <summary>
  /// Where a door or window stands in its rect: where its asset or the debug theme's default fits. In a rect too small for it the clear area is
  /// what the panels around leave. A hole has the whole rect.
  /// </summary>
  private static LilInset InsetOf(LilMap map, LilFaceRect rect, EnOpeningKind kind, string? key)
  {
    if (kind == EnOpeningKind.Hole) return default;
    var space = map.Spaces[SpaceId - 1];
    var type = map.BoundaryTypes[space.GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType];
    var margins = OpeningMargins.Of(map, space, rect, kind);
    var assets = SceneCatalog.Shared.Assets.Assets;
    var asset = assets[key ?? (kind == EnOpeningKind.Doorway ? DebugKeys.Door : DebugKeys.Window)];
    return OpeningFit.Place(assets, asset, new OpeningSlot(kind, type.Kind, type.Thickness, rect.SizeU, rect.SizeV, margins)) ?? margins;
  }

  /// <summary>Whether a piece is a strip on the visible rim of a panel: it lies across the plane it comes from.</summary>
  private static bool IsRimStrip(LilMap map, LilPiece piece) =>
    RectOf(map, piece) is { } rect && PanelFrame.TryRead(piece.Rotation, out var normal, out _) && normal != rect.Axis;

  /// <summary>The rect of the face or opening a piece comes from; null for a filler.</summary>
  private static LilFaceRect? RectOf(LilMap map, LilPiece piece) =>
    piece.Source.Kind == EnPieceSource.Opening ? map.Openings[piece.Source.Id - 1].Rect : piece.Source.Rect;

  /// <summary>
  /// The boxes of a piece: one, or a panel's two halves when its sides' finishes differ; none for rim strips, for seams unless
  /// shown, and for the parts of a door besides its own model, which stands for all of it.
  /// </summary>
  private static IEnumerable<SceneBox> ToBoxes(LilMap map, LilPiece piece, IEnumerable<LilPiece> strips, bool showsSeams)
  {
    string Finish(ushort finish) => map.Strings[map.Finishes[finish].Key];
    if (SceneCatalog.Shared.Assets.Assets.TryGetValue(map.Strings[piece.AssetKey], out var drawn) && drawn.Kind == EnThmAssetKind.Seam)
      return showsSeams ? SeamBoxes(map, piece, drawn) : [];
    if (RectOf(map, piece) is not { } rect)
      return
      [
        new SceneBox(EnBoxKind.Filler, piece.Position, piece.Position + piece.Scale,
          Finish(piece.Materials.M0), Finish(piece.Materials.M1), Finish(piece.Materials.M2)) { HiddenSides = piece.HiddenSides },
      ];
    if (!PanelFrame.TryRead(piece.Rotation, out var normal, out var isTurned) || normal != rect.Axis) return [];

    var space = map.Spaces[piece.SpaceId - 1];
    // All faces of a panel or an opening have one type, so the first one tells how deep the box is.
    var face = space.GetFace(rect.GetFace(rect.MinU, rect.MinV));
    var half = map.BoundaryTypes[face.BoundaryType].Thickness / 2;
    var key = map.Strings[piece.AssetKey];
    if (piece.Source.Kind == EnPieceSource.Opening && key != DebugKeys.FillPanel)
    {
      if (drawn is not { Kind: EnThmAssetKind.Opening, Clear: { } clear, Frame: { } frame }) return [];
      // As deep as the wall, and only where no other panel is.
      var kind = map.Openings[piece.Source.Id - 1].Kind;
      var (width, height) = (clear.Width + frame.MinU + frame.MaxU, clear.Height + frame.MinV + frame.MaxV);
      var trim = OpeningTrims.Of(map, space, rect);
      var (_, u, v) = PanelFrame.FromWorld(normal, piece.Position);
      if (isTurned) u -= width;
      var isDoor = kind == EnOpeningKind.Doorway;
      var name = isDoor ? "door" : "window";
      return
      [
        new SceneBox(EnBoxKind.Opening,
          PanelFrame.ToWorld(normal, rect.Plane - half, MathF.Max(u, rect.MinU + trim.MinU), isDoor && !showsSeams ? rect.MinV : MathF.Max(v, rect.MinV + trim.MinV)),
          PanelFrame.ToWorld(normal, rect.Plane + half, MathF.Min(u + width, rect.MaxU - trim.MaxU), MathF.Min(v + height, rect.MaxV - trim.MaxV)),
          name, name, name),
      ];
    }

    var (minusSide, plusSide) = (SideOf(rect.Axis, false), SideOf(rect.Axis, true));
    if (key == DebugKeys.FillPanel)
    {
      var isPlus = PanelFrame.FrontOf(normal, isTurned) == EnFaceSide.B;
      var end = piece.Position + Vector3.Transform(new Vector3(piece.Scale.X, 0, piece.Scale.Z), piece.Rotation);
      var (low, high) = (Vector3.Min(piece.Position, end), Vector3.Max(piece.Position, end));
      if (isPlus) low -= Unit(normal) * half;
      else high += Unit(normal) * half;
      var finish = Finish(piece.Materials.M0);
      return [new SceneBox(EnBoxKind.Filler, low, high, finish, finish, finish) { HiddenSides = HiddenSides(piece, low, high, strips) }];
    }

    var min = piece.Position - Unit(rect.Axis) * half;
    var max = piece.Position + Unit(rect.Axis) * half + Unit(rect.Axis.GetU()) * piece.Scale.X + Unit(rect.Axis.GetV()) * piece.Scale.Z;
    // Each side's finish on its own half, minus side (A) below the plane, plus side (B) above it, as the editor draws it.
    var (minus, plus) = (Finish(face.FinishA), Finish(face.FinishB));
    var hidden = HiddenSides(piece, min, max, strips);
    if (minus == plus) return [new SceneBox(EnBoxKind.Panel, min, max, plus, plus, plus) { HiddenSides = hidden }];
    var (planeMin, planeMax) = (min + Unit(rect.Axis) * half, max - Unit(rect.Axis) * half);
    return
    [
      new SceneBox(EnBoxKind.Panel, min, planeMax, minus, minus, minus) { HiddenSides = hidden | plusSide },
      new SceneBox(EnBoxKind.Panel, planeMin, max, plus, plus, plus) { HiddenSides = hidden | minusSide },
    ];
  }

  /// <summary>
  /// The box of a seam or threshold: in two halves when it takes the materials of both sides, before and behind the edge, or for a
  /// threshold on the two sides of the wall; in one when it has a material of its own.
  /// </summary>
  private static IEnumerable<SceneBox> SeamBoxes(LilMap map, LilPiece piece, ThmAsset asset)
  {
    var (min, max) = (asset.BoxMin!.Value, asset.BoxMax!.Value); // the debug theme's seams have one
    var middle = (min + max) / 2;
    var isThreshold = piece.Source.Kind == EnPieceSource.Opening;
    if (!AssetRules.ContinuesFloors(asset))
      return [Part(min, max, SceneFinish.Custom(SceneCatalog.Shared.Assets.Materials[asset.MaterialSlots[0].Material!].Params[DebugMaterials.ColorParam]))];
    var (firstMax, secondMin) = isThreshold ? (max with { Y = middle.Y }, min with { Y = middle.Y }) : (max with { Z = middle.Z }, min with { Z = middle.Z });
    return [Part(min, firstMax, KeyOf(piece.Materials.M0)), Part(secondMin, max, KeyOf(piece.Materials.M1))];

    string KeyOf(ushort material) => map.Strings[map.Finishes[material].Key];

    SceneBox Part(Vector3 low, Vector3 high, string finish)
    {
      var (a, b) = (InMap(low), InMap(high));
      return new SceneBox(isThreshold ? EnBoxKind.Threshold : EnBoxKind.Seam, Vector3.Min(a, b), Vector3.Max(a, b), finish, finish, finish);
    }

    Vector3 InMap(Vector3 local) => piece.Position + Vector3.Transform(local * piece.Scale, piece.Rotation);
  }

  /// <summary>
  /// The sides of a panel's box that don't show, along the world axes: those the piece marks, except the rims that strips of the
  /// same source lie on.
  /// </summary>
  private static EnPieceSides HiddenSides(LilPiece piece, Vector3 min, Vector3 max, IEnumerable<LilPiece> strips)
  {
    PanelFrame.TryRead(piece.Rotation, out var normal, out var isTurned);
    var result = EnPieceSides.None;
    for (var side = 1; side <= (int)EnPieceSides.MaxZ; side <<= 1)
      if ((PanelFrame.ToLocal((EnPieceSides)side, normal, isTurned) & piece.HiddenSides) != 0) result |= (EnPieceSides)side;
    foreach (var strip in strips)
    {
      PanelFrame.TryRead(strip.Rotation, out var axis, out var isStripTurned);
      var isPlus = PanelFrame.FrontOf(axis, isStripTurned) == EnFaceSide.B;
      var middle = strip.Position + Vector3.Transform(new Vector3(strip.Scale.X, 0, strip.Scale.Z) / 2, strip.Rotation);
      var end = isPlus ? max : min;
      // The strip lies in the plane of that side and inside its edges.
      if (MathF.Abs(PanelFrame.FromWorld(axis, middle - end).N) < Close && IsWithin(middle, min, max)) result &= ~SideOf(axis, isPlus);
    }
    return result;
  }

  /// <summary>Distance below which two planes are the same, meters.</summary>
  private const float Close = 0.001f;

  /// <summary>Whether a point lies in a box or on its sides.</summary>
  private static bool IsWithin(Vector3 point, Vector3 min, Vector3 max) =>
    point.X > min.X - Close && point.Y > min.Y - Close && point.Z > min.Z - Close && point.X < max.X + Close && point.Y < max.Y + Close && point.Z < max.Z + Close;

  /// <summary>The side of a box facing along an axis.</summary>
  private static EnPieceSides SideOf(EnDimension axis, bool isPlus) => (EnPieceSides)((isPlus ? 2 : 1) << (2 * (int)axis));

  /// <summary>Unit vector along an axis.</summary>
  private static Vector3 Unit(EnDimension axis) => axis switch
  {
    EnDimension.X => Vector3.UnitX,
    EnDimension.Y => Vector3.UnitY,
    _ => Vector3.UnitZ,
  };

  #endregion
}
