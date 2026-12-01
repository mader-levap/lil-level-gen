using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Spaces: creation and removal.</summary>
public sealed partial class LevelMapEditor
{
  #region Add spaces

  /// <summary>Add an empty space (a new coordinate frame with its own grids).</summary>
  /// <returns>Its id (<c>Count + 1</c>).</returns>
  public int AddSpace()
  {
    var id = Map.Spaces.Count + 1;
    Map.Spaces.Add(new LilSpace { Id = id });
    return id;
  }

  #endregion

  #region Del spaces

  /// <summary>
  /// Remove an empty space: deletes the pieces lying in it.
  /// </summary>
  /// <param name="id">Id of a live space.</param>
  /// <exception cref="ArgumentException">No such space, or it is removed.</exception>
  /// <exception cref="InvalidOperationException">
  /// A chunk of either grid holds non-default data (cells, faces or owners), or a live area, opening,
  /// feature, portal end or entity lies in the space.
  /// </exception>
  public void RemoveSpace(int id)
  {
    var space = GetLiveSpace(id, nameof(id));
    foreach (var key in space.Geometry.SortedKeys)
    {
      if (space.Geometry.TryGet(key, out var chunk) && !MapBinaryWriter.IsDefault(chunk))
        throw new InvalidOperationException($"Space {id} still holds cells or faces in chunk {key}; clear them first.");
    }
    foreach (var key in space.Owners.SortedKeys)
    {
      if (space.Owners.TryGet(key, out var chunk) && !MapBinaryWriter.IsDefault(chunk))
        throw new InvalidOperationException($"Space {id} still has owned cells in chunk {key}; free them first.");
    }
    ThrowIfLiveIn(Map.Areas, area => area.SpaceId == id, "Area", id);
    ThrowIfLiveIn(Map.Openings, opening => opening.SpaceId == id, "Opening", id);
    ThrowIfLiveIn(Map.Features, feature => feature.SpaceId == id, "Feature", id);
    ThrowIfLiveIn(Map.Portals, portal => portal.From.SpaceId == id || portal.To.SpaceId == id, "Portal", id);
    ThrowIfLiveIn(Map.Entities, entity => entity.SpaceId == id, "Entity", id);

    // Everything is checked; from here on the call only writes.
    Map.Pieces.RemoveAll(piece => piece.SpaceId == id);
    space.Removed = true;
    space.Bounds = null;
  }

  /// <summary>Throw when a live object matches (lies in the space being removed).</summary>
  private static void ThrowIfLiveIn<T>(List<T> objects, Predicate<T> liesInSpace, string what, int spaceId) where T : IMapObject
  {
    foreach (var item in objects)
    {
      if (!item.Removed && liesInSpace(item))
        throw new InvalidOperationException($"{what} {item.Id} lies in space {spaceId}; remove it first.");
    }
  }

  #endregion
}
