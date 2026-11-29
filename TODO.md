# Current

# Later
- Upgrade validators (graph and map) to report multiple errors and warnings in one response instead of stopping at the first failure. Likely means changing `LilResult` (currently `Success` + one `FailureReason`) to carry a list of issues with severity, and `GenerationStatus.FailureReason` with it. Warnings must not fail validation. First use: map validator flagging leaves with no owned cells (`UNDERTAKING_01.md`).

# Do it some eon
- Layered graphs? We want to avoid crossing relationships. We could make nodes/edges in layers. Edges could connect nodes between layers and/or nodes could be multilayered. For consideration.
