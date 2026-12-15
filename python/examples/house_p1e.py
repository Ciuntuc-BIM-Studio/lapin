# %% [markdown] id="intro"
# # A P+1E house from a space layout
#
# A ground floor (P) and one floor (E) on two bays, drawn as a cut tree on the structure's axes
# (docs/plan-space-layout.md). The axes and the thicknesses are in the calculation below: change one,
# Run all, and the house follows, its elements keeping their GlobalIds.

# %% [calc] id="axes"
# # Axes and thicknesses
# bay_1 = 4.20 m
# bay_2 = 3.60 m
# depth_1 = 3.60 m
# depth_2 = 4.20 m
# t_shell = 0.38 m
# t_struct = 0.25 m
# t_part = 0.10 m
# t_slab = 0.20 m

# %% [layout] id="house"
# x: A=0, B=+bay_1, C=+bay_2
# y: 1=0, 2=+depth_1, 3=+depth_2
#
# living  = room Living 16 "Living room"
# kitchen = room Kitchen 13
# hall    = room Circulation 7.5 "Hall"
# wc      = room Bath 7 "Shower room"
# stair   = stair
# bed1    = room Bedroom 13 "Bedroom 1"
# bed2    = room Bedroom 8 "Bedroom 2"
# bath    = room Bath 7
# terrace = outdoor terrace
#
# P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
# P edge kitchen|living: open
#
# E: x@B [ y@2 [bed1, y@6.00 [bed2, terrace]], y@2.40,4.80 [bath, hall, stair] ]

# %% id="shell"
# The shell: each storey's silhouette, and what the floor above leaves uncovered (a terrace over the living room).
for s in shell(house):
    print(f"{s['storey']}: {s['area']:.2f} m² inside, {s['outdoorArea']:.2f} m² outdoor, {len(s['tees'])} T-junctions")
    for t in s["terraces"]:
        print(f"  uncovered below: {t['area']:.2f} m², outdoor spaces on it: {', '.join(t['outdoor']) or 'none'}")

# %% id="adjust"
# Adjust (not applied): the lines moved toward each room's target net area, who touches whom kept, walls on the axes and the
# 10 cm module. To take it, write proposal["text"] into the layout cell (its Adjust button does it) or build proposal["layout"].
proposal = adjust(house, {"types": {"shell": t_shell, "structural": t_struct, "partition": t_part}})
print(f"Adjust would move {len(proposal['moved'])} line(s):")
for s in proposal["spaces"]:
    if s["target"]:
        print(f"  {s['storey']} {s['name']}: {s['before']:.2f} → {s['after']:.2f} m² net (target {s['target']} m²)")
for u in proposal["unmet"]:
    print("  ✗", u["message"])

# %% id="build"
# Walls by role, floors with the stair's void, rooms in their walls, the terrace as an outdoor space; doors by rules.
rules = {
    "types": {"shell": t_shell, "structural": t_struct, "partition": t_part},
    "slab": t_slab,
    "openings": {
        "kitchen": [{"kind": "door", "toward": "wc"}, {"kind": "window", "facade": "W", "sill": 0.9}],
        "living": [{"kind": "door", "toward": "hall"}, {"kind": "window", "facade": "N", "sill": 0.9}],
        "P/hall": [{"kind": "door", "facade": "E"}],
        "bed1": [{"kind": "door", "toward": "hall"}, {"kind": "window", "facade": "S", "sill": 0.9}],
        "bed2": [{"kind": "door", "toward": "hall"}],
    },
}
built = build(house, rules)
for a in built["areas"]:
    target = f" (target {a['target']} m²)" if a["target"] else ""
    print(f"{a['storey']} {a['name']}: {a['net']} m² net{target}")
print(f"Rooms {built['roomArea']} m², outdoor {built['outdoorArea']} m²")
