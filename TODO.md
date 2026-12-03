# Current

# Notes

- Why placeholder realizer has keys for doors and windows? Shouldn't it be perogative of builder?
- SeedSweep needs overhaul of reports. Divide reports into:
  - `report_main.md`: main report, containing general statistics:
    - Main stats at beginning
    - "Errors (by kind)"
    - "Warnings (count of runs)"
    - "Timing"
  - `report_map.md`: report about maps specifically. Obviously appears only if generation did not stop at graphs.
    - "Map (means)"
  - `report_graph.md`: report about graphs specifically
    - Everything else
  - Also, we will need new subreports in `report_map.md`:
    - "Per difficulty (means)" stats for map characteristics only, for now simplest stats, like size in all 3 dimensions, amount of areas, chunks and cells
    - "Shortfalls / suspicious (count of runs)" for map characteristics only, for now simplest cases
      - Very low count of areas is suspicious. This will of course match every map currently, as placeholder builder generates very low amount of areas.


- We need proper handling of too long step loop in generation loop.
- We need to handle feature-entity interactions, including collisions.
