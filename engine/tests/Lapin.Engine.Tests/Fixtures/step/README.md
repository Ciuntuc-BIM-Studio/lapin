# STEP fixtures

`shelf-assembly.step`: a small assembly of our own, an AP242 file SolidCraft 0.77.0 (github.com/tangency-labs/solidcraft, commit
`5b040d1d`, MIT OR Apache-2.0) exported on a local bench from our own script `lapin_shelf.json` (in `../lapin-solidcraft`'s test
fixtures, MIT): a root product holding two bodies (`Foot` and its mirror `Body1`), the component `Side` (one body, `Side panel`,
coloured, with a material) placed twice and `Board` (one body) placed three times, each placement a NEXT_ASSEMBLY_USAGE_OCCURRENCE
with an item-defined transformation; millimetres. Read by `ExtensionPartsTests` (contract 1.5, `StepProducts.Read`).

`sensor_enclosure.step` and `shallow_cuts_rollback.step`: AP214 files SolidCraft 0.77.0 (same commit, same local bench) exported
from its own example scripts `examples/acceptance/sensor_enclosure.json` and
`examples/regressions/shallow_cuts_after_earlier_pocket.json` (MIT OR Apache-2.0; here under MIT), copied from `../lapin-solidcraft`'s
test fixtures: a hollow case with its lid, and a block with pockets cut after an earlier one; millimetres. Many of their faces (37 of 94, 11 of 18) are written
with same_sense false. Read by `StepOrientationTests`, against the volumes of SolidCraft's own evaluation (its
`.eval.json` there): Case 25 402.09 mm³, Lid 19 629.68 mm³, the block 11 563.95 mm³. No code of SolidCraft's is here.
