using LostInLimbo.LevelGen.Pictures;
using LostInLimbo.LevelGen.Pictures.Cli;

namespace LostInLimbo.LevelGen.Tests.Pictures.Cli;

/// <summary>Tests of <see cref="PictureOptionsParser"/> and the exit code of bad arguments.</summary>
public sealed class PictureOptionsParserTests
{
  [Fact]
  public void Parse_DrawWithEveryOption_ReadsThem()
  {
    // Act: Parse a drawing with all of its options.
    var (options, errors) = PictureOptionsParser.Parse(["draw", "filler-direction-effects", "--out", "a", "--before", "b.txt", "--no-png"]);

    // Assert: Every value is read.
    Assert.Empty(errors);
    var expected = new PictureOptions { Command = EnPictureCommand.Draw, Picture = "filler-direction-effects", Out = "a", Before = "b.txt", WithPng = false };
    Assert.Equal(expected, options);
  }

  [Theory]
  [InlineData("list", EnPictureCommand.List)]
  [InlineData("boxes small-annex --out a", EnPictureCommand.Boxes)]
  [InlineData("map small-annex --out a", EnPictureCommand.Map)]
  [InlineData("draw nothing --help", EnPictureCommand.Help)]
  public void Parse_OtherCommands_AreKnown(string line, object command)
  {
    // Act: Parse the line.
    var (options, errors) = PictureOptionsParser.Parse(line.Split(' '));

    // Assert: The command, without errors; help wins over a bad picture name.
    Assert.Empty(errors);
    Assert.Equal((EnPictureCommand)command, options.Command);
  }

  [Theory]
  [InlineData("", "command is missing")]
  [InlineData("paint", "Unknown command 'paint'")]
  [InlineData("draw", "name of a picture is missing")]
  [InlineData("draw nothing", "Unknown picture 'nothing'")]
  [InlineData("draw small-annex --size 3", "Unexpected argument '--size'")]
  [InlineData("draw small-annex --out", "--out needs a value")]
  [InlineData("draw small-annex --out --no-png", "--out needs a value")]
  [InlineData("draw small-annex --before b.txt", "'small-annex' shows only one library version")]
  [InlineData("draw --before b.txt small-annex", "'small-annex' shows only one library version")]
  [InlineData("draw large-rooms --before b.txt", "'large-rooms' shows whole rooms and has no scenes, so --before")]
  [InlineData("boxes large-rooms", "'large-rooms' shows whole rooms and has no scenes, so only draw")]
  [InlineData("map furnished-rooms --out a", "'furnished-rooms' shows whole rooms and has no scenes, so only draw")]
  [InlineData("boxes small-annex --before b.txt", "Unexpected argument '--before'")]
  [InlineData("map small-annex --no-png", "Unexpected argument '--no-png'")]
  [InlineData("map", "name of a picture is missing")]
  [InlineData("list small-annex", "Unexpected argument 'small-annex'")]
  public void Parse_BadArguments_AreReported(string line, string expected)
  {
    // Act: Parse the line.
    var errors = PictureOptionsParser.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Errors;

    // Assert: An error says what is wrong.
    Assert.True(errors.Any(error => error.Contains(expected, StringComparison.Ordinal)), $"Expected '{expected}' in: {string.Join(" | ", errors)}");
  }

  [Theory]
  [InlineData("x.png", "'x.png' may contain only")]
  [InlineData("annex.svg", "'annex.svg' may contain only")]
  [InlineData("some/folder/annex.svg", "'annex.svg' may contain only")]
  [InlineData("Annex", "'Annex' may contain only")]
  [InlineData("my annex", "'my annex' may contain only")]
  [InlineData("zażółć", "'zażółć' may contain only")]
  [InlineData("..", "'..' may contain only")]
  [InlineData("folder/", "needs a file name")]
  [InlineData("", "needs a file name")]
  public void Parse_OutWithBadFileName_IsReported(string path, string expected)
  {
    foreach (var command in new[] { "draw", "boxes", "map" })
    {
      // Act: Parse the path as the output of each command.
      var errors = PictureOptionsParser.Parse([command, "small-annex", "--out", path]).Errors;

      // Assert: Exactly one error, which says what is wrong.
      Assert.True(errors.Count == 1 && errors[0].Contains(expected, StringComparison.Ordinal),
        $"{command}: expected '{expected}' in: {string.Join(" | ", errors)}");
    }
  }

  [Theory]
  [InlineData("annex")]
  [InlineData("a_b-2")]
  [InlineData("some/folder/annex")]
  [InlineData("../My Folder v1.0/annex")]
  public void Parse_OutWithGoodFileName_IsKept(string path)
  {
    // Act: Parse the path as a drawing's output.
    var (options, errors) = PictureOptionsParser.Parse(["draw", "small-annex", "--out", path]);

    // Assert: Only the file name is restricted, not its folder.
    Assert.True(errors.Count == 0, $"Errors: {string.Join(" | ", errors)}");
    Assert.True(options.Out == path, $"Out: '{options.Out}'.");
  }

  [Fact]
  public void Main_UnknownPicture_EndsWithCodeOne() =>
    // Act/Assert: A bad argument ends the program with 1.
    Assert.Equal(1, Program.Main(["draw", "nothing"]));
}
