using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Shared map snapshots and assertions for tests of <see cref="LevelMapEditor"/>.</summary>
internal static class EditorAssert
{
  /// <summary>Deep, independent copy of a map, made through <see cref="WorldCopy"/>.</summary>
  /// <param name="map">Map to copy.</param>
  /// <returns>A copy sharing no mutable state with <paramref name="map"/>.</returns>
  public static LilMap CopyMap(LilMap map) => WorldCopy.Copy(new LilWorld { Map = map })!.Map;

  /// <summary>Asserts that an action throws <typeparamref name="TException"/> and leaves the map unchanged.</summary>
  /// <typeparam name="TException">Exact exception type expected.</typeparam>
  /// <param name="map">Map the action works on; compared deeply before and after.</param>
  /// <param name="act">Action expected to be rejected.</param>
  /// <returns>The thrown exception, for further checks.</returns>
  public static TException Rejected<TException>(LilMap map, Action act) where TException : Exception
  {
    var before = CopyMap(map);
    var exception = Assert.Throws<TException>(act);
    DeepAssert.Equal(before, map);
    return exception;
  }

  /// <summary>Asserts that an action throws <typeparamref name="TException"/> and leaves the editor's map unchanged.</summary>
  /// <typeparam name="TException">Exact exception type expected.</typeparam>
  /// <param name="editor">Editor whose <see cref="LevelMapEditor.Map"/> is compared deeply before and after.</param>
  /// <param name="act">Action expected to be rejected.</param>
  /// <returns>The thrown exception, for further checks.</returns>
  public static TException Rejected<TException>(LevelMapEditor editor, Action act) where TException : Exception =>
    Rejected<TException>(editor.Map, act);
}
