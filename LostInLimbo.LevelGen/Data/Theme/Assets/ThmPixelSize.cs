namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>Size of an image in pixels; <c>[width, height]</c> in JSON.</summary>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
public readonly record struct ThmPixelSize(int Width, int Height);
