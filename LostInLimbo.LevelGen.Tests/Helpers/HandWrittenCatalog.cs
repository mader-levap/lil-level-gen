namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Excerpts of catalog files as a person would write them.</summary>
internal static class HandWrittenCatalog
{
  /// <summary>Shared tables with one entry each.</summary>
  public const string Assets = """
    {
      "catalogVersion": 1, "id": "home",
      "boundaryTypes": {
        "wall.partition": { "kind": "Wall", "flags": "BlocksMovement, BlocksSight, Mountable", "thickness": 0.12 }
      },
      "colorSets": {
        "towel": [ { "color": "#D9CDB4", "weight": 3 }, { "color": "#4F6480" } ]
      },
      "textureSets": {
        "label": { "image": [1024, 512], "size": [0.06, 0.08], "textures": [ { "rect": [8, 16, 240, 320], "weight": 2, "description": "A lemon" }, { "rect": [264, 16, 240, 320] } ] }
      },
      "wearSets": {
        "paper": {
          "description": "Torn patches", "textureSize": 512, "repeat": 0.25, "loss": { "start": 0.3, "share": 0.4, "depth": 0.0003, "color": "#CBBB99" },
          "deposit": { "share": 0.6, "opacity": 0.5 }
        }
      },
      "materials": {
        "wallpaper.floral.green": { "tags": ["t.wallpaper", "c.floral", "c.cheap"], "params": { "texture": "wp_floral_green", "tiling": "1" } },
        "terry": { "params": { "color": "towel" } },
        "paper": { "params": { "color": "#FFFFFF", "textureSet": "label", "wear": "paper" } }
      },
      "assets": {
        "home.tv.crt": {
          "kind": "Entity", "tags": ["o.home", "t.furniture", "t.electronics", "t.tv", "t.tabletop", "c.cheap", "c.old"],
          "box": { "min": [-0.3, 0, 0], "max": [0.3, 0.45, 0.5] }, "occupancy": "Body", "mount": "Floor",
          "materialSlots": [ { "slot": "body", "from": "Fixed", "material": "plastic.beige" } ],
          "variants": [ { "weight": 1, "tags": ["w.worn"], "materials": { "body": "plastic.beige.dirty" } } ],
          "model": "props/home/tv_crt"
        }
      }
    }
    """;

  /// <summary>A theme with subthemes, zones, includes and a knob.</summary>
  public const string Home = """
    {
      "catalogVersion": 1, "key": "home", "name": "Home", "structuralRank": 10, "builder": "home.block",
      "subthemes": {
        "block":   { "weight": 3, "builder": "home.block", "context": { "prefer": { "c.cheap": 2, "c.luxury": 0.3 } } },
        "house":   { "rank": 1, "weight": 2, "builder": "home.house", "graph": { "nodesMax": 12 } },
        "mansion": { "rank": 2, "weight": 1, "builder": "home.mansion", "graph": { "nodesMin": 6 }, "context": { "prefer": { "c.luxury": 4, "c.cheap": 0.1 } } }
      },
      "zones": {
        "bathroom": { "rank": 2, "context": { "prefer": { "f.bathroom": 4 } }, "defaults": { "finishes": { "WallInterior": "tile.white.small" } } },
        "balcony":  { "enclosure": "Attached" }
      },
      "assets": [
        { "tags": ["o.home", "t.furniture"] },
        { "keys": ["shared.toilet.basic"], "zones": ["bathroom"] },
        { "tags": ["o.hospital", "t.furniture"], "minDegeneration": 100, "weight": 0.2 }
      ],
      "materials": [
        { "tags": ["t.wallpaper"] }
      ],
      "knobs": {
        "era": {
          "default": "modern",
          "values": {
            "modern": {},
            "soviet": {
              "weight": 0.5,
              "context": { "prefer": { "c.soviet": 4, "c.modern": 0.2 } },
              "defaults": { "finishes": { "WallInterior": "wallpaper.soviet.brown" } }
            }
          }
        }
      }
    }
    """;
}
