"""Reference RC house for EC2 / Código Estructural (Anejo 19) checks.

A small Spanish-style house: basement with 20 cm load-bearing RC walls on strip
footings, a 20x20 column grid above, 20 cm wide beams, a stair opening framed by two 20 cm
bearing walls (basement to roof) on joist lines and a trimmer beam, and one slab system per level:

  +0.00  ground floor  one-way slab, precast prestressed joists and concrete blocks 25+5
  +3.00  first floor   two-way waffle slab, in-situ reinforced ribs (reticular) 25+5, ribs along y on the joist lines
  +6.00  roof          flat slab (losa maciza sobre pilares) 25 cm

Only the physical model is written (no IFC Structural Analysis View, no rebar):
that is the input the checker must cope with.

Units: metres. Coordinates: x 0..12 m (east), y 0..10 m (north), z up.

Usage:  python generate.py [output.ifc]
"""
from __future__ import annotations

import sys
from dataclasses import dataclass

import numpy as np
import ifcopenshell
import ifcopenshell.api as api
import ifcopenshell.api.aggregate
import ifcopenshell.api.context
import ifcopenshell.api.feature
import ifcopenshell.api.geometry
import ifcopenshell.api.material
import ifcopenshell.api.pset
import ifcopenshell.api.root
import ifcopenshell.api.spatial
import ifcopenshell.api.type
import ifcopenshell.api.unit
import ifcopenshell.guid


@dataclass(frozen=True)
class Params:
    lx: float = 12.0            # footprint, x
    ly: float = 10.0            # footprint, y
    wall_t: float = 0.20        # basement walls
    col: float = 0.20           # square columns
    grid_x: tuple = (0.10, 6.0, 11.90)   # column centres (perimeter columns on the wall centreline, flush with the facade)
    grid_y: tuple = (0.10, 5.0, 9.90)
    # levels: top of structure
    footing_top: float = -3.10
    ground: float = 0.0
    first: float = 3.0
    roof: float = 6.0
    # foundations
    strip_w: float = 0.60
    strip_h: float = 0.40
    pad: float = 1.40
    pad_h: float = 0.50
    solera: float = 0.15        # basement slab on grade (not structural)
    # one-way joist slab (forjado unidireccional)
    ow_depth: float = 0.30      # 25 + 5
    ow_topping: float = 0.05
    ow_spacing: float = 0.70    # intereje
    ow_rib: float = 0.12        # joist width
    flat_beam_w: float = 0.20   # beam under the joists' mid support (y = 5)
    ow_edge_beam: float = 0.20  # zuncho perimetral
    # two-way waffle slab (reticular)
    tw_depth: float = 0.30
    tw_topping: float = 0.05
    tw_spacing: float = 0.80
    tw_rib: float = 0.12
    tw_edge_beam: float = 0.20  # zuncho perimetral
    tw_head: float = 2.00       # macizado (solid head) around the interior column, side
    tw_head_edge: float = 1.00  # macizado reach from edge/corner columns
    # precast prestressed joist (vigueta pretensada), bottom of each one-way rib; in-situ concrete fills the rib above it
    pj_height: float = 0.13
    pj_concrete: str = "Vigueta pretensada HP-45 / Y1860C"
    pj_fck: float = 45e6
    # stair core, outer faces (x0, y0, x1, y1): two 20 cm bearing walls along y, centred on joist lines x = 7.05 and 9.85,
    # a trimmer beam (brochal) on the south side inside each floor, the facade edge beam on the north side
    core: tuple = (6.95, 5.9, 9.95, 10.0)
    # flat slab
    fs_depth: float = 0.25
    concrete: str = "HA-25/B/20/IIa"
    fck: float = 25e6           # Pa


P = Params()


# ---------------------------------------------------------------- helpers
def placement_matrix(origin, x_axis=(1, 0, 0), z_axis=(0, 0, 1)):
    x = np.array(x_axis, float); x /= np.linalg.norm(x)
    z = np.array(z_axis, float); z /= np.linalg.norm(z)
    y = np.cross(z, x)
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = x, y, z, origin
    return m


def free_segments(a, b, cuts, min_len=0.02):
    """The parts of [a, b] outside the cut intervals."""
    segs, cur = [], a
    for c0, c1 in sorted(cuts):
        if c1 <= cur or c0 >= b:
            continue
        if c0 > cur:
            segs.append((cur, c0))
        cur = max(cur, c1)
    if cur < b:
        segs.append((cur, b))
    return [s for s in segs if s[1] - s[0] > min_len]


def free_rects(x0, y0, x1, y1, obstacles, min_len=0.02):
    """Rectangle (x0, y0, x1, y1) minus axis-aligned obstacle rectangles, as rectangles (split along x first)."""
    xs = sorted({x0, x1} | {v for o in obstacles for v in (o[0], o[2]) if x0 < v < x1})
    out = []
    for a, b in zip(xs, xs[1:]):
        if b - a <= min_len:
            continue
        m = (a + b) / 2
        cuts = [(o[1], o[3]) for o in obstacles if o[0] < m < o[2]]
        out += [(a, c, b, d) for c, d in free_segments(y0, y1, cuts, min_len)]
    return out


def segments_along(fixed, lo, hi, half, obstacles, axis):
    """A rib of half-width `half` on the line x = fixed (axis 'y') or y = fixed (axis 'x'), from lo to hi, cut by obstacles."""
    eps = 1e-6   # a rib only touching an obstacle's side is not cut by it
    if axis == "y":
        cuts = [(o[1], o[3]) for o in obstacles if o[0] - half + eps < fixed < o[2] + half - eps]
    else:
        cuts = [(o[0], o[2]) for o in obstacles if o[1] - half + eps < fixed < o[3] + half - eps]
    return free_segments(lo, hi, cuts)


class House:
    def __init__(self, p: Params):
        self.p = p
        f = self.f = ifcopenshell.file(schema="IFC4")
        self.project = api.root.create_entity(f, ifc_class="IfcProject", name="Reference RC house (EC2 Spain)")
        api.unit.assign_unit(f, units=[
            api.unit.add_si_unit(f, unit_type="LENGTHUNIT"),
            api.unit.add_si_unit(f, unit_type="AREAUNIT"),
            api.unit.add_si_unit(f, unit_type="VOLUMEUNIT"),
        ])
        model = api.context.add_context(f, context_type="Model")
        self.body = api.context.add_context(f, context_type="Model", context_identifier="Body", target_view="MODEL_VIEW", parent=model)
        self.axis = api.context.add_context(f, context_type="Model", context_identifier="Axis", target_view="GRAPH_VIEW", parent=model)

        self.site = api.root.create_entity(f, ifc_class="IfcSite", name="Site")
        self.building = api.root.create_entity(f, ifc_class="IfcBuilding", name="Reference house")
        api.aggregate.assign_object(f, products=[self.site], relating_object=self.project)
        api.aggregate.assign_object(f, products=[self.building], relating_object=self.site)
        for o in (self.site, self.building):
            api.geometry.edit_object_placement(f, product=o)

        # materials
        self.mat_c = api.material.add_material(f, name=p.concrete, category="concrete")
        self.pset(self.mat_c, "Pset_MaterialConcrete", {"CompressiveStrength": p.fck})
        self.pset(self.mat_c, "Pset_MaterialCommon", {"MassDensity": 2500.0})
        self.mat_block = api.material.add_material(f, name="Bovedilla de hormigón", category="block")
        self.pset(self.mat_block, "Pset_MaterialCommon", {"MassDensity": 800.0})  # apparent density of the block envelope: ~1.6 kN/m2 of floor at 0.70 m
        self.mat_pj = api.material.add_material(f, name=p.pj_concrete, category="concrete")
        self.pset(self.mat_pj, "Pset_MaterialConcrete", {"CompressiveStrength": p.pj_fck})
        self.pset(self.mat_pj, "Pset_MaterialCommon", {"MassDensity": 2500.0})
        self.mat_screed = api.material.add_material(f, name="HM-20 solera", category="concrete")
        self.pset(self.mat_screed, "Pset_MaterialCommon", {"MassDensity": 2300.0})
        self.layer_sets: dict = {}

        self.storeys = {}
        for name, z in (("Cimentación", p.footing_top - max(p.strip_h, p.pad_h)), ("Sótano", p.footing_top),
                        ("Planta baja", p.ground), ("Planta primera", p.first), ("Cubierta", p.roof)):
            s = api.root.create_entity(f, ifc_class="IfcBuildingStorey", name=name)
            s.Elevation = z
            api.aggregate.assign_object(f, products=[s], relating_object=self.building)
            api.geometry.edit_object_placement(f, product=s, matrix=placement_matrix((0, 0, z)))
            self.storeys[name] = s

    # -- generic
    def pset(self, obj, name, props):
        ps = api.pset.add_pset(self.f, product=obj, name=name)
        api.pset.edit_pset(self.f, pset=ps, properties=props)

    def element(self, cls, name, storey, predefined=None):
        e = api.root.create_entity(self.f, ifc_class=cls, name=name, predefined_type=predefined)
        api.spatial.assign_container(self.f, products=[e], relating_structure=self.storeys[storey])
        return e

    def layer_set(self, thickness, material):
        key = (round(thickness, 4), material.Name)
        if key not in self.layer_sets:
            ls = api.material.add_material_set(self.f, name=f"{material.Name} {thickness*100:.0f} cm", set_type="IfcMaterialLayerSet")
            layer = api.material.add_layer(self.f, layer_set=ls, material=material)
            layer.LayerThickness = thickness
            self.layer_sets[key] = ls
        return self.layer_sets[key]

    def box(self, cls, name, storey, x0, y0, z0, dx, dy, dz, material, predefined=None, load_bearing=None, slab_like=True):
        """A prism given by its footprint corner and size. Slab-like: placement at the bottom, extruded up."""
        e = self.element(cls, name, storey, predefined)
        rep = api.geometry.add_slab_representation(self.f, context=self.body, depth=dz,
                                                   polyline=[(0, 0), (dx, 0), (dx, dy), (0, dy)])
        api.geometry.assign_representation(self.f, product=e, representation=rep)
        api.geometry.edit_object_placement(self.f, product=e, matrix=placement_matrix((x0, y0, z0)))
        if slab_like and cls in ("IfcSlab", "IfcFooting"):
            api.material.assign_material(self.f, products=[e], type="IfcMaterialLayerSetUsage", material=self.layer_set(dz, material))
        else:
            api.material.assign_material(self.f, products=[e], type="IfcMaterial", material=material)
        if load_bearing is not None:
            common = {"IfcSlab": "Pset_SlabCommon", "IfcFooting": "Pset_FootingCommon", "IfcBuildingElementPart": None}.get(cls)
            if common:
                self.pset(e, common, {"LoadBearing": load_bearing})
        return e

    def wall(self, name, storey, start, end, z0, height, external=True):
        p = self.p
        e = self.element("IfcWall", name, storey, "SOLIDWALL")
        s, t = np.array(start, float), np.array(end, float)
        length = float(np.linalg.norm(t - s))
        api.geometry.assign_representation(self.f, product=e, representation=api.geometry.add_axis_representation(
            self.f, context=self.axis, axis=[(0.0, 0.0), (length, 0.0)]))
        api.geometry.assign_representation(self.f, product=e, representation=api.geometry.add_wall_representation(
            self.f, context=self.body, length=length, height=height, thickness=p.wall_t, offset=-p.wall_t / 2))
        d = (t - s) / length
        api.geometry.edit_object_placement(self.f, product=e, matrix=placement_matrix((s[0], s[1], z0), x_axis=(d[0], d[1], 0)))
        usage = api.material.assign_material(self.f, products=[e], type="IfcMaterialLayerSetUsage", material=self.layer_set(p.wall_t, self.mat_c))
        self.fix_wall_usage(e)
        self.pset(e, "Pset_WallCommon", {"LoadBearing": True, "IsExternal": external})
        return e

    def fix_wall_usage(self, e):
        for rel in e.HasAssociations:
            m = rel.RelatingMaterial
            if m.is_a("IfcMaterialLayerSetUsage"):
                m.LayerSetDirection, m.DirectionSense, m.OffsetFromReferenceLine = "AXIS2", "POSITIVE", -self.p.wall_t / 2

    def bar(self, cls, name, storey, start, end, width, depth, predefined, cardinal):
        """Columns and beams: a rectangular profile extruded along the member's axis (local Z)."""
        e = self.element(cls, name, storey, predefined)
        prof = self.f.create_entity("IfcRectangleProfileDef", ProfileType="AREA", ProfileName=f"{width*100:.0f}x{depth*100:.0f}", XDim=width, YDim=depth)
        s, t = np.array(start, float), np.array(end, float)
        length = float(np.linalg.norm(t - s))
        rep = api.geometry.add_profile_representation(self.f, context=self.body, profile=prof, depth=length, cardinal_point=cardinal)
        api.geometry.assign_representation(self.f, product=e, representation=rep)
        d = (t - s) / length
        if abs(d[2]) > 0.99:      # vertical: local x = global x
            m = placement_matrix(s, x_axis=(1, 0, 0), z_axis=d)
        else:                     # horizontal: local y up, local x horizontal across the member
            m = placement_matrix(s, x_axis=np.cross((0, 0, 1), d), z_axis=d)
        api.geometry.edit_object_placement(self.f, product=e, matrix=m)
        ps = api.material.add_material_set(self.f, name=prof.ProfileName, set_type="IfcMaterialProfileSet")
        api.material.add_profile(self.f, profile_set=ps, material=self.mat_c, profile=prof)
        api.material.assign_material(self.f, products=[e], type="IfcMaterialProfileSetUsage", material=ps)
        self.pset(e, "Pset_ColumnCommon" if cls == "IfcColumn" else "Pset_BeamCommon", {"LoadBearing": True})
        return e

    def opening(self, host, x0, y0, z0, dx, dy, dz):
        o = api.root.create_entity(self.f, ifc_class="IfcOpeningElement", name=f"Hueco {host.Name}")
        rep = api.geometry.add_slab_representation(self.f, context=self.body, depth=dz, polyline=[(0, 0), (dx, 0), (dx, dy), (0, dy)])
        api.geometry.assign_representation(self.f, product=o, representation=rep)
        api.geometry.edit_object_placement(self.f, product=o, matrix=placement_matrix((x0, y0, z0)))
        api.feature.add_feature(self.f, feature=o, element=host)
        return o

    def group(self, name, members, props):
        g = api.root.create_entity(self.f, ifc_class="IfcGroup", name=name)
        self.f.create_entity("IfcRelAssignsToGroup", GlobalId=ifcopenshell.guid.new(), RelatedObjects=members, RelatingGroup=g)
        self.pset(g, "ES_SlabSystem", props)
        return g

    def space(self, name, long_name, storey, outline, z0, h):
        """A room: its outline (counter-clockwise plan points) extruded from z0 by h."""
        s = api.root.create_entity(self.f, ifc_class="IfcSpace", name=name)
        s.LongName = long_name
        api.aggregate.assign_object(self.f, products=[s], relating_object=self.storeys[storey])
        x0, y0 = outline[0]
        rep = api.geometry.add_slab_representation(self.f, context=self.body, depth=h, polyline=[(x - x0, y - y0) for x, y in outline])
        api.geometry.assign_representation(self.f, product=s, representation=rep)
        api.geometry.edit_object_placement(self.f, product=s, matrix=placement_matrix((x0, y0, z0)))
        self.pset(s, "Pset_SpaceOccupancyRequirements", {"OccupancyType": "Residential"})
        return s

    # ---------------------------------------------------------------- the house
    def build(self):
        p = self.p
        t, c = p.wall_t, p.col
        hc = t / 2
        cx, cy = p.grid_x[1], p.grid_y[1]

        # stair core: walls on their centrelines, the clear shaft inside them
        k0x, k0y, k1x, k1y = p.core
        shaft = (k0x + t, k0y + t, k1x - t, k1y - t)
        core_rect = (k0x, k0y, k1x, k1y)

        # foundations: perimeter strips, strips under the core walls, a pad under the interior column
        ft = p.footing_top
        sw = p.strip_w
        for name, x0, y0, dx, dy in (
            ("Zapata corrida S", -(sw / 2 - hc), hc - sw / 2, p.lx + sw - t, sw),
            ("Zapata corrida N", -(sw / 2 - hc), p.ly - hc - sw / 2, p.lx + sw - t, sw),
            ("Zapata corrida O", hc - sw / 2, hc + sw / 2, sw, p.ly - t - sw),
            ("Zapata corrida E", p.lx - hc - sw / 2, hc + sw / 2, sw, p.ly - t - sw),
            ("Zapata corrida escalera O", k0x + hc - sw / 2, k0y - (sw - t) / 2, sw, (p.ly - hc - sw / 2) - (k0y - (sw - t) / 2)),
            ("Zapata corrida escalera E", k1x - hc - sw / 2, k0y - (sw - t) / 2, sw, (p.ly - hc - sw / 2) - (k0y - (sw - t) / 2)),
        ):
            self.box("IfcFooting", name, "Cimentación", x0, y0, ft - p.strip_h, dx, dy, p.strip_h, self.mat_c, "STRIP_FOOTING", True)
        self.box("IfcFooting", "Zapata aislada P5", "Cimentación", cx - p.pad / 2, cy - p.pad / 2, ft - p.pad_h, p.pad, p.pad, p.pad_h, self.mat_c, "PAD_FOOTING", True)

        def core_walls(storey, z0, h, in_basement):
            """The stair's two bearing walls along y; in the basement they stop at the basement wall, above ground at the facade."""
            yn = p.ly - t if in_basement else p.ly
            self.wall(f"Muro escalera O {storey}", storey, (k0x + hc, yn), (k0x + hc, k0y), z0, h, external=False)
            self.wall(f"Muro escalera E {storey}", storey, (k1x - hc, k0y), (k1x - hc, yn), z0, h, external=False)

        # basement
        z_under_ground = p.ground - p.ow_depth
        hb = z_under_ground - ft
        self.wall("Muro sótano S", "Sótano", (0, hc), (p.lx, hc), ft, hb)
        self.wall("Muro sótano N", "Sótano", (p.lx, p.ly - hc), (0, p.ly - hc), ft, hb)
        self.wall("Muro sótano O", "Sótano", (hc, p.ly - t), (hc, t), ft, hb)
        self.wall("Muro sótano E", "Sótano", (p.lx - hc, t), (p.lx - hc, p.ly - t), ft, hb)
        core_walls("Sótano", ft, hb, in_basement=True)
        self.bar("IfcColumn", "P5 sótano", "Sótano", (cx, cy, ft), (cx, cy, z_under_ground), c, c, "COLUMN", 5)
        solera = self.box("IfcSlab", "Solera sótano", "Sótano", t, t, ft, p.lx - 2 * t, p.ly - 2 * t, p.solera, self.mat_screed, "BASESLAB", False)
        self.opening(solera, cx - c / 2, cy - c / 2, ft, c, c, p.solera)
        for x0, y0, x1, y1 in ((k0x, k0y, k0x + t, p.ly - t), (k1x - t, k0y, k1x, p.ly - t)):
            self.opening(solera, x0, y0, ft, x1 - x0, y1 - y0, p.solera)

        # +0.00 one-way floor: precast prestressed joists along y + in-situ rib concrete + concrete blocks,
        # on edge beams over the walls (perimeter and stair core) and a 20 cm beam at y = cy
        members = []
        zb, zt = p.ground - p.ow_depth, p.ground
        rib_h = p.ow_depth - p.ow_topping
        zr = zt - p.ow_topping
        top = self.box("IfcSlab", "Forjado PB capa de compresión", "Planta baja", 0, 0, zr, p.lx, p.ly, p.ow_topping, self.mat_c, "FLOOR", True)
        self.opening(top, shaft[0], shaft[1], zr, shaft[2] - shaft[0], shaft[3] - shaft[1], p.ow_topping)
        members.append(top)
        e = p.ow_edge_beam
        bw = p.flat_beam_w
        beams = [
            ("Zuncho PB S", (0, e / 2), (p.lx, e / 2)), ("Zuncho PB N", (p.lx, p.ly - e / 2), (0, p.ly - e / 2)),
            ("Zuncho PB O", (e / 2, p.ly - e), (e / 2, e)), ("Zuncho PB E", (p.lx - e / 2, e), (p.lx - e / 2, p.ly - e)),
            ("Viga PB y=5", (e, cy), (p.lx - e, cy)),
            ("Brochal PB escalera", (k0x + t, k0y + hc), (k1x - t, k0y + hc)),
            ("Zuncho PB escalera O", (k0x + hc, p.ly - e), (k0x + hc, k0y)),
            ("Zuncho PB escalera E", (k1x - hc, k0y), (k1x - hc, p.ly - e)),
        ]
        for name, a, b in beams:
            members.append(self.bar("IfcBeam", name, "Planta baja", (*a, zr), (*b, zr), e if "Viga" not in name else bw, rib_h, "BEAM", 8))
        obstacles = [(0, 0, p.lx, e), (0, p.ly - e, p.lx, p.ly), (0, 0, e, p.ly), (p.lx - e, 0, p.lx, p.ly),
                     (e, cy - bw / 2, p.lx - e, cy + bw / 2), core_rect]
        joist_type = api.root.create_entity(self.f, ifc_class="IfcBeamType", name="Vigueta pretensada VP-13 (ilustrativa)", predefined_type="JOIST")
        self.pset(joist_type, "ES_PrecastJoist", {
            "Manufacturer": "ILLUSTRATIVE - replace with the manufacturer's technical sheet",
            "Prestressed": True, "Height": p.pj_height, "Width": p.ow_rib, "ConcreteClass": "HP-45", "PrestressingSteel": "Y1860C",
            "FloorSystem": "25+5, intereje 0.70, bovedilla de hormigón",
            "UltimatePositiveMoment": 45.0,     # kN·m per metre of floor width
            "UltimateShear": 40.0,              # kN per metre of floor width
            "FlexuralStiffness": 30000.0,       # kN·m² per metre of floor width (cracked, for deflections)
            "SelfWeight": 3.9,                  # kN/m² of finished floor system
        })
        clear = p.lx - 2 * e
        n = int(clear // p.ow_spacing)
        x_first = e + (clear - (n - 1) * p.ow_spacing) / 2
        xs = [x_first + i * p.ow_spacing for i in range(n)]
        joist_xs = xs
        half = p.ow_rib / 2
        joists = []
        for i, x in enumerate(xs):
            for k, (a, b) in enumerate(segments_along(x, 0, p.ly, half, obstacles, "y")):
                j = self.bar("IfcBeam", f"Vigueta PB {i+1:02d}-{k+1}", "Planta baja", (x, a, zb + p.pj_height), (x, b, zb + p.pj_height), p.ow_rib, p.pj_height, "JOIST", 8)
                for rel in j.HasAssociations:
                    rel.RelatingMaterial.ForProfileSet.MaterialProfiles[0].Material = self.mat_pj
                joists.append(j)
                members.append(j)
                members.append(self.box("IfcBuildingElementPart", f"Nervio in situ PB {i+1:02d}-{k+1}", "Planta baja", x - half, a, zb + p.pj_height,
                                        p.ow_rib, b - a, rib_h - p.pj_height, self.mat_c, "USERDEFINED", slab_like=False))
        api.type.assign_type(self.f, related_objects=joists, relating_type=joist_type, should_map_representations=False)
        rib_bands = [(x - half, 0, x + half, p.ly) for x in xs]
        for i, (x0, y0, x1, y1) in enumerate(free_rects(0, 0, p.lx, p.ly, obstacles + rib_bands)):
            members.append(self.box("IfcBuildingElementPart", f"Bovedillas PB {i+1:02d}", "Planta baja", x0, y0, zb, x1 - x0, y1 - y0, rib_h, self.mat_block, "USERDEFINED", slab_like=False))
        self.group("Forjado PB unidireccional", members, {
            "SystemType": "ONE_WAY_JOIST_BLOCK", "TotalDepth": p.ow_depth, "ToppingThickness": p.ow_topping,
            "RibSpacing": p.ow_spacing, "RibWidth": p.ow_rib, "SpanDirection": "Y", "Joist": "PRECAST_PRESTRESSED",
            "VoidFormer": "BOVEDILLA_HORMIGON_PERDIDA"})
        self.pset(top, "ES_SlabSystem", {"SystemType": "ONE_WAY_JOIST_BLOCK", "TotalDepth": p.ow_depth, "Joist": "PRECAST_PRESTRESSED"})

        # columns, ground and first floor (9 each); stair core walls up to the roof
        for storey, z0, z1 in (("Planta baja", p.ground, p.first - p.tw_depth), ("Planta primera", p.first, p.roof - p.fs_depth)):
            for j, y in enumerate(p.grid_y):
                for i, x in enumerate(p.grid_x):
                    self.bar("IfcColumn", f"P{j*3+i+1} {storey}", storey, (x, y, z0), (x, y, z1), c, c, "COLUMN", 5)
            core_walls(storey, z0, z1 - z0, in_basement=False)

        # +3.00 two-way waffle slab, in-situ reinforced ribs both ways (recoverable formers), solid heads at the columns,
        # edge beams on the perimeter and over the stair core walls, opening for the stair
        members = []
        zt = p.first
        rib_h = p.tw_depth - p.tw_topping
        zr = zt - p.tw_topping
        top = self.box("IfcSlab", "Forjado P1 capa de compresión", "Planta primera", 0, 0, zr, p.lx, p.ly, p.tw_topping, self.mat_c, "FLOOR", True)
        self.opening(top, shaft[0], shaft[1], zr, shaft[2] - shaft[0], shaft[3] - shaft[1], p.tw_topping)
        members.append(top)
        e = p.tw_edge_beam
        for name, a, b in (("Zuncho P1 S", (0, e / 2), (p.lx, e / 2)), ("Zuncho P1 N", (p.lx, p.ly - e / 2), (0, p.ly - e / 2)),
                           ("Zuncho P1 O", (e / 2, p.ly - e), (e / 2, e)), ("Zuncho P1 E", (p.lx - e / 2, e), (p.lx - e / 2, p.ly - e)),
                           ("Brochal P1 escalera", (k0x + t, k0y + hc), (k1x - t, k0y + hc)),
                           ("Zuncho P1 escalera O", (k0x + hc, p.ly - e), (k0x + hc, k0y)),
                           ("Zuncho P1 escalera E", (k1x - hc, k0y), (k1x - hc, p.ly - e))):
            members.append(self.bar("IfcBeam", name, "Planta primera", (*a, zr), (*b, zr), e, rib_h, "BEAM", 8))
        obstacles = [(0, 0, p.lx, e), (0, p.ly - e, p.lx, p.ly), (0, 0, e, p.ly), (p.lx - e, 0, p.lx, p.ly), core_rect]
        def positions(lo, hi):
            n = int((hi - lo) // p.tw_spacing)
            first = lo + ((hi - lo) - (n - 1) * p.tw_spacing) / 2
            return [first + k * p.tw_spacing for k in range(n)]

        # ribs along y on the ground floor's joist lines (spacing 0.70 in x), ribs along x at tw_spacing
        rx, ry = joist_xs, positions(e, p.ly - e)
        half = p.tw_rib / 2

        def snap(lo, hi, ribs):
            """Shrink [lo, hi] so that no rib straddles its ends: an end inside a rib moves to that rib's inner face."""
            for r in ribs:
                if r - half < lo < r + half:
                    lo = r + half
                if r - half < hi < r + half:
                    hi = r - half
            return lo, hi

        heads = []
        for j, y in enumerate(p.grid_y):
            for i, x in enumerate(p.grid_x):
                r = p.tw_head / 2 if (i == 1 and j == 1) else p.tw_head_edge
                x0, x1 = snap(max(e, x - r), min(p.lx - e, x + r), rx)
                y0, y1 = snap(max(e, y - r), min(p.ly - e, y + r), ry)
                # a head reaching into the stair's edge beams is trimmed back on the side it reaches in least
                dx = min(x1, core_rect[2]) - max(x0, core_rect[0])
                dy = min(y1, core_rect[3]) - max(y0, core_rect[1])
                if dx > 0 and dy > 0:
                    if dx <= dy:
                        x0, x1 = (x0, core_rect[0]) if x < core_rect[0] else (core_rect[2], x1)
                    else:
                        y0, y1 = (y0, core_rect[1]) if y < core_rect[1] else (core_rect[3], y1)
                heads.append((x0, y0, x1, y1))
                members.append(self.box("IfcSlab", f"Macizado P1 P{j*3+i+1}", "Planta primera", x0, y0, zt - p.tw_depth, x1 - x0, y1 - y0, rib_h, self.mat_c, "FLOOR", True))
        obstacles += heads

        # ribs along y run between obstacles; ribs along x also stop at the y-ribs (no double volume at crossings)
        for i, x in enumerate(rx):
            for k, (a, b) in enumerate(segments_along(x, 0, p.ly, half, obstacles, "y")):
                members.append(self.bar("IfcBeam", f"Nervio P1 y{i+1:02d}-{k+1}", "Planta primera", (x, a, zr), (x, b, zr), p.tw_rib, rib_h, "JOIST", 8))
        y_ribs = [(x - half, 0, x + half, p.ly) for x in rx]
        for j, y in enumerate(ry):
            for k, (a, b) in enumerate(segments_along(y, 0, p.lx, half, obstacles + y_ribs, "x")):
                members.append(self.bar("IfcBeam", f"Nervio P1 x{j+1:02d}-{k+1}", "Planta primera", (a, y, zr), (b, y, zr), p.tw_rib, rib_h, "JOIST", 8))
        self.group("Forjado P1 reticular", members, {
            "SystemType": "TWO_WAY_WAFFLE", "TotalDepth": p.tw_depth, "ToppingThickness": p.tw_topping,
            "RibSpacingX": p.ow_spacing, "RibSpacingY": p.tw_spacing, "RibWidth": p.tw_rib, "Ribs": "IN_SITU_REINFORCED", "VoidFormer": "CASETON_RECUPERABLE"})
        self.pset(top, "ES_SlabSystem", {"SystemType": "TWO_WAY_WAFFLE", "TotalDepth": p.tw_depth, "Ribs": "IN_SITU_REINFORCED"})

        # +6.00 flat slab on the columns and the stair core walls (the stair does not reach the roof)
        roof = self.box("IfcSlab", "Losa maciza cubierta", "Cubierta", 0, 0, p.roof - p.fs_depth, p.lx, p.ly, p.fs_depth, self.mat_c, "ROOF", True)
        self.pset(roof, "ES_SlabSystem", {"SystemType": "FLAT_SLAB", "TotalDepth": p.fs_depth})

        # rooms (imposed loads by use, category A), around the stair core; the stair shaft is its own space
        def around_core(x0, y0, x1, y1):
            """Outline of a room rectangle minus the core, which sits on its north edge."""
            if x1 <= k0x or x0 >= k1x:
                return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
            yk = min(y1, k1y)
            return [(x0, y0), (x1, y0), (x1, y1), (k1x, y1), (k1x, k0y), (k0x, k0y), (k0x, yk), (x0, y1)] if yk >= y1 - 1e-9 else None

        zs = ft + p.solera
        rooms = [("Living room", "Bodega / sala", "Sótano", (t, t, p.lx - t, p.ly - t), zs, z_under_ground - zs)]
        h_pb = p.first - p.tw_depth - p.ground
        rooms += [("Living room", "Salón comedor", "Planta baja", (0, 0, cx, p.ly), p.ground, h_pb),
                  ("Kitchen", "Cocina", "Planta baja", (cx, 0, p.lx, p.ly), p.ground, h_pb)]
        h_p1 = p.roof - p.fs_depth - p.first
        rooms += [("Bedroom", "Dormitorio 1", "Planta primera", (0, 0, cx, p.ly), p.first, h_p1),
                  ("Bedroom", "Dormitorio 2", "Planta primera", (cx, 0, p.lx, p.ly), p.first, h_p1)]
        for name, long_name, storey, (x0, y0, x1, y1), z0, h in rooms:
            if storey == "Sótano":   # the basement walls' inner face is the core's north edge here
                outline = [(x0, y0), (x1, y0), (x1, y1), (k1x, y1), (k1x, k0y), (k0x, k0y), (k0x, y1), (x0, y1)]
            else:
                outline = around_core(x0, y0, x1, y1)
            self.space(name, long_name, storey, outline, z0, h)
        for storey, z0, h in (("Sótano", zs, z_under_ground - zs), ("Planta baja", p.ground, h_pb), ("Planta primera", p.first, h_p1)):
            self.space("Stair", "Escalera", storey, [(shaft[0], shaft[1]), (shaft[2], shaft[1]), (shaft[2], shaft[3]), (shaft[0], shaft[3])], z0, h)
        return self.f


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "reference-house.ifc"
    House(P).build().write(out)
    print("wrote", out)
