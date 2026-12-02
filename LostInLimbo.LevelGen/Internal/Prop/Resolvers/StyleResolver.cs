using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;

namespace LostInLimbo.LevelGen.Internal.Prop.Resolvers;

/// <summary>
/// Resolves style configuration.
/// </summary>
/// <param name="propMain">Property dataset.</param>
/// <param name="propData">Internal data supporting config generation.</param>
internal sealed class StyleResolver(PropMain propMain, PropData propData)
  : AResolver<CnfStyle>(propMain, propData, SaltStyleResolver)
{
  /// <summary>Salt for the style resolver sub-seed; keeps this pass off other passes' streams.</summary>
  private const long SaltStyleResolver = 0x6366677374796C65; // "cfgstyle"

  /// <inheritdoc/>
  /// <remarks>
  /// Resolve style configuration based on given property dataset.
  /// </remarks>
  /// <returns>Resolved style configuration.</returns>
  public override CnfStyle Execute()
  {
    return CnfStyle.Default with
    {
      // For now nothing in style configuration.      
    };
  }
}