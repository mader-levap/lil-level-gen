# Lost in Limbo level generation

## Project overview

`LostInLimbo.LevelGen` is an engine-neutral C# class library for procedural generation of levels and chunks for the game *Lost in Limbo*.

Its primary consumers are:

- A standalone C# level editor (uses Stride engine).
- The future Godot or Unity game.
- Potentially other engines through a native or data-export bridge.

The library generates **data only**. It does not create game-engine objects, meshes, scenes, or UI.

Note about versioning: we are early in development, so breaking changes in data (props, config, LilWorld serialization etc)
do not matter - nothing was released yet and won't be released for long time. Version stays same for now.

## Non-negotiable architecture rules

- Keep this project **engine-neutral**.
- Do **not** add references to Godot, Unity, Stride, WPF, WinForms, Avalonia, or any game-engine SDK.
- Do not use `Godot.*`, `UnityEngine.*`, `Stride.*`, `System.Windows.*`, or similar engine/UI namespaces.
- Do not create `GameObject`, `Node3D`, `Mesh`, `Transform`, `Entity`, or other engine-specific objects.
- Do not perform file I/O, console output, logging, HTTP requests, or UI work inside generation algorithms.
- Generation methods must be **deterministic** for the same inputs and random seed.
- Accept randomness through an injectable seed or random-number-generator abstraction; do not use unseeded `Random` inside generation logic.
- Return **plain C# data types** such as records, classes, enums, arrays, and collections.
- Keep public APIs small, explicit, and stable.
- Prefer composition and pure functions over global state and hidden side effects.
- Do not introduce NuGet dependencies unless they are essential, portable, and compatible with `netstandard2.1`. Even then, ask for user permission first.

## Target framework

This library targets `netstandard2.1` so it can be consumed by modern .NET applications and Unity.

Do not change the target framework without explicit user approval.

```xml
<TargetFramework>netstandard2.1</TargetFramework>
```

You may use modern C# language syntax where the compiler supports it, but do not use APIs unavailable in .NET Standard 2.1.

## Repository layout

```text
lil-level-gen/
 ├─ LostInLimbo.slnx                - Solution for level generator and its tests.
 ├─ AGENTS.md                       - This file.
 ├─ README.md                       - Project notes.
 ├─ TODO.md                         - Current tasks.
 ├─ Catalog/                        - Real theme catalogs, one folder each (JSON, edited by hand).
 │   └─ Home/                       - Home: _assets.json with its parts _assets-*.json, _degeneration.json, home.json.
 ├─ LostInLimbo.LevelGen/
 │   ├─ Api/                        - Contains public API.
 │   ├─ Data/                       - Contains public data contracts.
 │   ├─ Docs/                       - Additional documentation (GENERATOR.md, OBSTACLES.md).
 │   │   ├─ Maintenance/            - Maintenance notes: regular tasks and open issues.
 │   │   └─ Map/                    - Map generation docs.
 │   │       ├─ main/               - Overview and design notes (MAP*.md).
 │   │       ├─ undertakings/NN/    - One undertaking: UNDERTAKING_NN.md and its resources (img/, pages/).
 │   │       └─ optimizations/NN/   - One optimization pass: OPTIMIZATIONS_NN.md.
 │   └─ Internal/                   - Contains internal code.
 ├─ LostInLimbo.LevelGen.SeedSweep/ - Mass-generation harness (console app, net8.0).
 │   ├─ Program.cs                  - Entry point only.
 │   ├─ Cli/                        - Command-line parsing.
 │   ├─ Data/                       - Options, run specs, run records.
 │   ├─ Export/                     - Markdown/CSV output and result folders.
 │   ├─ Runner/                     - Generation and graph analysis.
 │   └─ TestResults/                - Sweep output, gitignored.
 ├─ LostInLimbo.LevelGen.Support/   - What tests and tools need but the library shouldn't contain (net8.0, not packed).
 │   ├─ Catalogs/                   - Loader of catalog folders, access to Catalog/Home.
 │   └─ DebugCatalog/               - Debug theme catalog, built in code.
 ├─ LostInLimbo.LevelGen.Pictures/  - Picture tool (console app, net8.0).
 │   ├─ Program.cs                  - Entry point only.
 │   ├─ Cli/                        - Command-line parsing.
 │   ├─ Images/                     - What a picture is, and the list of all.
 │   ├─ Drawing/                    - Shared: sheet layout, box painter, colors, SVG, PNG.
 │   ├─ Scenes/                     - Shared: the boxes to draw and their finishes.
 │   ├─ Isometric/                  - Small hand-made scenes, seen at an angle. Images/: one class per picture.
 │   ├─ TopDown/                    - Rooms as their builders make them, seen from above. Images/: one class per picture.
 │   └─ Out/                        - Drawn pictures, gitignored.
 └─ LostInLimbo.LevelGen.Tests/     - Tests for LevelGen, SeedSweep and Pictures.
```

- `Catalog/` is the source of truth of the real theme data. The library never reads it; tests and tools load it through `LostInLimbo.LevelGen.Support`. The editor app works on a copy that is refreshed by hand.
- `LostInLimbo.LevelGen` contains all generator code.
- `LostInLimbo.LevelGen.Tests` contains unit and integration tests, including tests of the seed sweep harness (`SeedSweep/`) and the picture tool (`Pictures/`).
- `LostInLimbo.LevelGen.SeedSweep` generates many levels through the public API and reports errors and suspicious results. It may do file and console I/O (it is not generator code) and must use only the public library API.
- `LostInLimbo.LevelGen.Support` holds what tests and tools need but what doesn't belong in the library, such as the debug theme catalog and the loader of catalog files. It may use internal types and do file I/O. The library must never reference it.
- `LostInLimbo.LevelGen.Pictures` draws small scenes and furnished rooms as SVG from the library's own boxes and colours. Use it whenever walls, floors, openings, fillers or rooms are to be visualized. Its shared code knows neither `Isometric` nor `TopDown`, and these two don't know each other. It may do file and console I/O and use internal types.
- Editor, Godot, Unity, and other engine-specific code must not be added to this library project.

## Basic commands

Build and test entire solution:

```bash
dotnet build LostInLimbo.slnx
dotnet test LostInLimbo.slnx
```

Build only the library:

```bash
dotnet build LostInLimbo.LevelGen/LostInLimbo.LevelGen.csproj
```

Run only tests:

```bash
dotnet test LostInLimbo.LevelGen.Tests/LostInLimbo.LevelGen.Tests.csproj
```

Seed sweep: mass generation with error and suspicious-result report. It is not part of `dotnet test`; run it after generator changes that may shift graph statistics. See README.md for the options.

```bash
dotnet run --project LostInLimbo.LevelGen.SeedSweep -c Release
dotnet run --project LostInLimbo.LevelGen.SeedSweep -c Release -- dump <index>
```

Pictures: draw a scene as SVG and PNG into `LostInLimbo.LevelGen.Pictures/Out/`. See README.md for adding one.

```bash
dotnet run --project LostInLimbo.LevelGen.Pictures -- list
dotnet run --project LostInLimbo.LevelGen.Pictures -- draw <picture>
```

Pack library (only when explicitly asked):

```bash
dotnet pack LostInLimbo.LevelGen/LostInLimbo.LevelGen.csproj -c Release -o artifacts/packages
```

Before considering work complete:

- Run `dotnet build LostInLimbo.slnx`.
- Run `dotnet test LostInLimbo.slnx`.
- Fix all warnings introduced by the change when practical.
- Add or update tests for new behavior, bug fixes, and edge cases.

## Code style

### General coding rules

- Use C# file-scoped namespaces.
- Write null-aware code and do not silence nullable warnings with `null!` without a documented reason. Exception: filling class fields that are initialized later (not in constructor).
- Use `sealed` for classes not intended to be inherited.
- Prefer `record` for immutable data-transfer types.
- Prefer `IReadOnlyList<T>`/arrays in APIs.
- Avoid public mutable collections where practical.
- Observe standard C# conventions about naming of variables, classes etc.
- Use explicit, descriptive names: `GenerateChunk`, `ChunkData`, `RoomTemplate`, `CorridorSegment`, `SpawnPoint`.
- Avoid abbreviations except widely understood ones such as `Id`, `X`, `Y`, and `Z`.
- Avoid magic numbers; use named constants, options objects, configuration records or inspector properties.
- Do not use `async void`.
- Do not use `DateTime.Now`, machine-specific paths or environment-dependent behavior in generation logic.
- Validate inputs; do not swallow exceptions; return empty collections rather than `null`.
- Use `#region <very short description>` for longer code files where multiple logically distinct functionalities lives.

### Specific coding rules

- Use `CancellationToken` for potentially expensive or cancellable operations.
- Keep methods small and focused; extract helper methods when a generation pass becomes complex.
- Declare enums stored in map data `: byte` (keeps grid structs small; binary format stores enums as one byte). Other enums may be wider (e.g. `EnIssueCode`).

### Error handling

- Validate public inputs and throw specific exceptions such as `ArgumentException`, `ArgumentOutOfRangeException`, or `InvalidOperationException`.
- Include useful exception messages and parameter names.
- Do not swallow exceptions.
- Do not return `null` collections; return empty collections where appropriate.
- Do not use exceptions for normal control flow during generation.

### Documentation

- Code should be well-commented, but comments cannot be too long either.
- Add XML documentation comments to all types and members, except for overridden/interface methods (in this case use `<inheritdoc/>`).
- Explain non-obvious generation rules, constraints, and coordinate-system assumptions.
- Document units, coordinate origins, and whether coordinates are inclusive or exclusive.

## Testing

Use xUnit.

### General testing rules

- If a bug is known, create a test first, run it to make sure the test catches the bug, then fix the bug.
- If possible and practical, create a test first for new behavior, run it (should fail), then implement behavior.
- As alternative, use mutation checks to ensure tests work.
- Comment tests. Use the Arrange/Act/Assert convention, for example `// Assert: Value is correct.`
- For test files with many tests, group them logically into test suites.
- All assertions must have messages, if possible and practical.
- No regression tests for full pipeline (these would fail every time some new feature change resulting graph). Make graph by hand instead.

Prefer focused tests. Example names:

- `GenerateChunk_WithSameSeed_ProducesIdenticalData`
- `GenerateChunk_WithInvalidDimensions_ThrowsArgumentException`
- `GenerateChunk_WhenCancelled_ThrowsOperationCanceledException`

### Generator testing rules

For every meaningful generator feature, add tests that verify:

- Deterministic output for the same seed and inputs.
- Correct area dimensions and cell bounds.
- Required areas are connected or reachable, where applicable.
- No overlapping or invalid geometry.
- Spawn points and important objects are placed within valid cells.
- Boundary areas and edge cases do not throw or produce invalid data.
- Cancellation is respected for expensive operations.
- Tests should not rely on any particular seed. Exception: deliberate value pinning.

### Map rules

- Do not rely on what is possible in builders. Always check/test for general cases and hand-made maps.

## Other

- **Never commit or push.** The user reviews and commits manually.
- Do not pack NuGet package unless explicitly asked.

## Generation design

Right now do not worry about versioning, backward compatibility or changes in generation result. These do not matter until Early Access.

### General generation rules


### World

- All dimensions (X, Y and Z) are used.
- Important: **Z is up/down** (Blender/UE convention). Consumers that use Y as up/down need to take it into account.
- Use `LilPoint` for grid/cell coordinates. Use `System.Numerics.Vector3` for world-space positions or dimensions in meters.

### Randomness and determinism

- Derive per-chunk random generators deterministically from the world seed and chunk coordinates.
- Never rely on iteration order of `Dictionary<TKey, TValue>` or `HashSet<T>` when it can affect generated output.
- Sort collections explicitly before using their order in generation.
- Document whether a method is deterministic.
- Tests must be able to reproduce a generated level from a known seed.

## When uncertain

If a requested change would require:

- An engine dependency,
- A new NuGet package,
- A target-framework change,
- A breaking public-API change,
- File/system access inside the generator,
- Or nondeterministic behavior,

stop and ask before implementing it.
