# Map generation for Lost in Limbo: scratchpad

> The current overview is `MAP.md`. This file keeps the original raw ideas and wording; where the two disagree, `MAP.md` and `MAP-NOTES.md` win.

This was the scratchpad for the overview document describing the procedural map generation algorithm for a survival horror game. The overview now lives in `MAP.md`.

It will be very ambitious and complex algorithm, so its creation is divided into multiple **undertakings**, each one with its own markdown file. Every undertaking has discussion of goals, planned phases, current status, notes, history and other needed data to keep track of given undertaking.

## Status

- Discus general goals of map generator.
- Work out what undertakings we need.

## Goals

This generator is ambitious. It should generate pretty realistic environment that you could imagine finding yourself in - and then, if `Degeneration` value is high enough, twist them into surreal, warped, disturbing places. Shades of horror, shades of liminal spaces like Backrooms, shades of eldrith locations.

Preliminary idea to refine further in future: **fractal builders**. Who knows, maybe after confering with AI we will come up with something else, but for now we have this.

### Algo

First, lets define **sXarea**: Volume of level is divided into areas, inside these divided again into subareas (or **s1areas**), inside these divided yet again into subsubareas (or **s2areas**) etc. Areas have rectangular shape, are tiled as 3d blocks and each block is 1x1x1m, including any walls/floor/ceiling (as space taken by these is not 0). Multiple areas can be attached to each other in any way (including intersecting areas, area within area etc) and generator must take care to generate correctly any needed passages or transitions between areas.

In short:
- First, we build baseline reality using fractal builders. That will fill complex data structures that represent sXareas, down to lowest level where we will describe physical geometry (floor, ceiling, walls).
- Second, we warp/twist/change it as needed. That includes transitions between blocks and sXareas.
- Third, based on data generated in previous steps, we generate data that will directly be used by consumers of this library to put meshes for level geometry, entities and other objects where needed in world of chosen game engine.

### Fractal builders

What I mean by "fractal builder"? Easiest to explain by example:

RNG gods gave `MapBuilderHome` (builder that knows how to make home themed environments) large area to work with: **300x150x18** (height is 18 because each block is 1x1m, so every storey is 3 blocks high). Builder on this scale picks subtheme "apartment block", since it sees it is good fit.

That means calling `MapSubBuilderAppBlock` to work. It divides available area into storeys (making **s1areas**), reserving another bunch of s1areas for elevators/stairs cutting through all storeys, marking special points like entrance to building etc. These s1areas gets tags and other additional data so subsequent builders know what to do with it.

For each s1area (tagged as storey) next builder is picked (allowing for mixing themes), but in this example we will pick `MapBuilderHome` again for s1area representing second lowest storey (lowest is basement in this example, as RNG gods agreed that this apartment block should get basement). Now, this time `MapBuilderHome` sees tags, sees available space being only 3 blocks high, it also sees entrance marker. It knows it has single storey to work with and needs to make internal layout of this storey: determine s2areas for main corridors (taking care it starts at entrance and go next to elevators and stairs) and s2areas for every apartment. It will also mark expected passages between s2areas.

What happens next? For each s2area next builder is picked. On that scale `MapBuilderHome` sees it needs to, depending on s2area's tags, design flat (dividing it further into s3areas: rooms, annexes, balcony etc) or public corridor or whatever else is there.

When we land on low enough level, we create actual geometry of room and fill it with decoration, furniture, special locations like monster spawnpoints etc.

Every builder must be able to deal with environment of pretty much any size. For bathroom builder, 1x1 bathroom could be just toilet seat behind door, yet entire area would be something straight from some Backrooms level full of bathroom appliances in endless configurations. Spaces that are large enough would often get interior walls.

Is it absurdly ambitious? Yes! But with help of AI, I think I have chance of pulling it off.

### Degeneration

Most influential factor is `Degeneration` value. The higher it is, the more dreanged architecture will be generated. At low values we will get some beigin effects:
- **natural**: like cracks, dusty floors, rusty or moldy surfaces, blood splashes, windows or doorframes filled with bricks, dripping water and generally degraded environment.
- **subtle unnatural**: like building from example above not being exactly up to building code in various ways - for example, stairs that go only to second storey, missing walls between apartment and public corridor, flat that is two storeys high, elevator with nonsensical buttons that is nowhere near public corridor etc.

It gets worse from there. As player progress in game, they can choose higher difficulty and therefore higher `Degeneration`. Furniture is on wall or ceiling in defiance of gravity. There is additional storey between other storeys that is only 1 block high, forcing player to crawl into claustrophobic space. Some room is infinitely tall. You can spot pulsating flesh in cracks. Windows or doors aren't bricked anymore and you wish they were, for you can spot *things* through them. Even layout itself will be warped, melting unrelated things. Toilet annex in place of kitchen annex is mildest of architectural horrors you will encounter.

One of major challenges will be mixing themes. As `Degeneration` increases, map layouts will be increasingly unhinged, with mixes happening more often. For example, player enters home and then they see someone had grand old idea of putting torture room straight from middle ages (actually from "gothic castle" theme) in middle, between living room and kitchen. Easy to do by design of fractal builder, just use builder from different theme in one of sXareas representing room of flat. Algorithm will have to ensure geometry from two coexisting themes won't collide, glitch, overlap or just look buggy. It has to look normal, in sense that it is obvious for player it is deliberate and not bug in game.

Most likely, after base level geometry is built, we will have separate set of `Morpher`s that change and twist existing geometry. These also will have task of making transitions between themes more natural, as I expect separate set of meshes will be needed for spaces between meshes belonging to different themes.

### Themes

So, what are themes, actually? **They are content within sXarea with particular consistent look and feel, both visually and architecturally.**

Builder of theme will not only use certain set of meshes, but also will construct areas in specific way. Layout of apartment building is different than hospital or castle, after all.

**Subthemes are variants within theme.** For example, Home theme could contain subthemes for typical flat, mansion, studio apartment etc.

## Undertakings

Current preliminary list of undertakings:
- **01: data structures.** `LilMap`, spaces, area tree, cells/faces/openings/features, passages, entities, realization entry shape, serialization, geometry validation.
- **02: placeholder builder.** One hardcoded room, realized very simply into `debug.*` pieces.
- **03: editor app.** The Stride editor spawns the placeholder room from its pieces and redraws only changed chunks as generation steps.
- **04: builder framework.** `AMapBuilder` recursion, builder selection per area, planned passages, step-by-step expansion with valid output after each step.
- **05: map validator.** Reachability on the real grid; map ↔ graph consistency (nodes ↔ areas, edges ↔ passages, conditions ↔ locks, POIs ↔ entities). Early on purpose: everything later relies on it.
- **06: first real theme.** Home / apartment block, no degeneration.
- **07: theme catalog and realization.** `Thm*` data and the pass turning geometry into asset keys.
- **08: features.** Stairs, elevators, multiple storeys.
- **09+: morphers and degeneration.** Natural → subtle unnatural → surreal; theme mixing and transition pieces; portals between spaces.
