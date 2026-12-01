using LostInLimbo.LevelGen.Api.Editor;
using Xunit.Sdk;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Tests <see cref="EditorAssert"/>: copies are deep and independent, and a rejection passes only when the
/// expected exception is thrown and the map is left unchanged.
/// </summary>
public sealed class EditorAssertTests
{
  /// <summary>Map copies.</summary>
  public sealed class CopyMapTests
  {
    [Fact]
    public void CopyMap_ReturnsEqualButIndependentMap()
    {
      // Arrange: A map with one space.
      var source = TestMaps.OneSpace.Create();
      var spaceCount = source.Spaces.Count;

      // Act: Copy it, then grow the copy.
      var copy = EditorAssert.CopyMap(source);
      DeepAssert.Equal(source, copy);
      new LevelMapEditor(copy, TestMaps.OneSpace.WorldSeed).AddSpace();

      // Assert: A different instance; the source is untouched by the change to the copy.
      Assert.NotSame(source, copy);
      Assert.Equal(spaceCount, source.Spaces.Count);
      Assert.Equal(spaceCount + 1, copy.Spaces.Count);
    }
  }

  /// <summary>Rejection assertions.</summary>
  public sealed class RejectedTests
  {
    [Fact]
    public void Rejected_ThrowsWithoutChange_PassesAndReturnsException()
    {
      // Arrange: An action that only throws.
      var editor = TestMaps.OneSpace.CreateEditor();
      var thrown = new InvalidOperationException("no");

      // Act: Both overloads.
      var fromMap = EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => throw thrown);
      var fromEditor = EditorAssert.Rejected<InvalidOperationException>(editor, () => throw thrown);

      // Assert: The thrown exception is handed back.
      Assert.Same(thrown, fromMap);
      Assert.Same(thrown, fromEditor);
    }

    [Fact]
    public void Rejected_NoThrow_Fails()
    {
      // Arrange: An action that succeeds.
      var editor = TestMaps.OneSpace.CreateEditor();

      // Act/Assert: Not throwing is a failed assertion.
      Assert.ThrowsAny<XunitException>(() => EditorAssert.Rejected<InvalidOperationException>(editor, () => { }));
    }

    [Fact]
    public void Rejected_OtherExceptionType_Fails()
    {
      // Arrange: An action throwing a different (derived) type than expected.
      var editor = TestMaps.OneSpace.CreateEditor();

      // Act/Assert: The type must match exactly.
      Assert.ThrowsAny<XunitException>(() =>
        EditorAssert.Rejected<ArgumentException>(editor, () => throw new ArgumentOutOfRangeException("x")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rejected_ChangesMapBeforeThrowing_Fails(bool viaEditorOverload)
    {
      // Arrange: An action that adds a space, then throws the expected type.
      var editor = TestMaps.OneSpace.CreateEditor();
      Action act = () =>
      {
        editor.AddSpace();
        throw new InvalidOperationException("partial write");
      };

      // Act/Assert: The partial change is caught by the deep comparison.
      Assert.ThrowsAny<XunitException>(() =>
      {
        if (viaEditorOverload) EditorAssert.Rejected<InvalidOperationException>(editor, act);
        else EditorAssert.Rejected<InvalidOperationException>(editor.Map, act);
      });
    }
  }
}
