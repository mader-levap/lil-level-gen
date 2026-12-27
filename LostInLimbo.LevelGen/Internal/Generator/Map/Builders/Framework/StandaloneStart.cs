using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// The shared part of <see cref="AMapBuilder.BuildRoot"/> for a part of a level that is generated alone: gives it the place and the
/// surroundings its parent would. Deterministic for the same context.
/// </summary>
/// <remarks>What it builds follows <see cref="CnfMapStart"/>; whatever is left out there is drawn from the style or asked from the builder.</remarks>
internal static class StandaloneStart
{
  /// <summary>A side of a box room.</summary>
  /// <param name="Wall">Its faces.</param>
  /// <param name="Inside">The side of the faces the room lies on.</param>
  private readonly record struct RoomSide(LilFaceRect Wall, EnFaceSide Inside);

  /// <summary>
  /// Start with one room: a space, the room as a planned root area for the builder, walls and slabs around it, windows, and an
  /// entrance nobody can pass.
  /// </summary>
  /// <remarks>
  /// <para>
  /// A room that gets windows (<see cref="RoomDemand.WindowChance"/>) has an outer wall on one side and its entrance on
  /// the opposite one. All its other walls are inner walls, as between two rooms. The outer wall is a facade of the area, with bays.
  /// </para>
  /// <para>
  /// The room ignores the level graph unless <see cref="CnfMapStart.UseGraph"/> says otherwise. It can hold one node, so with more
  /// the run fails (<see cref="MapBuildContext.Fail"/>). It also fails when the style has no theme.
  /// </para>
  /// </remarks>
  /// <param name="context">Context of the root step.</param>
  /// <param name="builder">The room's builder; it is asked for its <see cref="AMapBuilder.Demand"/>.</param>
  /// <param name="tags">Area tags of such a room, among them what it is for (<c>f.</c>); a function in <see cref="CnfMapStart.Tags"/> replaces it.</param>
  /// <param name="tuning">The builder's tuning.</param>
  /// <param name="possible">Tags a parent would give only to some such rooms, drawn here; one that the start names is there anyway. Null for none.</param>
  /// <returns>Id of the room; null when the run fails.</returns>
  /// <exception cref="ArgumentNullException">An argument other than <paramref name="possible"/> is null.</exception>
  public static int? Room(MapBuildContext context, AMapBuilder builder, IReadOnlyList<string> tags, MapBuilderTuning tuning,
    IReadOnlyList<PossibleTag>? possible = null)
  {
    if (context is null) throw new ArgumentNullException(nameof(context));
    if (builder is null) throw new ArgumentNullException(nameof(builder));
    if (tags is null) throw new ArgumentNullException(nameof(tags));
    if (tuning is null) throw new ArgumentNullException(nameof(tuning));

    var start = context.Config.Map.Start;
    var nodes = start.UseGraph == true ? context.Graph.Nodes : [];
    if (nodes.Count > 1)
    {
      context.Fail(Invariant($"A single room can hold only one node of the level graph, but the graph has {nodes.Count}."));
      return null;
    }

    var drawn = (possible ?? []).Where(tag => context.Random.NextBool(tag.Chance)).Select(tag => tag.Tag).ToArray();
    var allTags = TagsOf(start, [.. tags, .. drawn]);
    if (PathOf(context, start, allTags) is not { } path)
    {
      context.Fail("The style has no theme to start with.");
      return null;
    }
    var request = new DemandRequest { NodeIds = nodes.Select(node => node.Id).ToArray(), Path = path, Tags = allTags };
    var demand = builder.Demand(context, request).DrawWindows(context.Random);
    var box = new LilBox(default, start.Size ?? demand.Preferred ?? demand.Smallest ?? tuning.FallbackRoomSize);
    var id = AddRoot(context, builder, path, allTags, nodes, box);

    var (outer, entrance) = PickSides(context, box, demand.Windows != EnWindowWish.None);
    if (outer is { } facade)
      context.Editor.SetFacades(id,
        [new LilFacade { Rect = facade.Wall, Front = facade.Inside.Opposite(), Bays = [.. FacadeBays.Pattern(facade.Wall.SizeU, context.Random)] }]);

    var brief = AreaBriefs.Read(context, context.Map.Areas[id - 1]);
    ShellWriter.Write(context, brief, brief.Envelope.Where(face => face.Face.Axis == EnDimension.Z || IsIn(outer, face)));
    ShellWriter.Write(context, brief, brief.Envelope.Where(face => face.Face.Axis != EnDimension.Z && !IsIn(outer, face)), EnBoundaryRole.InteriorWall);
    OpeningCutter.CutWindows(context, brief, demand, tuning);
    // In a room too low for a door there is none.
    OpeningCutter.CutDoor(context, new DoorRequest { SpaceId = brief.Area.SpaceId, Walls = [entrance.Wall], Role = EnBoundaryRole.InteriorWall }, tuning);
    return id;

    static bool IsIn(RoomSide? side, EnvelopeFace face) => side is { } given && given.Wall.Contains(face.Face);
  }

  /// <summary>Add the space and the root area with its cells.</summary>
  private static int AddRoot(MapBuildContext context, AMapBuilder builder, ThmPath path, IReadOnlyList<string> tags, IReadOnlyList<LilNode> nodes, LilBox box)
  {
    var spaceId = context.Editor.AddSpace();
    var id = context.Editor.AddArea(new LilAreaSpec
    {
      SpaceId = spaceId, Builder = builder.Name, Theme = path.Theme, Subtheme = path.Subtheme, Zone = path.Zone, Tags = tags,
      GraphNodeIds = nodes.Select(node => node.Id).ToArray(),
      PoiIds = nodes.SelectMany(node => node.Pois).Select(poi => poi.Id).ToArray(),
    });
    context.Editor.FillOwners(spaceId, box, id);
    return id;
  }

  #region Theme and tags

  /// <summary>The tags of the start and those of the builder, without the builder's function when the start names one.</summary>
  private static IReadOnlyList<string> TagsOf(CnfMapStart start, IReadOnlyList<string> own)
  {
    var hasFunction = start.Tags.Any(IsFunction);
    return start.Tags.Concat(own.Where(tag => !hasFunction || !IsFunction(tag))).Distinct().ToArray();
  }

  /// <summary>Whether a tag says what an area is for.</summary>
  private static bool IsFunction(string tag) => TagNamespaces.NamespaceOf(tag) == TagNamespaces.Function;

  /// <summary>
  /// The theme path: what the start names, otherwise drawn from the style. The zone is the one named like the first function tag
  /// that has one, and none when a subtheme the start names doesn't allow it. The subtheme is drawn among those that allow the
  /// zone. Null when the style has no theme.
  /// </summary>
  private static ThmPath? PathOf(MapBuildContext context, CnfMapStart start, IReadOnlyList<string> tags)
  {
    var style = context.Config.Style;
    var theme = start.Theme is { } key ? context.Catalog.Themes.GetValueOrDefault(key) : StylePicker.PickTheme(context.Catalog, style, context.Random);
    if (theme is null) return null;

    var zone = start.Zone ?? ZoneOf(theme, tags);
    if (start.Subtheme is null) return new ThmPath(theme.Key, StylePicker.PickSubtheme(theme, style, zone, context.Random), zone);
    var isAllowed = !theme.Subthemes.TryGetValue(start.Subtheme, out var subtheme) || StylePicker.Allows(subtheme, zone);
    return new ThmPath(theme.Key, start.Subtheme, isAllowed ? zone : null);
  }

  /// <summary>The zone of a theme named like a function tag; null when there is none.</summary>
  private static string? ZoneOf(ThmTheme theme, IReadOnlyList<string> tags)
  {
    var name = tags.Where(IsFunction).Select(tag => tag[2..]).FirstOrDefault(theme.Zones.ContainsKey);
    return name is null ? null : KeyTable.SpellingIn(theme.Zones, name);
  }

  #endregion

  /// <summary>
  /// Draw the outer wall among the sides long enough for a bay, or among all when none is, and take the opposite side for the
  /// entrance. Without an outer wall, draw the entrance's side.
  /// </summary>
  private static (RoomSide? Outer, RoomSide Entrance) PickSides(MapBuildContext context, LilBox box, bool hasOuterWall)
  {
    RoomSide[] sides =
    [
      SideOf(box, EnDimension.X, false), SideOf(box, EnDimension.X, true), SideOf(box, EnDimension.Y, false), SideOf(box, EnDimension.Y, true),
    ];
    var isLong = hasOuterWall && sides.Any(side => side.Wall.SizeU >= MapRules.MinBayWidth);
    var picked = context.Random.Pick(sides.Where(side => !isLong || side.Wall.SizeU >= MapRules.MinBayWidth).ToArray());
    if (!hasOuterWall) return (null, picked);
    return (picked, sides.Single(side => side.Wall.Axis == picked.Wall.Axis && side.Inside != picked.Inside));
  }

  /// <summary>One side of a box.</summary>
  private static RoomSide SideOf(LilBox box, EnDimension axis, bool isPlus)
  {
    var (plane, minU, minV) = FaceAddressing.FromPoint(axis, box.Min);
    var (depth, sizeU, sizeV) = FaceAddressing.FromPoint(axis, box.Size);
    return new RoomSide(new LilFaceRect(axis, isPlus ? plane + depth : plane, minU, minV, sizeU, sizeV), isPlus ? EnFaceSide.A : EnFaceSide.B);
  }
}
