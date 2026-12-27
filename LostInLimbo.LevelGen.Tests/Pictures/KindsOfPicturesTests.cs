namespace LostInLimbo.LevelGen.Tests.Pictures;

/// <summary>Tests which parts of the picture tool may know which others, by reading its code.</summary>
public sealed class KindsOfPicturesTests
{
  [Theory]
  [InlineData("Drawing", "Isometric", "TopDown")]
  [InlineData("Scenes", "Isometric", "TopDown")]
  [InlineData("Isometric", "TopDown")]
  [InlineData("TopDown", "Isometric")]
  public void SharedCode_KnowsNoKind_AndKindsDontKnowEachOther(string folder, params string[] unknown)
  {
    // Arrange: The code of the folder and those below it, found from the solution's folder.
    var root = new DirectoryInfo(AppContext.BaseDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "LostInLimbo.slnx"))) root = root.Parent;
    var files = Directory.GetFiles(Path.Combine(root!.FullName, "LostInLimbo.LevelGen.Pictures", folder), "*.cs", SearchOption.AllDirectories);

    // Assert: No file names a namespace or class of a kind it shouldn't know.
    Assert.NotEmpty(files);
    foreach (var file in files)
      foreach (var kind in unknown)
        Assert.False(File.ReadAllText(file).Contains(kind, StringComparison.Ordinal), $"{Path.GetFileName(file)} in {folder} names {kind}.");
  }
}
