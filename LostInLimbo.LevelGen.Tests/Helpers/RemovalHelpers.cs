using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Shared helpers for tests of the <c>Remove*</c> methods of <see cref="LevelMapEditor"/>.</summary>
internal static class RemovalHelpers
{
  /// <summary>Add a piece in space 1 sourced from an opening, feature or entity.</summary>
  public static void AddPiece(LevelMapEditor editor, EnPieceSource kind, int id, string asset) =>
    editor.Map.Pieces.Add(new LilPiece { AssetKey = editor.Intern(asset), SpaceId = 1, Source = new LilPieceSource(kind, null, null, id) });

  /// <summary>Asset keys of the pieces, in list order.</summary>
  public static string[] PieceAssets(LevelMapEditor editor) =>
    editor.Map.Pieces.Select(piece => editor.Map.Strings[piece.AssetKey]).ToArray();

  /// <summary>
  /// Asserts that a fresh editor constructs on a copy of the map, so no reference to a removed object is left. A copy,
  /// since construction rewrites bounds.
  /// </summary>
  public static void AssertNoDanglingReferences(LevelMapEditor editor, long worldSeed) => _ = new LevelMapEditor(EditorAssert.CopyMap(editor.Map), worldSeed);

  /// <summary>
  /// Asserts that stored bounds equal those a fresh editor rebuilds from the grids (construction rewrites
  /// every bounds tightly), and that a fresh editor constructs (no reference to a removed object is left).
  /// </summary>
  public static void AssertBoundsTightAndNoDanglingReferences(LevelMapEditor editor, long worldSeed)
  {
    var copy = EditorAssert.CopyMap(editor.Map);
    _ = new LevelMapEditor(copy, worldSeed);
    DeepAssert.Equal(copy, editor.Map);
  }
}
