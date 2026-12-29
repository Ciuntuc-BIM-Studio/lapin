# STEP fixtures

`shelf-assembly.step`: a small assembly of our own, an AP242 file SolidCraft 0.77.0 (github.com/tangency-labs/solidcraft, commit
`5b040d1d`, MIT OR Apache-2.0) exported on a local bench from our own script `lapin_shelf.json` (in `../lapin-solidcraft`'s test
fixtures, MIT): a root product holding two bodies (`Foot` and its mirror `Body1`), the component `Side` (one body, `Side panel`,
coloured, with a material) placed twice and `Board` (one body) placed three times, each placement a NEXT_ASSEMBLY_USAGE_OCCURRENCE
with an item-defined transformation; millimetres. Read by `ExtensionPartsTests` (contract 1.5, `StepProducts.Read`).
