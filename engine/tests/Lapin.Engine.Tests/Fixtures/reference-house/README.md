# Reference RC house

A small Spanish reinforced-concrete house as IFC4, the end-to-end fixture of `ReferenceHouseTests` (issues #120 and #121).
Both files come from `reference-house-lapin.zip`, attached to issue #121, and are released under
[CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) (public domain).

- `reference-house.ifc`: the model. Physical model only: no structural analysis view, no rebar. Units in metres.
- `generate.py`: the script that wrote it. `python generate.py reference-house.ifc` writes the same model again with new
  GlobalIds (needs IfcOpenShell 0.9.0 and numpy; neither is needed to run the tests).

The house is 12 × 10 m. Its basement has 20 cm concrete walls on strip footings and one central column on a pad footing.
The two floors above have columns on a 3 × 3 grid. Two bearing walls frame the stair, and each level has its own slab
system:

| Level | Floor |
| --- | --- |
| ±0.00 | one-way slab: precast prestressed joists (HP-45) and hollow blocks, 25 + 5 cm |
| +3.00 | two-way waffle slab with in-situ ribs, 25 + 5 cm |
| +6.00 | flat slab, 25 cm |

The concrete is `HA-25/B/20/IIa`, except the joists and the slab on grade in the basement (`HM-20`, not load-bearing).
