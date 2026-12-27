using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;

/// <summary>
/// Cuts doors and windows: chooses where they stand, their asset, which way they face and what hangs on them, so that everything
/// fits the walls around. The walls must be there already. Deterministic for the same map and random sequence.
/// </summary>
/// <remarks>
/// <para>An ordinary opening takes the default asset of its place, if that fits; anything else is picked by tag.</para>
/// <para>
/// The front of an opening is the side its leaf opens toward: on a one-way door the side it can be passed from, in an outer wall
/// the outside, otherwise the room with the higher zone rank. On a tie it is side A.
/// </para>
/// <para>A leaf has its hinges on the side of the nearer wall across, if there is one near, so that it opens against it.</para>
/// </remarks>
internal static class OpeningCutter
{
  /// <summary>Width of a door, in cells.</summary>
  private const int DoorColumns = 1;

  /// <summary>Height of a door, in cells; less where the wall is lower.</summary>
  private const int DoorRows = 3;

  /// <summary>Tag of windows as wide as a bay of 2 cells.</summary>
  private const string LargeWindowTag = "t.window.large";

  /// <summary>Tag of windows as wide as a cell, some of which can be joined.</summary>
  private const string NarrowWindowTag = "t.window.narrow";

  /// <summary>Tag of windows smaller than a cell.</summary>
  private const string SmallWindowTag = "t.window.small";

  /// <summary>Tag of low, wide windows for the place right under a ceiling.</summary>
  private const string HighWindowTag = "t.window.high";

  #region Doors

  /// <summary>
  /// Cut a door, with the space it needs on both sides. It stands where its passage allows it, takes the passage's direction and the
  /// locks of the passage's edge, and the passage becomes realized.
  /// </summary>
  /// <remarks>
  /// Columns one cell away from a corner are tried first, then the others, those in a corner last; within each group in random
  /// order. The first column where the default asset fits is taken, otherwise the first where any suitable asset fits.
  /// </remarks>
  /// <param name="context">Context of the step; its random generator shuffles the columns and draws the asset.</param>
  /// <param name="request">The door.</param>
  /// <param name="tuning">The builder's tuning.</param>
  /// <returns>Id of the opening; null when no door fits, and then there is no new one.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The passage is unknown, removed or no door.</exception>
  /// <exception cref="NotSupportedException">The passage is secret; there are no disguised doors yet.</exception>
  public static int? CutDoor(MapBuildContext context, DoorRequest request, MapBuilderTuning tuning)
  {
    if (context is null) throw new ArgumentNullException(nameof(context));
    if (request is null) throw new ArgumentNullException(nameof(request));
    if (tuning is null) throw new ArgumentNullException(nameof(tuning));

    var passage = PassageOf(context.Map, request);
    var places = DoorPlaces(context, request, passage);
    var found = places.Select(place => DefaultOf(context, place.Sides, EnOpeningKind.Doorway, request.Require) is { } key ? Door(place, key) : null)
      .FirstOrDefault(door => door is not null);
    for (var index = 0; found is null && index < places.Count; index++)
    {
      var place = places[index];
      if (PickFitting(context, place.Sides, request.Require, candidate => Door(place, candidate.Key) is not null) is { } key) found = Door(place, key);
    }
    if (found is null) return null;

    var id = OpeningPlacing.Add(context.Editor, context.Catalog, found);
    if (passage is not null) context.Editor.MarkPassageRealized(passage.Id);
    return id;

    LilOpeningSpec? Door(DoorPlace place, string key) => DoorAt(context, request, tuning, passage, place, key);
  }

  /// <summary>A spot for a door.</summary>
  /// <param name="Rect">Its faces.</param>
  /// <param name="Sides">What lies on both sides.</param>
  /// <param name="From">Side a one-way door can be passed from; null for any other door.</param>
  private sealed record DoorPlace(LilFaceRect Rect, FaceSides Sides, EnFaceSide? From);

  /// <summary>The passage a door is to realize; null for none.</summary>
  private static LilPassage? PassageOf(LilMap map, DoorRequest request)
  {
    if (request.PassageId == 0) return null;
    if (request.PassageId < 0 || request.PassageId > map.Passages.Count || map.Passages[request.PassageId - 1] is not { Removed: false } passage)
      throw new ArgumentException(Invariant($"There is no passage {request.PassageId}."), nameof(request));
    if (passage.Kind != EnPassageKind.Door)
      throw new ArgumentException(Invariant($"Passage {passage.Id} is of the kind {passage.Kind}, so a door can't realize it."), nameof(request));
    if (passage.Secret) throw new NotSupportedException(Invariant($"Passage {passage.Id} is secret, and there are no disguised doors yet."));
    return passage;
  }

  /// <summary>The spots of a request that can take a door at all, in the order they are to be tried.</summary>
  private static IReadOnlyList<DoorPlace> DoorPlaces(MapBuildContext context, DoorRequest request, LilPassage? passage)
  {
    // By distance from the nearer corner: 1, then 2 and more, then 0.
    var groups = new[] { new List<LilFaceRect>(), new List<LilFaceRect>(), new List<LilFaceRect>() };
    foreach (var wall in request.Walls)
      for (var u = wall.MinU; u < wall.MaxU; u++)
      {
        var fromCorner = Math.Min(u - wall.MinU, wall.MaxU - 1 - u);
        groups[fromCorner switch { 1 => 0, 0 => 2, _ => 1 }].Add(wall with { MinU = u, SizeU = DoorColumns, SizeV = Math.Min(DoorRows, wall.SizeV) });
      }
    foreach (var group in groups) context.Random.Shuffle(group);

    var space = context.Map.Spaces[request.SpaceId - 1];
    var result = new List<DoorPlace>();
    foreach (var rect in groups.SelectMany(group => group))
    {
      if (!IsWholeWall(context.Map, space, rect)) continue;
      EnFaceSide? from = null;
      if (passage is not null)
      {
        if (passage.Region is { } region && !region.Contains(rect)) continue;
        if (SideOfAreaA(context.Map, space, rect, passage) is not { } side) continue;
        if (passage.Direction == EnPassageDirection.OneWay) from = side;
      }
      result.Add(new DoorPlace(rect, FaceSides.Of(context, request.SpaceId, rect.GetFace(rect.MinU, rect.MinV), request.Role), from));
    }
    return result;
  }

  /// <summary>The side of a rect that lies in a passage's <see cref="LilPassage.AreaA"/>; null when it doesn't lie between its areas.</summary>
  private static EnFaceSide? SideOfAreaA(LilMap map, LilSpace space, LilFaceRect rect, LilPassage passage)
  {
    foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B })
      if (MapRules.AreAllCellsUnder(map, space, rect.GetCells(side), passage.AreaA)
        && MapRules.AreAllCellsUnder(map, space, rect.GetCells(side.Opposite()), passage.AreaB)) return side;
    return null;
  }

  /// <summary>A door of an asset at a spot; null when it doesn't fit there, or something stands in the space it needs.</summary>
  private static LilOpeningSpec? DoorAt(
    MapBuildContext context, DoorRequest request, MapBuilderTuning tuning, LilPassage? passage, DoorPlace place, string assetKey)
  {
    var front = place.From ?? (place.Sides.Role == EnBoundaryRole.ExteriorWall ? place.Sides.Outside : place.Sides.HigherZone);
    if (Fit(isMirrored: false) is not { } door) return null;
    if (IsHungAwayFromWall(context, request.SpaceId, place.Rect, front, assetKey, tuning) && Fit(isMirrored: true) is { } mirrored) door = mirrored;

    door = door with
    {
      PassageId = request.PassageId,
      PassableFrom = passage is null ? EnOpeningPass.None
        : place.From is not { } from ? EnOpeningPass.Both
        : from == EnFaceSide.A ? EnOpeningPass.FromSideA : EnOpeningPass.FromSideB,
      Locks = passage?.GraphEdgeId is { } edgeId ? context.Graph.Edge(edgeId).Conditions : new List<LilCondition>(),
    };
    var kept = Clearances.Of(context.Editor, context.Catalog, door, assetKey, front);
    return kept.All(reservation => context.Editor.FindEntityConflicts(reservation).Count == 0) ? door : null;

    LilOpeningSpec? Fit(bool isMirrored) =>
      OpeningPlacing.Fit(context.Map, context.Catalog, request.SpaceId, place.Rect, EnOpeningKind.Doorway, assetKey, front, isMirrored: isMirrored);
  }

  /// <summary>
  /// Whether the asset has its hinges on the side away from the nearer wall across, and a twin with hinges on the other side.
  /// </summary>
  private static bool IsHungAwayFromWall(
    MapBuildContext context, int spaceId, LilFaceRect rect, EnFaceSide front, string assetKey, MapBuilderTuning tuning)
  {
    var asset = CatalogEntries.Find(context.Catalog, assetKey, EnThmAssetKind.Opening);
    if (asset.Mirror is null || HasHingesAtStart(asset) is not { } isAtStart) return false;
    if (IsWallNearerAtMin(context.Map, spaceId, rect, front, tuning.HingeWallDistance) is not { } isWallAtMin) return false;
    // Turned round, the model's −X end lies at the maximum-U side.
    return isAtStart != PanelFrame.IsTurned(rect.Axis, front) != isWallAtMin;
  }

  /// <summary>Whether an asset's leaf hangs at its model's −X end; null without a leaf on one side.</summary>
  private static bool? HasHingesAtStart(ThmAsset asset)
  {
    const float middle = 0.5f; // of the clear area's width
    foreach (var component in asset.Components)
      if (component is { Moves: true, Anchor: { } anchor } && anchor.X != middle) return anchor.X < middle;
    return null;
  }

  /// <summary>
  /// On which side of a door the nearer wall stands across it, in the cells it opens toward; null when both are as near, or none is
  /// within the distance.
  /// </summary>
  private static bool? IsWallNearerAtMin(LilMap map, int spaceId, LilFaceRect rect, EnFaceSide front, int distance)
  {
    var space = map.Spaces[spaceId - 1];
    for (var away = 0; away <= distance; away++)
    {
      var (isAtMin, isAtMax) = (IsWallAt(rect.MinU - away), IsWallAt(rect.MaxU + away));
      if (isAtMin || isAtMax) return isAtMin == isAtMax ? null : isAtMin;
    }
    return null;

    // The wall between a cell and the one before it along U is the cell's own face.
    bool IsWallAt(int u)
    {
      var cell = rect.GetFace(u, rect.MinV).GetCell(front);
      return CoordinateLimits.IsCellInLimits(cell) && Blocks(map, space.GetFace(new LilFaceRef(cell, rect.Axis.GetU())));
    }
  }

  #endregion

  #region Windows

  /// <summary>
  /// Cut the windows an area wants into the bays of the facades in front of it, one per bay, or only one when it wants a high one.
  /// They look the same as far as they fit: where one doesn't, a smaller one takes its place, or none.
  /// </summary>
  /// <remarks>
  /// Large windows may be rows of joined narrow ones instead; that is drawn once for the area. A catalog without windows of the
  /// wanted sizes gives its default one.
  /// </remarks>
  /// <param name="context">Context of the step; its random generator draws kinds of windows, assets and the dressing.</param>
  /// <param name="area">Brief of the area.</param>
  /// <param name="demand">What it wants: <see cref="RoomDemand.Windows"/> and <see cref="RoomDemand.WindowDressing"/>.</param>
  /// <param name="tuning">The builder's tuning.</param>
  /// <returns>Ids of the openings.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static IReadOnlyList<int> CutWindows(MapBuildContext context, AreaBrief area, RoomDemand demand, MapBuilderTuning tuning)
  {
    if (context is null) throw new ArgumentNullException(nameof(context));
    if (area is null) throw new ArgumentNullException(nameof(area));
    if (demand is null) throw new ArgumentNullException(nameof(demand));
    if (tuning is null) throw new ArgumentNullException(nameof(tuning));
    if (demand.Windows == EnWindowWish.None) return [];

    var bays = area.Facades.SelectMany(facade => FacadeBays.InFrontOf(facade, area.Cells)).ToList();
    if (bays.Count == 0) return [];
    var isOnlyOne = demand.Windows == EnWindowWish.High;
    if (isOnlyOne) context.Random.Shuffle(bays);

    var windows = new List<IReadOnlyList<LilOpeningSpec>>();
    var kinds = KindsFor(demand.Windows, context.Random, tuning);
    foreach (var bay in bays)
    {
      if (kinds.Select(kind => kind.At(context, area.Area.SpaceId, bay)).FirstOrDefault(row => row is not null) is not { } row) continue;
      windows.Add(row);
      if (isOnlyOne) break;
    }
    if (windows.Count == 0) return [];

    var dressing = PickDressing(context, area, demand.WindowDressing);
    var ids = new List<int>();
    foreach (var row in windows)
      for (var index = 0; index < row.Count; index++)
      {
        var window = dressing is null ? row[index] : OpeningPlacing.Dress(context.Catalog, row[index], dressing, isBack: true, JoinedAt(index, row.Count));
        ids.Add(OpeningPlacing.Add(context.Editor, context.Catalog, window));
        if (index > 0) OpeningPlacing.Join(context.Editor, ids[^2], ids[^1]);
      }
    return ids;
  }

  /// <summary>The windows to try for a wish, the wanted ones first.</summary>
  private static IReadOnlyList<WindowKind> KindsFor(EnWindowWish wish, SeededRandom random, MapBuilderTuning tuning)
  {
    if (wish == EnWindowWish.High) return [new WindowKind(EnWindowShape.High, HighWindowTag), new WindowKind(EnWindowShape.High, null)];

    var kinds = new List<WindowKind>
    {
      new(EnWindowShape.Narrow, NarrowWindowTag), new(EnWindowShape.Small, SmallWindowTag), new(EnWindowShape.Narrow, null),
    };
    if (wish == EnWindowWish.Large)
    {
      kinds.Insert(0, new WindowKind(EnWindowShape.Row, NarrowWindowTag));
      if (!random.NextBool(tuning.WindowRowChance)) kinds.Insert(0, new WindowKind(EnWindowShape.Large, LargeWindowTag));
    }
    return kinds;
  }

  /// <summary>One kind of window for one area; remembers its asset, so that the windows of the area look the same.</summary>
  /// <param name="shape">What it takes of a bay.</param>
  /// <param name="tag">Tag of its asset; null for the default asset of the place, whatever its tags.</param>
  private sealed class WindowKind(EnWindowShape shape, string? tag)
  {
    /// <summary>Key of the asset last used.</summary>
    private string? _asset;

    /// <summary>The window, or the joined ones of a row along U, in a bay; null when it doesn't fit.</summary>
    /// <param name="context">Context of the step.</param>
    /// <param name="spaceId">Space of the bay.</param>
    /// <param name="bay">The bay.</param>
    public IReadOnlyList<LilOpeningSpec>? At(MapBuildContext context, int spaceId, RoomBay bay)
    {
      var rects = FacadeBays.Window(bay, shape);
      if (rects.Count == 0) return null;
      var (map, space, front) = (context.Map, context.Map.Spaces[spaceId - 1], bay.Facade.Front);
      if (rects.Any(rect => !IsWholeWall(map, space, rect) || !LooksOutside(context, spaceId, rect, front))) return null;

      if (_asset is not null && Fit(_asset) is { } same) return same;
      var sides = FaceSides.Of(context, spaceId, rects[0].GetFace(rects[0].MinU, rects[0].MinV));
      var require = tag is null ? Array.Empty<string>() : [tag];
      var key = DefaultOf(context, sides, EnOpeningKind.Window, require) is { } usual && Fit(usual) is not null ? usual
        : tag is null ? null
        : PickFitting(context, sides, require, candidate => Fit(candidate.Key) is not null);
      if (key is null) return null;
      _asset = key;
      return Fit(key);

      IReadOnlyList<LilOpeningSpec>? Fit(string assetKey)
      {
        if (rects.Count > 1 && context.Catalog.Assets.Assets[assetKey].Parts is null) return null;
        var row = new List<LilOpeningSpec>(rects.Count);
        EnOpeningAlign? alignV = shape == EnWindowShape.High ? EnOpeningAlign.Max : null; // right under the ceiling
        for (var index = 0; index < rects.Count; index++)
        {
          var joined = JoinedAt(index, rects.Count);
          var align = OpeningPlacing.AlignToward(joined);
          if (OpeningPlacing.Fit(map, context.Catalog, spaceId, rects[index], EnOpeningKind.Window, assetKey, front, joined, align,
            alignV: alignV) is not { } window) return null;
          row.Add(window);
        }
        return row;
      }
    }
  }

  /// <summary>Sides on which a window of a row along U is joined.</summary>
  private static JoinedSides JoinedAt(int index, int count) => new(Min: index > 0, Max: index + 1 < count);

  /// <summary>Whether nothing closes in the cells in front of a window: no solid cell, and no enclosed space such as a garage.</summary>
  private static bool LooksOutside(MapBuildContext context, int spaceId, LilFaceRect rect, EnFaceSide front)
  {
    var space = context.Map.Spaces[spaceId - 1];
    foreach (var cell in rect.GetCells(front).Cells())
      if (space.GetCell(cell).Fill == EnCellFill.Solid || AreaBriefs.PathOf(context, space.GetOwner(cell))?.Enclosure == EnEnclosure.Enclosed) return false;
    return true;
  }

  /// <summary>Draw a dressing for the windows of an area: first which of the wanted ones, then an asset of it; null when there is none.</summary>
  private static string? PickDressing(MapBuildContext context, AreaBrief area, IReadOnlyList<string> tags)
  {
    var open = tags.ToList();
    context.Random.Shuffle(open);
    foreach (var tag in open)
    {
      var query = new ThmQuery
      {
        Path = area.Path?.Path, AreaTags = area.Tags, Degeneration = area.Degeneration,
        Kind = EnThmAssetKind.Dressing, Dresses = EnOpeningKind.Window, Require = [tag],
      };
      if (context.Themes.Pick(query, context.Random) is { } picked) return picked.Key;
    }
    return null;
  }

  #endregion

  #region Shared

  /// <summary>Key of the default asset of a place, if it has all required tags; otherwise null.</summary>
  private static string? DefaultOf(MapBuildContext context, FaceSides sides, EnOpeningKind kind, IReadOnlyList<string> require) =>
    sides.Path is { } path && DefaultKeys.OpeningOf(path.Defaults, kind, sides.Role, isSecret: false) is { } key
      && context.Catalog.Assets.Assets.TryGetValue(key, out var asset) && require.All(tag => asset.Tags.Contains(tag))
      ? key : null;

  /// <summary>Draw an opening asset for a place among those that fit; null when none does. Disguised ones are never among them.</summary>
  private static string? PickFitting(
    MapBuildContext context, FaceSides sides, IReadOnlyList<string> require, Func<ThmCandidate<ThmAsset>, bool> isFitting)
  {
    var query = sides.Query(context, EnThmAssetKind.Opening) with { Require = require, Exclude = [AssetRules.SecretTag] };
    return ThemeSelector.Pick(context.Themes.Candidates(query).Where(isFitting).ToList(), context.Random)?.Key;
  }

  /// <summary>Whether all faces of a rect have the same wall that blocks movement, and no opening.</summary>
  private static bool IsWholeWall(LilMap map, LilSpace space, LilFaceRect rect)
  {
    var type = space.GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType;
    return map.BoundaryTypes[type].Kind == EnBoundaryKind.Wall
      && rect.Faces().Select(space.GetFace).All(face => face.BoundaryType == type && face.Opening == 0 && Blocks(map, face));
  }

  /// <summary>Whether a face has a boundary that blocks movement, whatever opening cuts it.</summary>
  private static bool Blocks(LilMap map, LilFace face) => (map.BoundaryTypes[face.BoundaryType].Flags & EnBoundaryFlags.BlocksMovement) != 0;

  #endregion
}
