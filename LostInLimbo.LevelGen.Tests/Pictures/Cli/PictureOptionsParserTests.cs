using LostInLimbo.LevelGen.Pictures;
using LostInLimbo.LevelGen.Pictures.Cli;

namespace LostInLimbo.LevelGen.Tests.Pictures.Cli;

/// <summary>Tests of <see cref="PictureOptionsParser"/> and the exit code of bad arguments.</summary>
public sealed class PictureOptionsParserTests
{
  [Fact]
  public void Parse_DrawWithEveryOption_ReadsThem()
  {
    // Act
    var (options, errors) = PictureOptionsParser.Parse(["draw", "small-annex", "--out", "a.svg", "--before", "b.txt", "--no-png"]);

    // Assert: every value is read.
    Assert.Empty(errors);
    Assert.Equal(new PictureOptions { Command = EnPictureCommand.Draw, Picture = "small-annex", Out = "a.svg", Before = "b.txt", WithPng = false }, options);
  }

  [Theory]
  [InlineData("list", EnPictureCommand.List)]
  [InlineData("boxes small-annex --out a.txt", EnPictureCommand.Boxes)]
  [InlineData("map small-annex --out a.lilmap", EnPictureCommand.Map)]
  [InlineData("draw nothing --help", EnPictureCommand.Help)]
  public void Parse_OtherCommands_AreKnown(string line, object command)
  {
    // Act
    var (options, errors) = PictureOptionsParser.Parse(line.Split(' '));

    // Assert: the command, without errors; help wins over a bad picture name.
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
  [InlineData("boxes small-annex --before b.txt", "Unexpected argument '--before'")]
  [InlineData("map small-annex --no-png", "Unexpected argument '--no-png'")]
  [InlineData("map", "name of a picture is missing")]
  [InlineData("list small-annex", "Unexpected argument 'small-annex'")]
  public void Parse_BadArguments_AreReported(string line, string expected)
  {
    // Act
    var errors = PictureOptionsParser.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Errors;

    // Assert: an error says what is wrong.
    Assert.True(errors.Any(error => error.Contains(expected, StringComparison.Ordinal)), $"Expected '{expected}' in: {string.Join(" | ", errors)}");
  }

  [Fact]
  public void Main_UnknownPicture_EndsWithCodeOne() => Assert.Equal(1, Program.Main(["draw", "nothing"]));
}
