/**
 * The diagram display (View → Display quality → Diagram): a soft architectural-diagram look for volume studies. Matte volumes
 * in one light colour (the white model, like a card model) or a muted pastel by category, thin light edges, the sun's soft
 * shadows and ambient occlusion on a light background. It is a look laid over the elements' own, the way X-ray is (xray.ts),
 * so the meshes and the instanced ones, picking and the selection's highlight go through the paths they already have, and
 * on screen only: drawings, sheets, exports and the model keep their colours.
 *
 * A colour already set for an element (a phase's, the 4D simulation's, Visibility/Graphics) wins over the palette, so a
 * site can be accented green, or one building highlighted. See-through things (glass) stay see-through: only the colour
 * changes. The pastel palette is the coded default; the user edits it in Preferences → Display (category → colour, reset).
 *
 * The palette is the project's (decision 885, forum topic 283: IfcProject's `diagramPalette`, `diagram.setPalette`), so the
 * plans, sections and elevations a view style draws as a diagram (the engine's DiagramLook, the same categories and default)
 * print what the 3D shows on any computer. A palette kept on this computer before then still colours the 3D of a project with
 * none of its own, until it is edited once: then the project takes it. The 3D's variant stays this computer's.
 */

import * as THREE from 'three';
import { create } from 'zustand';
import type { Look } from '../platform/looks';

export type DiagramVariant = 'white' | 'pastel';

export const CATEGORIES = ['walls', 'floors', 'roofs', 'structure', 'openings', 'site', 'greenery', 'other'] as const;
export type DiagramCategory = (typeof CATEGORIES)[number];

/** What each category is called in Preferences. */
export const CATEGORY_LABELS: Record<DiagramCategory, string> = {
  walls: 'Walls', floors: 'Slabs and floors', roofs: 'Roofs', structure: 'Columns and beams', openings: 'Doors and windows',
  site: 'Terrain and site', greenery: 'Vegetation and furniture', other: 'Everything else',
};

/** The default pastel palette: muted, readable on a light background, one hue family a category. */
export const DEFAULT_PALETTE: Record<DiagramCategory, string> = {
  walls: '#e8d9c4', floors: '#cfd8dc', roofs: '#dcaa9c', structure: '#c9c3dd', openings: '#a9cfe0',
  site: '#dcd6c0', greenery: '#b5d6ac', other: '#e3e3e1',
};

/** The white model's one colour: a light warm grey, a card model's. */
export const WHITE_MODEL = '#ecebe8';
/** The view's background and edges in this display. */
export const DIAGRAM_BACKGROUND = 0xf4f4f2;
export const DIAGRAM_EDGES = 0xb4b8bd;

/** What the diagram colours, by class; what has no volume to colour (rooms, openings' voids, drafts, grids) is left alone. */
const SKIPPED = new Set(['IfcSpace', 'IfcOpeningElement', 'IfcAnnotation', 'IfcGrid', 'IfcVirtualElement']);
const OF_CLASS: Record<string, DiagramCategory> = {
  IfcWall: 'walls', IfcWallStandardCase: 'walls', IfcCurtainWall: 'walls', IfcPlate: 'walls',
  IfcSlab: 'floors', IfcCovering: 'floors', IfcStair: 'floors', IfcStairFlight: 'floors', IfcRamp: 'floors', IfcRampFlight: 'floors',
  IfcRoof: 'roofs',
  IfcColumn: 'structure', IfcBeam: 'structure', IfcMember: 'structure', IfcPile: 'structure', IfcFooting: 'structure',
  IfcDoor: 'openings', IfcWindow: 'openings',
  IfcSite: 'site', IfcCivilElement: 'site', IfcGeographicElement: 'site',
  IfcFurniture: 'greenery', IfcFurnishingElement: 'greenery',
  // A planting (trees, shrubs, hedges, lawn): the greenery's colour, for its coloured and its maquette bodies alike.
  LapinPlanting: 'greenery',
  // The garden's beds and crops are greenery; a polytunnel or a greenhouse a glass house, the light glass-blue of doors and windows.
  LapinGardenBed: 'greenery', LapinGardenCrop: 'greenery', LapinGreenhouse: 'openings',
};
const GREEN = /^(VEGETATION|TREE|SHRUB|PLANT|HEDGE|LAWN|GRASS)/i;
/** The roof covering that is planted (the catalogue's „Green roof”: the extensive and intensive green roofs, a turf cabin's). */
export const GREEN_ROOF_COVERING = 'Green roof';

/**
 * The category of an IFC class (and its predefined type: a geographic element is terrain, or vegetation; and a roof's covering:
 * a green roof is greenery, not a roof's red); null: not coloured.
 */
export function categoryOf(type: string, predefinedType?: unknown, covering?: unknown): DiagramCategory | null {
  if (SKIPPED.has(type)) return null;
  if (type === 'IfcGeographicElement' && typeof predefinedType === 'string' && GREEN.test(predefinedType)) return 'greenery';
  if (type === 'IfcRoof' && covering === GREEN_ROOF_COVERING) return 'greenery';
  return OF_CLASS[type] ?? 'other';
}

export interface DiagramSettings { variant: DiagramVariant; palette: Partial<Record<DiagramCategory, string>> }

const HEX = /^#[0-9a-f]{6}$/i;

/** The colour of a category in these settings: the white model's one, or the user's pastel, else the default. */
export function diagramColour(cat: DiagramCategory, s: DiagramSettings): string {
  if (s.variant === 'white') return WHITE_MODEL;
  return s.palette[cat] ?? DEFAULT_PALETTE[cat];
}

export interface DiagramItem { id: string; type: string; predefinedType?: unknown; covering?: unknown }

const painted = new WeakMap<Look, Map<string, Look>>();
const plain = new Map<string, Look>();

/** A look with a colour under it: the same object for the same input, so a view restyles only what changed. */
function coloured(l: Look | undefined, hex: string): Look {
  if (!l) { let p = plain.get(hex); if (!p) { p = { color: hex }; plain.set(hex, p); } return p; }
  let by = painted.get(l);
  if (!by) { by = new Map(); painted.set(l, by); }
  let p = by.get(hex);
  if (!p) { p = { ...l, color: hex }; by.set(hex, p); }
  return p;
}

/** The Hidden line style: every element white (a hidden one stays hidden, a see-through one keeps its opacity), lit evenly, its edges black. */
export const HIDDEN_LINE_FACE = '#ffffff';
export function hiddenLineLooks(looks: Record<string, Look | undefined>, ids: Iterable<string>): Record<string, Look | undefined> {
  const out: Record<string, Look | undefined> = { ...looks };
  for (const id of ids) if (!looks[id]?.hidden) out[id] = coloured(looks[id], HIDDEN_LINE_FACE);
  return out;
}

/** The looks with the diagram's colours under them: an element's own colour (a look's) wins; a hidden one stays hidden. */
export function diagramLooks(looks: Record<string, Look | undefined>, items: Iterable<DiagramItem>, s: DiagramSettings): Record<string, Look | undefined> {
  const out: Record<string, Look | undefined> = { ...looks };
  for (const it of items) {
    const cat = categoryOf(it.type, it.predefinedType, it.covering);
    if (!cat) continue;
    const own = looks[it.id];
    if (own?.hidden || own?.color) continue;
    out[it.id] = coloured(own, diagramColour(cat, s));
  }
  return out;
}

const KEY = 'lapin.diagram';

/** A palette as stored (the project's or this computer's): only valid colours of known categories that differ from the default. */
export function readPalette(raw: unknown): Partial<Record<DiagramCategory, string>> {
  const o = (raw && typeof raw === 'object' ? raw : {}) as Record<string, unknown>;
  const palette: Partial<Record<DiagramCategory, string>> = {};
  for (const c of CATEGORIES) { const v = o[c]; if (typeof v === 'string' && HEX.test(v) && v.toLowerCase() !== DEFAULT_PALETTE[c]) palette[c] = v.toLowerCase(); }
  return palette;
}

/** The project's own palette (IfcProject's `diagramPalette`), null when it has none. */
export function projectPaletteOf(nodes: ReadonlyMap<string, { type: string; props: Record<string, unknown> }>): Partial<Record<DiagramCategory, string>> | null {
  for (const n of nodes.values()) if (n.type === 'IfcProject') { const p = readPalette(n.props.diagramPalette); return Object.keys(p).length > 0 ? p : null; }
  return null;
}

/** The settings the 3D draws with: this computer's variant, the project's palette, else (a project with none) this computer's. */
export function effectiveDiagram(local: DiagramSettings, project: Partial<Record<DiagramCategory, string>> | null): DiagramSettings {
  return project ? { variant: local.variant, palette: project } : local;
}

/**
 * The palette patch a change in Preferences sends the project (diagram.setPalette): the palette shown (the project's, else this
 * computer's carried over) with the change; null for a colour back at its default.
 */
export function palettePatch(shown: Partial<Record<DiagramCategory, string>>, change: Partial<Record<DiagramCategory, string | null>>): Record<string, string | null> {
  const out: Record<string, string | null> = { ...shown };
  for (const [k, v] of Object.entries(change)) out[k] = v == null || v.toLowerCase() === DEFAULT_PALETTE[k as DiagramCategory] ? null : v.toLowerCase();
  return out;
}

/** What was kept, anything unreadable at its default. */
export function readDiagram(stored: unknown): DiagramSettings {
  const o = (stored && typeof stored === 'object' ? stored : {}) as { variant?: unknown; palette?: unknown };
  return { variant: o.variant === 'pastel' ? 'pastel' : 'white', palette: readPalette(o.palette) };
}

function read(): DiagramSettings {
  try { return readDiagram(JSON.parse(localStorage.getItem(KEY) ?? 'null')); } catch { return readDiagram(null); }
}

export const useDiagram = create<DiagramSettings>(() => read());

/** Changes the diagram's settings (the palette merged by category; a colour null goes back to the default) and keeps them on this computer. */
export function setDiagram(patch: { variant?: DiagramVariant; palette?: Partial<Record<DiagramCategory, string | null>> }): void {
  const now = useDiagram.getState();
  const palette: Record<string, unknown> = { ...now.palette };
  for (const [k, v] of Object.entries(patch.palette ?? {})) { if (v == null) delete palette[k]; else palette[k] = v; }
  useDiagram.setState(readDiagram({ variant: patch.variant ?? now.variant, palette }));
  try { localStorage.setItem(KEY, JSON.stringify(useDiagram.getState())); } catch { /* kept for this session */ }
}

/** The palette back to the default (the variant stays). */
export function resetDiagramPalette(): void {
  useDiagram.setState({ palette: {} });
  try { localStorage.setItem(KEY, JSON.stringify(useDiagram.getState())); } catch { /* kept for this session */ }
}

/** A texture's silhouette: white where its picture is opaque, the alpha kept, so a cut-out figure keeps its outline and takes the colour of its material. */
const silhouettes = new WeakMap<THREE.Texture, THREE.Texture>();
function silhouetteOf(t: THREE.Texture): THREE.Texture | null {
  let s = silhouettes.get(t);
  if (s) return s;
  const img = t.image as (CanvasImageSource & { width?: number; height?: number }) | undefined;
  if (!img || typeof document === 'undefined' || !img.width || !img.height) return null;
  const cv = document.createElement('canvas');
  cv.width = img.width; cv.height = img.height;
  const g = cv.getContext('2d');
  if (!g) return null;
  g.drawImage(img, 0, 0);
  g.globalCompositeOperation = 'source-in';
  g.fillStyle = '#fff';
  g.fillRect(0, 0, cv.width, cv.height);
  s = new THREE.CanvasTexture(cv);
  s.wrapS = t.wrapS; s.wrapT = t.wrapT; s.flipY = t.flipY; s.colorSpace = t.colorSpace;
  silhouettes.set(t, s);
  return s;
}

/**
 * No textures in the diagram display: every standard material loses its colour picture (a terrain's orthophoto, a material's
 * texture, an entourage figure's), so it takes its palette colour flat. A cut-out (alpha test, or see-through) keeps its
 * outline through the picture's silhouette. Off, every material gets its own picture back, exactly. Safe to call again as
 * the scene changes: it only touches materials not yet in the mode asked.
 */
export function flatTextures(root: THREE.Object3D, on: boolean): void {
  root.traverse((o) => {
    const mat = (o as THREE.Mesh).material as THREE.Material | THREE.Material[] | undefined;
    for (const m of Array.isArray(mat) ? mat : mat ? [mat] : []) {
      const std = m as THREE.MeshStandardMaterial;
      if (!std.isMeshStandardMaterial) continue;
      const own = std.userData.diagramMap as { map: THREE.Texture } | undefined;
      if (on && !own && std.map) {
        const cut = std.alphaTest > 0 || std.transparent;
        const flat = cut ? silhouetteOf(std.map) : null;
        std.userData.diagramMap = { map: std.map };
        std.map = flat;
        std.needsUpdate = true;
      } else if (!on && own) {
        std.map = own.map;
        delete std.userData.diagramMap;
        std.needsUpdate = true;
      }
    }
  });
}
