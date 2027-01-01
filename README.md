# Lost in Limbo (LiL) solution

This is the solution for all C# projects related to the level generator library. It will be used by the level editor and **Lost in Limbo**, the future game I want to develop later.

Read the entire `README.md`. There is some configuration that needs to be done before everything works.

## Important

- All repositories should live in the same parent directory, for example:
```
[ROOT_DIR]/
 ├─ lil-level-editor/
 └─ lil-level-gen/
```

## Level generation

### Usage

#### Generate world

Use `LevelGenSession` instance.

Very simple example using default props:
```csharp
private readonly LevelGenSession _levelGenSession = new();
ThmCatalog catalog = LoadCatalog(); // See "Load theme data".
PropMain propMain = new();
CnfLevelGeneration config = LevelGenConfig.Execute(propMain, catalog);
_levelGenSession.Start(EnRunKind.All, config, catalog, props: propMain);
```

- `catalog` is the theme data: assets, degeneration data and themes. One catalog can be shared by any number of sessions. `Execute` draws the level's style from it, and `Start` refuses a config whose style names something the catalog lacks.
- For now every level is a placeholder room, whose builder asks for certain `debug.*` entries by name (walls, doors, furniture); `Start` refuses a catalog without them and names what is missing. The library contains no catalog. Home's real one is in `Catalog/Home/` of this repository; it is being built up together with its builders, so only single rooms can be generated from it so far (`CnfMap.Start.Builder` `room.bathroom` or `room.toilet`). The level editor has one in files, `LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Catalog/`. Tests and tools of this solution use `DebugThemeCatalog` (built in code) and `HomeCatalog` (reads `Catalog/Home/`) of the project `LostInLimbo.LevelGen.Support`, which is not packed.
- `props` is optional: the session only stores the properties in the world, next to the config.

#### Load theme data

The library reads theme data from JSON text; opening the files is up to you:
```csharp
ThmAssets assets = LevelGenSerializer.DeserializeAssets(File.ReadAllText("_assets.json"));
ThmDegeneration degeneration = LevelGenSerializer.DeserializeDegeneration(File.ReadAllText("_degeneration.json"));
ThmTheme home = LevelGenSerializer.DeserializeTheme(File.ReadAllText("home.json"));
ThmCatalog catalog = ThmCatalog.Create(assets, degeneration, new[] { home }); // Throws when the data has errors.
```

The assets may be split into `_assets.json` and any number of files `_assets-<name>.json` of the same format. `AssetsParts` tells them by their names and joins them, as if they were one file; an entry in two files is an error:
```csharp
(string File, ThmAssets Assets)[] parts = Directory.EnumerateFiles(folder).Select(path => Path.GetFileName(path)).Where(AssetsParts.IsPart)
  .Select(file => (file, LevelGenSerializer.DeserializeAssets(File.ReadAllText(Path.Combine(folder, file))))).ToArray();
ThmAssets assets = AssetsParts.Join(parts);
```

`ThemeCatalogValidation.Validate` lists all errors and warnings instead of throwing.

#### Save/load of world

Save and load a generated world (binary; the library only works on streams, files are up to you):
```csharp
LilWorld? world = _levelGenSession.World();
using (var file = File.Create("level.lilw")) LevelGenWorldSerializer.Write(world!, file);
using (var file = File.OpenRead("level.lilw")) world = LevelGenWorldSerializer.Read(file);
```

A world saved while its generation was paused can be continued, also in another session:
```csharp
if (LevelGenSession.CanRestore(world, out string? problem))
{
  _levelGenSession.Restore(world);           // Paused, like before saving; false while a run is in flight.
  _levelGenSession.Resume(EnRunKind.Step);
}
```

## Releases

### One-time setup on the LevelGen side
Setup is per machine. Register the feed:

```bash
dotnet nuget add source "[ABSOLUTE_PATH_TO_ROOT_DIR]\lil-level-gen\artifacts\packages" --name lil-local
```

Verify it:
```bash
dotnet nuget list source
```

Should show `lil-local` among other sources.

### One-time setup on the consumer's side

In the consuming project (for example `LevelEditor`) add the reference:

```bash
dotnet add LostInLimbo.LevelEditor.Game\LostInLimbo.LevelEditor.Game.csproj package LostInLimbo.LevelGen --version 0.0.1
```

Adjust the project name and version if they differ at the moment.

### Generating local NuGet package

You run this every time you want a new, updated version of the library. You must bump the version first.
Pack the library into the local feed folder (gitignored):

```bash
dotnet pack LostInLimbo.LevelGen/LostInLimbo.LevelGen.csproj -c Release -o artifacts/packages
```

The consuming project will also need its version bumped (e.g. `<PackageReference Include="LostInLimbo.LevelGen" Version="0.0.2" />` in `.csproj`), unless you set `Version="*"` or the more restrictive `Version="0.0.*"`.

### Other

Notes:

- NuGet caches packages by version. After changing the library, bump `<Version>` in `LostInLimbo.LevelGen.csproj` before packing again, otherwise consumers keep resolving the cached copy.
- You can clear the cache with `dotnet nuget locals global-packages --clear`.

## Testing

### Standard

Run in terminal:
```bash
dotnet test LostInLimbo.slnx
```

### With coverage

#### In Visual Studio Code
You need C# Dev Kit extension from Microsoft.

- Open Test Explorer (flask icon in the Activity Bar) — your xUnit tests appear grouped by class.
- Click Run All Tests with Coverage (the coverage play-button next to the normal Run button), or right-click a subset.
- Results: per-file coverage percentages in the Explorer view, inline green/red coverage overlay in the editor, and a Test Coverage toolbar to jump between uncovered blocks. Toggle the overlay via Test: Show Inline Coverage (Ctrl+; Ctrl+Shift+I).

#### In CLI

Run in terminal:

```bash
dotnet test LostInLimbo.slnx --collect:"XPlat Code Coverage" --settings coverlet.runsettings --nologo
```

It will generate report `coverage.cobertura.xml` in directory `LostInLimbo.LevelGen.Tests\TestResults\<guid>\`.

### Seed sweep (mass generation)

`LostInLimbo.LevelGen.SeedSweep` is a console harness, not part of `dotnet test`. It generates many levels through the whole pipeline via the public API and checks each graph against its props and config. It reports hard errors, such as broken structure, impossible POIs, unreachable nodes, validator failures and non-deterministic reruns. Each map is checked too: map validator issues, pieces left stale after realization, areas still pending once the map phase is over, and a finished map without any space or without pieces; the map report lists map means, per-difficulty means (size per axis, spaces, areas, chunks, owned cells, cells in use, surface cells with a floor and walkable ones with room for a 2-cell-high player) and map shortfalls (fewer than 5 areas). It also reports suspicious results, such as obstacles that only lock secret passages, keys lying next to their door in the start node, and connectivity shortfalls. Validator warnings are listed separately (report section and a `Warnings` CSV column) and never count as errors.

Run in terminal (Release is much faster):

```bash
dotnet run --project LostInLimbo.LevelGen.SeedSweep -c Release
dotnet run --project LostInLimbo.LevelGen.SeedSweep -c Release -- --runs 2000 --difficulty 5-10
dotnet run --project LostInLimbo.LevelGen.SeedSweep -c Release -- dump 924 967
dotnet run --project LostInLimbo.LevelGen.SeedSweep -c Release -- dump --text-seed 148 --difficulty 5 --many-themes on
dotnet run --project LostInLimbo.LevelGen.SeedSweep -c Release -- --catalog ../lil-level-editor/LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Catalog
dotnet run --project LostInLimbo.LevelGen.SeedSweep -c Release -- --start room.bathroom --catalog Catalog/Home
```

The one with `AdvPlaceholder` generates the levels that the level editor shows; without `--catalog` the furniture differs a little. The last one generates single bathrooms of the home theme. `--catalog Catalog/Home` needs `--start` with a room builder (`room.bathroom`, `room.toilet`): the default builder, the placeholder room, needs the debug theme.

| Option | Default | Meaning |
|---|---|---|
| `--runs N` | 10000 | Number of runs. Sweep only. |
| `--difficulty A[-B]` | 0-20 | Difficulty or range; runs cycle through it. |
| `--many-themes on\|off\|both` | both | `both` alternates per difficulty cycle. |
| `--seed-prefix P` | `sweep` | Text seed of run `i` is `P-i`. Not with `--text-seed`. |
| `--start-index N` | 0 | Index of the first run. Sweep only. |
| `--determinism-every N` | 25 | Generate every Nth run twice and compare; 0 disables. Sweep only. |
| `--parallel N` | 0 | Degree of parallelism; 0 uses half of the logical processors, but at least 1. |
| `--end-at-phase graph\|map\|all` | all | Stop each generation after this phase, e.g. `graph` to measure only prepass and graph. Successful runs then end `Paused` instead of `Finished`. |
| `--run-kind all\|area\|step` | all | How each generation is driven. `all`: one `Start`. `area`/`step`: `Start` with that kind, then `World()` and `Resume` after every pause until the run ends, as the editor app does; measures the per-execution overhead. Generation time is cumulative over executions (without the library's publish copies); wall time and allocations include those copies and the intermediate `World()` copies. The determinism rerun is then an `all` run, so it also checks that stepping builds the same world. `runs.csv` column `Executions` counts `Start` plus every `Resume`. |
| `--start BUILDER` | the library's default | Map builder every run starts with (`CnfMap.Start.Builder`), warm-up included. An unknown name is refused with the list of known ones. |
| `--catalog DIR` | debug catalog | Folder of the theme catalog to generate from: `_assets.json` (and its parts `_assets-<name>.json`), `_degeneration.json` and one file per theme. |
| `--timeout-seconds N` | 20 | Per-run timeout. A run that exceeds it is canceled and is an error; the next run waits up to 10 s until it has stopped. |
| `--warmup N` | 420 | Untimed warm-up runs before measuring (run in parallel); 0 disables. |
| `--out DIR` | `LostInLimbo.LevelGen.SeedSweep/TestResults` | Output root. |
| `--help`, `-h` | | Usage. |

Run indices are reproducible: `dump <index>` with the same `--difficulty`, `--many-themes`, `--seed-prefix`, `--start` and `--catalog` options regenerates the exact run from a sweep report. `dump` refuses the options marked "Sweep only", because they have no effect on it.

Each invocation writes a new folder `LostInLimbo.LevelGen.SeedSweep/TestResults/<yyyyMMdd-HHmmss>/` (gitignored):
- A sweep writes `report_main.md` (header, errors, warnings, timing; also printed to the console), `report_graph.md` (graph means, shortfalls, builders, connectivity), `report_map.md` (map means and shortfalls, and what builders gave up, such as fixtures left out; only when maps were generated, so not with `--end-at-phase graph`), `runs.csv` (one row per run with all metrics) and `options.md`.
- A dump writes `dump-*.md` (and `options.md`). A run that validation rejected is dumped with its graph and the errors.

Exit codes: 0 = no errors, 1 = at least one run with errors (warm-up included), 2 = invalid arguments or a catalog that can't be used, 3 = the results can't be written (e.g. `--out` names a file).

Timing in the report is generation time measured by the library (`GenerationStatus.Elapsed`): exact, without polling delay. The timing section also has an allocation table and the CSV an `AllocatedKb` column: bytes allocated process-wide while each run generated (`GC.GetTotalAllocatedBytes`, without the consumer copy made by `World()`); exact only with `--parallel 1`. The CSV also has `WallMs`, the harness' wall time including status polling (the harness spins for the first 2 ms, then sleeps, which usually adds 1-2 ms and more when the CPU is busy; on Windows it sets the timer to 1 ms for this, because a sleep would otherwise last up to ~15 ms). Before measuring, the harness generates `--warmup` untimed levels in parallel (own `warmup-i` seeds, both builders, all difficulties) and runs with tiered JIT disabled, so measured runs see fully compiled code. Parallel runs still share the CPU; use `--parallel 1` for the cleanest numbers. The report's slowest-runs table has a Comment column with likely reasons: first run on a harness thread, JIT or garbage collection during the run (process-wide counters, so likely rather than proven), or a comparison with runs of the same builder and Size (heavy level vs. outlier worth a `dump`).

### Pictures

`LostInLimbo.LevelGen.Pictures` draws pictures as SVG, for docs and questions. There are two kinds:

- **Isometric** (`Isometric/`): small scenes put together by hand (walls, floors, roofs, holes, doors, windows), seen at an angle. The tool builds a real map of each scene, lets the library realize it, and draws the resulting boxes in their finishes, so a picture shows what the editor app would draw.
- **Top-down** (`TopDown/`): rooms as their builders generate and furnish them, seen from above, with a grid of 1 m.

Page layout, colours, SVG and PNG are shared (`Drawing/`, `Scenes/`). Stairs and whole levels are not supported.

```bash
dotnet run --project LostInLimbo.LevelGen.Pictures -- list
dotnet run --project LostInLimbo.LevelGen.Pictures -- draw small-annex
dotnet run --project LostInLimbo.LevelGen.Pictures -- draw small-annex --out some/folder/annex --no-png
```

Pictures go to `LostInLimbo.LevelGen.Pictures/Out/` (gitignored) unless `--out` names a file; copy those worth keeping to the `img/` folder of their document. Give `--out` without an extension: the tool adds `.svg` and `.png` (`.boxes.txt` for `boxes`, `.lilmap` for `map`). The file name may contain only `a-z`, `0-9`, `_` and `-`; its folder may be anything. The PNG beside the SVG needs Chrome or Edge; without either, or with `--no-png`, only the SVG is written, and a PNG that an earlier run left beside it is deleted. `LIL_PICTURES_BROWSER` may hold the path of another Chromium-based browser.

**Map for the editor** (isometric only): `map <picture>` saves the picture's scenes as one realized map, `Out/<picture>.lilmap` unless `--out` names a file, to open in the editor. The scenes stand in a row along +X in the order of `Scenes()`, with 10 empty cells between them. Each scene has its own area. Scenes use custom finishes `debug.fin.custom.#rrggbb` in the picture's colours (walls `#c3cad3`; a slab's top: floors `#f0cf8e` with inside above, roofs `#a33b2b` with outside above; its bottom: ceilings `#f3eee2` with inside below, fundament `#3f8f7f` with outside below). The file has its own theme catalog, with a material in its colour for every finish, so the editor needs to know nothing about these keys.

**New isometric picture:** add a class to `Isometric/Images/` that implements `IScenePicture` and list it in `PictureCatalog`. `SmallAnnex` is a short example. `Scenes()` builds the scenes from `Faces` helpers with `Add`, `Remove`, `Cut` (with an asset from `SceneCatalog` when the debug theme's default won't do) and `Paint` (a color for one side of some faces); with `ShowsSeams` its boxes include seams and thresholds; `Layout()` gives rows of figures with captions and, as needed, marks, labels, close-ups or quarter turns. The renderer picks the scale and places everything. A picture that also shows the boxes of an older library version returns true from `ShowsBefore`.

**New top-down picture:** add a class to `TopDown/Images/` that implements `IPicture` and list it in `PictureCatalog`. `FurnishedRooms` is a short example. `FurnishedRoom.Plan` generates a room from a builder, a size and a seed; each room is a `TopDownFigure`. New kinds of furniture need a name and a colour in `RoomFurniture`; what isn't listed there isn't drawn.

**Shape from above:** a thing is a plain box unless its asset in `_assets.json` has the optional text `topDown`, for example `"rect -0.2 -0.35 0.2 -0.2; rect -0.18 -0.2 0.18 0.35 r0.03/0.18"`:

- Shapes are separated by `;`, and later ones cover earlier ones.
- `rect minX minY maxX maxY` is a rectangle. `r0.04` after it rounds all corners, `r0.03/0.18` the back ones and the front ones.
- `ellipse minX minY maxX maxY` is an ellipse that fills this rectangle.
- Numbers are meters in the asset's own frame, like `box`: the back is toward -Y, the front toward +Y. They must stay within the asset's box.
- The colour still comes from `RoomFurniture`.

**Before and after** (isometric only): the tool can be built against another version of the library, for example in a git worktree, to save its boxes:

```bash
dotnet run --project LostInLimbo.LevelGen.Pictures -p:LibraryDir=<absolute path of its LostInLimbo.LevelGen folder> -- boxes filler-direction-effects --out before
dotnet run --project LostInLimbo.LevelGen.Pictures -- draw filler-direction-effects --before before.boxes.txt
```

The other version must have the project `LostInLimbo.LevelGen.Support` (since 2026-12-26) and the field `ThmAsset.TopDown` (since 2026-12-27). For an older one, run the picture tool of that version.

Of the current pictures only `filler-direction-effects` shows an older version; the others refuse `--before`.

A version older than the tool first needs the line `<InternalsVisibleTo Include="LostInLimbo.LevelGen.Pictures" />` in its project file. The tool reads `LilPiece.HiddenSides`, so for versions before 0.0.41 use the tool as it was then (from the same git worktree).

### Profiling

Usually, we will profile SeedSweep runs. You will need `dotnet-trace`, `speedscope` and `dotnet-counters`:
```shell
dotnet tool install -g dotnet-trace
npm install -g speedscope
dotnet tool install -g dotnet-counters
```

#### CPU

Usage:
```shell
dotnet build LostInLimbo.LevelGen.SeedSweep -c Release
dotnet-trace collect --format Speedscope -o LostInLimbo.LevelGen.SeedSweep/TestResults/Profiling/sweep.nettrace -- dotnet LostInLimbo.LevelGen.SeedSweep/bin/Release/net8.0/LostInLimbo.LevelGen.SeedSweep.dll --runs 20000 --parallel 1 --warmup 0 --determinism-every 0
```
This will generate files `sweep.nettrace` and `sweep.speedscope.json`.

Viewing results (will open browser window):
```shell
speedscope LostInLimbo.LevelGen.SeedSweep/TestResults/sweep.speedscope.json
```
#### Memory

Routine before/after comparison: run a seed sweep with `--parallel 1` and compare its allocation table (or the `AllocatedKb` column of `runs.csv`).

Simple measurement:
```shell
dotnet-counters collect --format csv -o LostInLimbo.LevelGen.SeedSweep/TestResults/counters.csv -- dotnet LostInLimbo.LevelGen.SeedSweep/bin/Release/net8.0/LostInLimbo.LevelGen.SeedSweep.dll --runs 20000 --parallel 1 --warmup 0 --determinism-every 0
```
This will generate `counters.csv` file for analysis.

Advanced measurement:
```shell
dotnet-trace collect --profile gc-verbose -o LostInLimbo.LevelGen.SeedSweep/TestResults/alloc.nettrace -- dotnet LostInLimbo.LevelGen.SeedSweep/bin/Release/net8.0/LostInLimbo.LevelGen.SeedSweep.dll --runs 20000 --parallel 1 --warmup 0 --determinism-every 0
```
This will generate `alloc.nettrace` file. Needs PerfView to view results, but AI is more practical. You need to let AI download libraries to parse that binary file for analysis.

## Maintenance

After finishing every piece of work, dedicate some time and tokens for maintenance of technical debt.
Recommended prompts in this order:
- For code:
  - "Review codebase (without tests). Angle: DRY violations."
  - "Review codebase (without tests). Angle: correctness / bugs."
  - "Review codebase (without tests). Angle: public API surface."
- For tests:
  - "Review tests. Angle: DRY violations."
  - "Review tests. Angle: missing tests, lacking coverage."
  - "Review tests. Angle: test effectiveness."
- Other:
  - "Review docs. Angle: docs vs code drift."

Notes:
- Code and tests should be handled separately.
- It is recommended to make specific, focused prompts. "Review entire codebase." is too vague and for any non-trivial codebase results will be... insufficient.
