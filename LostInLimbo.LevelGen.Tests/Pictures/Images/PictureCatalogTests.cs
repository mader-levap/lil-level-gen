using LostInLimbo.LevelGen.Pictures.Cli;
using LostInLimbo.LevelGen.Pictures.Images;
using LostInLimbo.LevelGen.Pictures.Isometric;
using LostInLimbo.LevelGen.Pictures.Isometric.Images;

namespace LostInLimbo.LevelGen.Tests.Pictures.Images;

/// <summary>Tests over every picture of <see cref="PictureCatalog"/>.</summary>
public sealed class PictureCatalogTests
{
  /// <summary>Names of all pictures.</summary>
  public static TheoryData<string> Names => new(PictureCatalog.All.Select(picture => picture.Name));

  /// <summary>Names of the pictures that have scenes.</summary>
  public static TheoryData<string> SceneNames => new(PictureCatalog.All.OfType<IScenePicture>().Select(picture => ((IPicture)picture).Name));

  [Theory]
  [MemberData(nameof(Names))]
  public void Name_IsAnAllowedFileName(string name)
  {
    // Act/Assert: The name of a picture is its default file name.
    Assert.True(PictureOptionsParser.IsFileName(name), $"'{name}' can't be a file name.");
  }

  [Theory]
  [MemberData(nameof(Names))]
  public void Draw_Twice_GivesTheSamePicture(string name)
  {
    // Arrange: The picture.
    var picture = PictureCatalog.Find(name)!; // the name comes from the catalog

    // Act: Draw it twice.
    var (first, second) = (PictureCatalog.Draw(picture), PictureCatalog.Draw(picture));

    // Assert: The two are equal.
    Assert.True(first == second, $"{name} isn't the same twice.");
  }

  [Theory]
  [MemberData(nameof(SceneNames))]
  public void ShowsBefore_TellsWhetherOlderBoxesChangeThePicture(string name)
  {
    // Arrange: The picture.
    var picture = (IScenePicture)PictureCatalog.Find(name)!; // the name comes from the catalog

    // Act: This version's boxes stand in for the older ones.
    var isChanged = PictureCatalog.Draw(picture, PictureBoxes.Of(picture)) != PictureCatalog.Draw(picture);

    // Assert: The picture changes only if it says that it shows older boxes.
    Assert.True(isChanged == picture.ShowsBefore, $"{name}: older boxes change it: {isChanged}, ShowsBefore: {picture.ShowsBefore}.");
  }

  [Fact]
  public void Draw_WithOlderBoxes_AddsTheBeforeHalf()
  {
    // Arrange: A picture that shows older boxes.
    var picture = new FillerDirectionEffects();

    // Act: This version's boxes stand in for the older ones.
    var both = PictureCatalog.Draw(picture, PictureBoxes.Of(picture)).Svg;

    // Assert: The half is there only when older boxes are given.
    Assert.Contains(">Before<", both);
    Assert.DoesNotContain(">Before<", PictureCatalog.Draw(picture).Svg);
  }

  [Fact]
  public void Draw_OlderBoxesOfAnotherPicture_ThrowsWithTheScene() =>
    // Act/Assert: The error names the scene that the older boxes lack.
    Assert.Contains("'edge'",
      Assert.Throws<ArgumentException>(() => PictureCatalog.Draw(new FillerDirectionEffects(), PictureBoxes.Of(new SmallAnnex()))).Message);

  [Fact]
  public void Names_AreUniqueAndFitForFiles()
  {
    // Act/Assert: No name twice; lower-case words and digits joined by hyphens.
    Assert.True(PictureCatalog.All.Select(picture => picture.Name).Distinct().Count() == PictureCatalog.All.Count, "Two pictures share a name.");
    Assert.All(PictureCatalog.All, picture => Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", picture.Name));
  }
}
