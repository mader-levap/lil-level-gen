using LostInLimbo.LevelGen.Pictures.Cli;
using LostInLimbo.LevelGen.Pictures.Images;

namespace LostInLimbo.LevelGen.Tests.Pictures.Images;

/// <summary>Tests over every picture of <see cref="PictureCatalog"/>.</summary>
public sealed class PictureCatalogTests
{
  /// <summary>Names of all pictures.</summary>
  public static TheoryData<string> Names => new(PictureCatalog.All.Select(picture => picture.Name));

  [Theory]
  [MemberData(nameof(Names))]
  public void Name_IsAnAllowedFileName(string name)
  {
    // Assert: the name of a picture is its default file name.
    Assert.True(PictureOptionsParser.IsFileName(name), $"'{name}' can't be a file name.");
  }

  [Theory]
  [MemberData(nameof(Names))]
  public void Draw_Twice_GivesTheSamePicture(string name)
  {
    // Arrange
    var picture = PictureCatalog.Find(name)!; // the name comes from the catalog

    // Act
    var (first, second) = (PictureCatalog.Draw(picture), PictureCatalog.Draw(picture));

    // Assert
    Assert.True(first == second, $"{name} isn't the same twice.");
  }

  [Theory]
  [MemberData(nameof(Names))]
  public void ShowsBefore_TellsWhetherOlderBoxesChangeThePicture(string name)
  {
    // Arrange
    var picture = PictureCatalog.Find(name)!; // the name comes from the catalog

    // Act: this version's boxes stand in for the older ones.
    var isChanged = PictureCatalog.Draw(picture, PictureCatalog.BoxesOf(picture)) != PictureCatalog.Draw(picture);

    // Assert
    Assert.True(isChanged == picture.ShowsBefore, $"{name}: older boxes change it: {isChanged}, ShowsBefore: {picture.ShowsBefore}.");
  }

  [Fact]
  public void Draw_WithOlderBoxes_AddsTheBeforeHalf()
  {
    // Arrange
    var picture = new FillerDirectionEffects();

    // Act: this version's boxes stand in for the older ones.
    var both = PictureCatalog.Draw(picture, PictureCatalog.BoxesOf(picture)).Svg;

    // Assert
    Assert.Contains(">Before<", both);
    Assert.DoesNotContain(">Before<", PictureCatalog.Draw(picture).Svg);
  }

  [Fact]
  public void Draw_OlderBoxesOfAnotherPicture_ThrowsWithTheScene() =>
    Assert.Contains("'edge'", Assert.Throws<ArgumentException>(() => PictureCatalog.Draw(new FillerDirectionEffects(), PictureCatalog.BoxesOf(new SmallAnnex()))).Message);

  [Fact]
  public void Names_AreUniqueAndFitForFiles()
  {
    // Assert: no name twice; lower-case words and digits joined by hyphens.
    Assert.True(PictureCatalog.All.Select(picture => picture.Name).Distinct().Count() == PictureCatalog.All.Count, "Two pictures share a name.");
    Assert.All(PictureCatalog.All, picture => Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", picture.Name));
  }
}
