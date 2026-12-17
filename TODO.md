# TODO

- Compare notch fillings for floor/ceiling with fillings for walls, especially around holes near edges. Are there cases when it differs depending on axis involved? Can some code be common? No code, report only.


## Order.

Design `UNDERTAKING_04` (in `Docs/Map/undertakings/<number>/`) first, then consult with me, we will iterate on design.

Then later `UNDERTAKING_05`. I expect discovered requirements within will impact, inform and refine `UNDERTAKING_04` further. This is why we design both undertakings before starting actual work on `UNDERTAKING_04`.
One wrinkle for 05: where graphs come in? And how to incorporate these? I would like to do it later in 06, but I suspect it may be way harder to modify existing design than to make design that takes graphs in account from the beginning.

## Undertaking 04: theme catalog.

Design `UNDERTAKING_04`: theme catalog. See previous undertakings for structure of undertaking file. Themes are very big thing and are critical to how game will look and feel. We need to design it well.

The generator engine has some concepts related to themes:
- **Asset**: 3D model and/or texture plus associated data. It has metadata (tags, materials, size in world etc) so builders know how to use it.
  - Tags are critical for proper use of asset. Example: matching tv in living room. Luxurious mansion will have very different tv than studio apartment. In some circumstances, certain tags can be ignored or treated differently by builders, usually because of high degeneration.
  - Some data about materials is needed because we want to have different looking object that uses same mesh. For example, wall can be just 1x1m flat square with wallpaper - and that wallpaper should be set. We will have one object per material in list indicating how to use it - it is up to editor/game to interpret that object and use correct material with correct parameters for given material slot.
  - It is allowed for the same asset to appear in multiple themes.
  - Examples of assets:
    - Various kinds of walls, floor and ceiling. Most of them will be simple flat square mesh with chosen texture (wallpaper), but there will be also some fancier ones.
    - Other geometry of map like windows and doors.
    - Furniture like chair or toilet seat. In fact, one of tags is simply `furniture`.
- **Theme**: Content within an area with a particular consistent look and feel, both visually and architecturally. Examples of possible themes:
  - `home`: Familiar place, yet abandoned for some reason. You can feel there is something *wrong* here, and toilet annex in place of kitchen annex is only start of degeneracy to come.
  - `hospital`: Place that fights death becomes one. How ironic.
  - `school`: You will learn more about madness than you ever wanted to know.
  - `mall`: Endless capitalism morphs into endless horror. Buy blood, pay with your very own soul. Two or more storeys between large halls is pretty common here, giving this theme a lot of space and verticality.
  - `castle`: Classic horror environment. Oozes sinister heaviness, sturdiness and stone. Mixes large spaces like dinner halls or throne rooms with cramped corridors of prison cells.
  - `factory`: Most OSHA non-compliant factory ever. Contains environmental hazards like catwalks over abyss, grinding gears etc.
  - `resort`: You will have most *interesting* holiday of your life.
- **Subtheme**: Different versions of the same theme. Examples:
  - `home` can be studio apartment, flat in a block housing estate or entire mansion.
  - `mall` can function as single supermarket, entire gallery or IKEA-like space.
  - `resort` can be holiday resort, guesthouse or recreation center.
- **Zone**: You can think of zones as biomes of the same theme. Example:
  - `home` can have differently decorated rooms like Bathroom, Living Room, etc. plus corridors that connects them.
  - `mall` has all these different shops and halls between them.
- **Style**: Chosen theme-related settings that can be set in generation configuration.

Theme data must be (de)serializable to/from JSON - one file per theme. Additionally, separate file for all assets. Generator, editor and game will read from these json files - generator and its builders will know what assets they can use in particular theme. Namespace/directory is `Data.Theme`. Prefix is `Thm`.

- `ThmAssets`: Data about all known assets.
  - `ThmAsset` (list or dictionary so we can cheaply get asset by its name): Data about single asset.
- `ThmTheme`: Single theme.
We need to design rest of needed structures and their fields.

We also need to work out how to deal with multiple themes on single map: handling borders between cells with different themes and what are rules for that, preferably without exponential increase in combinations.

## Undertaking 05: builders/sub-builders with home theme.

We will design only one (for now) theme: `home` theme and list of builders and sub-builders it will need.

Themes are realized by builders, though it is not as simple as one builder per theme.
Good example are bathrooms and its content (toilet seat, shower, washing machine, sink etc). Bathroom has its own small sub-builder that builds bathroom according to area tags, theme and available size. After all, home bathroom is different to toilets in office/school. Showers are related yet distinct thing (think home shower vs shower for pool or prison). Bigger homes can have separate bathroom (shower/bathtub/sink and associated stuff like shelves) and separate small toilet room with only toilet seat. Small studio apartment will have minimal bathroom (or even shared bathroom with other units), compared to decadent bathroom in mansion. A lot of possibilities.

Home theme encompasses all things related to concept of **home**. It's areas of concern:

- At highest level of detail: designing entire residental buildings (decisions like size in cells based on configuration data). Examples:
  - Entire mansion
  - Apartment block
  - Single-family house
- At middle level: designing single storey of such building.
  - Examples for apartment block:
    - Basement with cellars and supporting infrastructure like boiler room
    - Ground storey: needs entrance plus standard content below
    - Higher storeys: public corridors, elevator shafts (if elevator is present in first place), stairs and flats themselves.
    - Roof
  - Examples for mansion:
    - Basement, including supporting infrastructure
    - Whatever other major features such mansion has
  - Examples for single-family house:
    - Basement, including supporting infrastructure
    - One or two storeys
    - Garage
    - Attic space
- At low level: designing single home or flat. Examples:
  - Home
  - Flat
  - Public corridor or hall between flats.
- At lowest level: designing single room or corridor or other structure. Examples:
  - Living room, bathroom, bedroom, kitchen
  - Corridor, attic, cellar
  - Balcony (special case: extrudes outside)

We need full list of what is needed for generation of realistic residential building that you could imagine actually living inside. Same with assets.

Note: generator/config may demand starting from certain level of detail, for example making flat (without creating building or entire storey) or even just a single room. It must work correctly on its own, standalone. This also will make tests and debug easier.

We likely will start working from bottom up: first builders for specific rooms. Then builder for flat (will decide where rooms, passages (usually doors), corridors etc will go). Then builder for storey. Etc.

Everything related to builders is in `Internal.Generator.Map.Builders` and its subdirectories.

Plan must have phases, like other undertakings.
