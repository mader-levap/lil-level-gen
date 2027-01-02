namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>A part of an image, in pixels; <c>[left, top, width, height]</c> in JSON.</summary>
/// <param name="Left">First column.</param>
/// <param name="Top">First row, counted from the upper edge of the image.</param>
/// <param name="Width">Number of columns.</param>
/// <param name="Height">Number of rows.</param>
public readonly record struct ThmPixelRect(int Left, int Top, int Width, int Height);
