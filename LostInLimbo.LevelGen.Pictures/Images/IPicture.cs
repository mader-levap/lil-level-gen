using LostInLimbo.LevelGen.Pictures.Drawing;

namespace LostInLimbo.LevelGen.Pictures.Images;

/// <summary>One picture. Register it in <see cref="PictureCatalog"/>.</summary>
internal interface IPicture
{
  /// <summary>Unique name on the command line and of the files: lowercase words joined by hyphens.</summary>
  string Name { get; }

  /// <summary>What it shows, one line.</summary>
  string Description { get; }

  /// <summary>Lay it out.</summary>
  /// <returns>The sheet.</returns>
  Sheet Layout();
}
