/**
 * Smart Context Pack for local Ollama models (including small 7B–14B models like gemma4:12b)
 * (docs/plan-python-notebook.md):
 *
 * Instead of dumping the 197 KB command catalogue or relying solely on multi-round tool calls,
 * this module proactively builds a tight, high-signal context pack (~2,000–3,000 tokens):
 *   1. Bilingual RO + EN BIM term expansion → pre-retrieves top 10 exact `lapin.*` signatures
 *   2. Curated mini-cookbook (18 verified `lapinbim` recipes) → injects top 2–3 few-shot examples
 *   3. Live BIM model summary (storeys, classes, types, and exact `props` of selected elements)
 *   4. Live Python kernel variables (from `script.inspect`) + code cells above
 */

import { layoutGuideBlock } from './layoutPrompt';
import { useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { ident, snake, type Catalogue } from './logic';
import { EASY_CREATORS } from './easyApi.generated';

export interface KernelVar {
  name: string;
  type: string;
  len?: number;
  preview: string;
}

export interface Recipe {
  id: string;
  title: string;
  tags: string[];
  code: string;
}

/** Bilingual Romanian (diacritic-stripped) & English BIM synonyms → English catalogue search terms. */
const SYNONYMS: Record<string, string[]> = {
  perete: ['wall', 'architecture'],
  pereti: ['wall', 'architecture'],
  zid: ['wall'],
  stalp: ['column', 'structure'],
  stalpi: ['column', 'structure'],
  coloana: ['column', 'structure'],
  coloane: ['column', 'structure'],
  grinda: ['beam', 'structure'],
  grinzi: ['beam', 'structure'],
  planseu: ['slab', 'floor', 'architecture'],
  plansee: ['slab', 'floor'],
  placa: ['slab', 'floor', 'plate'],
  placi: ['slab', 'floor'],
  podea: ['slab', 'floor'],
  usa: ['door', 'architecture'],
  usi: ['door', 'architecture'],
  fereastra: ['window', 'architecture'],
  ferestre: ['window', 'architecture'],
  acoperis: ['roof', 'architecture'],
  acoperisuri: ['roof'],
  sarpanta: ['roof', 'wood', 'timber', 'rafter'],
  camera: ['room', 'space'],
  camere: ['room', 'space'],
  incapere: ['room', 'space'],
  incaperi: ['room', 'space'],
  spatiu: ['room', 'space'],
  scara: ['stair'],
  scari: ['stair'],
  fundatie: ['footing', 'foundation', 'structure'],
  fundatii: ['footing', 'foundation'],
  balcon: ['balcony'],
  balcoane: ['balcony'],
  tavan: ['ceiling'],
  tavane: ['ceiling'],
  balustrada: ['railing'],
  balustrade: ['railing'],
  nivel: ['storey', 'level'],
  niveluri: ['storey', 'level'],
  etaj: ['storey', 'level'],
  etaje: ['storey', 'level'],
  parter: ['storey', 'ground'],
  armatura: ['rebar'],
  armaturi: ['rebar'],
  otel: ['steel', 'member'],
  lemn: ['wood', 'timber'],
  instalatii: ['mep', 'pipe', 'duct'],
  teava: ['pipe', 'mep'],
  conducta: ['duct', 'mep'],
  mobilier: ['furniture'],
  lift: ['elevator'],
  teren: ['terrain', 'site'],
  cantitati: ['quantities', 'volume', 'area', 'length'],
  volum: ['volume', 'quantities'],
  arie: ['area', 'quantities'],
  suprafata: ['area', 'quantities'],
  lungime: ['length', 'quantities'],
  parametru: ['param', 'pset', 'setparam'],
  parametri: ['param', 'pset', 'setparam'],
  proprietate: ['param', 'pset', 'update'],
  proprietati: ['param', 'pset', 'update'],
  selectie: ['selection', 'selected'],
  selectat: ['selection', 'selected'],
  selectate: ['selection', 'selected'],
  sterge: ['delete', 'remove'],
  elimina: ['delete', 'remove'],
  muta: ['move', 'translate'],
  roteste: ['rotate'],
  copiaza: ['copy'],
  corp: ['body', 'mesh', 'create_body'],
  geometrie: ['body', 'mesh', 'geometry'],
  zabrele: ['truss', 'body', 'mesh'],
  ferma: ['truss', 'body', 'mesh'],
  analiza: ['analysis', 'load'],
  incarcare: ['load', 'analysis'],
  incarcari: ['load', 'analysis'],
  tabel: ['schedule', 'csv'],
  extras: ['schedule', 'quantities'],
  curtain: ['curtain', 'wall'],
  cortina: ['curtain', 'wall'],
  ax: ['grid', 'axis'],
  axe: ['grid', 'axis'],
  grila: ['grid', 'column', 'range'],
};

/** Strip Romanian/Latin diacritics and lowercase for robust keyword matching. */
export function normalizeText(text: string): string {
  return text
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase();
}

/** Expand a user prompt (RO or EN) into weighted English BIM search tokens. */
export function expandQueryTokens(text: string): string[] {
  const raw = normalizeText(text).split(/[^a-z0-9_]+/).filter((t) => t.length >= 2);
  const out = new Set<string>(raw);
  for (const tok of raw) {
    const mapped = SYNONYMS[tok];
    if (mapped) {
      for (const m of mapped) out.add(m);
    }
  }
  return [...out];
}

/** Curated, verified `lapinbim` cookbook recipes for few-shot grounding of small models. */
export const RECIPES: readonly Recipe[] = [
  {
    id: 'ground-storey',
    title: 'Find a storey by elevation or name',
    tags: ['storey', 'level', 'ground', 'model'],
    code: `ground = storey("Ground floor")   # a name; storey(3.0) an elevation; storey() the current one
print(ground.id, ground.elevation, [s.name for s in storeys()])`,
  },
  {
    id: 'perimeter-walls',
    title: 'Create perimeter walls around a rectangle',
    tags: ['wall', 'architecture', 'rectangle', 'perimeter', 'batch'],
    code: `w, d, h = 10.0, 6.0, 2.8
pts = [(0, 0), (w, 0), (w, d), (0, d)]
with lapin.batch("Perimeter walls"):
    for a, b in zip(pts, pts[1:] + pts[:1]):
        wall(a, b, h=h)`,
  },
  {
    id: 'column-grid',
    title: 'Place structural columns on an X/Y grid',
    tags: ['column', 'structure', 'grid', 'range', 'batch'],
    code: `nx, ny, dx, dy = 4, 3, 5.0, 4.0
with lapin.batch("Column grid"):
    for i in range(nx):
        for j in range(ny):
            column((i * dx, j * dy), h=2.8)`,
  },
  {
    id: 'slab-outline',
    title: 'Create a floor slab from a polygon',
    tags: ['slab', 'floor', 'architecture', 'points'],
    code: `slab([(0, 0), (10, 0), (10, 6), (0, 6)], t=20*cm)`,
  },
  {
    id: 'door-on-wall',
    title: 'Add a door or window on an existing wall',
    tags: ['door', 'window', 'wall', 'architecture'],
    code: `w = walls()[0]
door(w, at=2.0, width=0.9, height=2.1)
window(w, at=4.5, width=1.4, height=1.2, sill=0.9)`,
  },
  {
    id: 'beam-between-columns',
    title: 'Connect columns with structural beams',
    tags: ['beam', 'column', 'structure'],
    code: `beam((0, 0), (5, 0))`,
  },
  {
    id: 'read-quantities',
    title: 'Compute total length, area or volume of elements',
    tags: ['quantities', 'volume', 'area', 'length', 'wall', 'slab', 'report'],
    code: `found = walls()
total_vol = sum(w.quantity("NetVolume", 0.0) for w in found)
total_area = sum(w.quantity("NetSideArea", 0.0) for w in found)
print(f"{len(found)} walls: area={total_area:.2f} m2, volume={total_vol:.2f} m3")`,
  },
  {
    id: 'filter-and-update',
    title: 'Filter elements and update attributes or parameters',
    tags: ['update', 'param', 'pset', 'filter', 'wall', 'door'],
    code: `with lapin.batch("Update fire rating"):
    for w in walls(where=lambda w: (w.attrs.get("height") or 0) >= 2.8):
        w.set_param("FireRating", "EI60", kind="text", pset="Pset_WallCommon")`,
  },
  {
    id: 'work-on-selection',
    title: 'Operate on the currently selected elements',
    tags: ['selection', 'selected', 'update', 'delete', 'param'],
    code: `for e in selected():             # selected(walls) keeps only the walls
    print(e.id, e.type, e.name, e.attrs)`,
  },
  {
    id: 'rooms-spaces',
    title: 'Inspect rooms (IfcSpace) and their bounding boxes',
    tags: ['room', 'space', 'bbox', 'measure'],
    code: `for r in rooms():
    box = lapin.measure_value(f"element.{r.id}.bbox")
    print(r.name, box)`,
  },
  {
    id: 'roof-contour',
    title: 'Create a roof over a rectangular contour',
    tags: ['roof', 'architecture', 'contour', 'points'],
    code: `top = storeys()[-1]
pts = [[0, 0], [10, 0], [10, 6], [0, 6]]
lapin.architecture.add_roof(storey_id=top.id, points=pts)   # no short form for roofs: the full call`,
  },
  {
    id: 'custom-body-mesh',
    title: 'Create a custom 3D IFC element from vertices and triangles',
    tags: ['body', 'mesh', 'truss', 'geometry', 'member'],
    code: `gid = lapin.global_id("custom:prism:1")
mesh = {"positions": [0,0,0, 2,0,0, 2,1,0, 0,1,0, 0,0,3, 2,0,3, 2,1,3, 0,1,3],
        "indices": [0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,1,5, 0,5,4, 1,2,6, 1,6,5, 2,3,7, 2,7,6, 3,0,4, 3,4,7]}
lapin.create_body("IfcMember", mesh, storey=lapin.model.storeys[0].id, name="Custom Prism", global_id=gid)`,
  },
  {
    id: 'delete-filtered',
    title: 'Delete elements matching a condition in one batch',
    tags: ['delete', 'remove', 'filter', 'batch'],
    code: `to_remove = [e.id for e in columns(storey="Ground floor")]
if to_remove:
    lapin.execute("element.delete", {"ids": to_remove})`,
  },
  {
    id: 'schedule-query',
    title: 'Query schedules or classes in the model',
    tags: ['schedule', 'csv', 'query', 'report'],
    code: `for cls in sorted(lapin.model.classes):
    print(cls, len(lapin.model.of(cls)))`,
  },
  {
    id: 'interactive-dialog',
    title: 'Ask the user for parameters with a native dialog',
    tags: ['ask', 'dialog', 'ui', 'tool', 'input'],
    code: `vals = lapin.ui.ask("Parameters", fields={"height": 2.8, "count": 5})
if vals:
    print(vals["height"], vals["count"])`,
  },
  {
    // Decision 3503: a cell's results go into the result cell below it, kept with the project.
    id: 'write-results',
    title: 'Show results (values with units, a table, a chart, a view) in the result cell below',
    tags: ['result', 'results', 'report', 'table', 'chart', 'value', 'out', 'show', 'summary', 'calculation', 'check'],
    code: `walls = lapin.model.walls
rows = [[w.name, w.quantity("Length", 0.0), w.quantity("NetVolume", 0.0)] for w in walls]
lapin.out.value("V_walls", sum(r[2] for r in rows), "m³", label="Wall volume")
lapin.out.table(rows, columns=["Wall", "Length (m)", "Volume (m³)"], total=True)
lapin.out.chart(x=[r[0] for r in rows], y=[r[2] for r in rows], kind="bar", title="Volume per wall")
lapin.out.md(f"{len(walls)} walls checked")`,
  },
  {
    // docs/plan-space-layout.md (decisions 3581–3591): a house from a cut tree on the axes, built in one step.
    id: 'space-layout',
    title: 'A house from a space layout: axes, a programme, a cut tree per storey, then build it',
    tags: ['layout', 'house', 'plan', 'floor', 'rooms', 'room', 'storey', 'axes', 'programme', 'bedroom', 'living', 'kitchen', 'stair', 'terrace', 'apartment', 'build'],
    code: `# x@B cuts at axis B (parts west to east), y@2.40,4.80 cuts twice (parts south to north); names are the programme's ids
house = layout_from_text("""
x: A=0, B=+4.20, C=+3.60
y: 1=0, 2=+3.60, 3=+4.20
living  = room Living 16 "Living room"
kitchen = room Kitchen 13
hall    = room Circulation 7
wc      = room WC 4
stair   = stair
bed1    = room Bedroom 13
terrace = outdoor terrace
P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
P edge kitchen|living: open
E: x@B [ y@2 [bed1, terrace], y@2.40,4.80 [wc, hall, stair] ]
""")
for s in shell(house):
    print(s["storey"], s["area"], s["terraces"])
built = build(house, {"types": {"shell": 0.38, "structural": 0.25, "partition": 0.10}, "slab": 0.20,
                      "openings": {"living": [{"kind": "door", "toward": "hall"}, {"kind": "window", "facade": "S"}]}})
print(built["counts"], built["roomArea"], built["outdoorArea"])`,
  },
];

/** The short API the notebook has ready (lapinbim.easy; docs/python.md): what the assistant writes first. */
export function shortApiBlock(): string {
  const sig = (name: string) => {
    const c = EASY_CREATORS[name];
    const args = c.positional.map((p, i) => (i < c.required ? p : `${p}=…`));
    return `${name}(${args.join(', ')}${c.keywords.length ? ', …' : ''})`;
  };
  return [
    'Short API, already imported in the notebook (write these first; the full lapin.<module>.<command> calls are for what has no short form):',
    ...Object.keys(EASY_CREATORS).map((n) => `- ${sig(n)} (keywords: ${EASY_CREATORS[n].keywords.join(', ')})`),
    '- walls() slabs() columns() beams() doors() windows() rooms(): the elements, each with storey="Ground floor" (a name, an elevation or storey()) and where=function',
    '- elements("IfcWall", storey=…, where=…), selected() / selected(walls), storey(name) / storey() the current one, storeys()',
    '- creators build on the current storey unless storey= is given, with the default type unless type= (a name) is given; each returns the new element',
    '- layout_from_text(text) shell(layout) build(layout, rules): a house from a space layout\'s text (axes, programme, cut tree per storey: P: x@B [living, y@2 [kitchen, hall]]); a [layout] cell binds its id to the layout; adjust(layout, rules) proposes its lines moved toward the targets (result["text"], result["layout"], not applied)',
    '- units are plain numbers in SI: 30*cm, 5*m, 12*kN/m, 25*MPa, 90*deg (m cm mm km m2 m3 deg rad N kN kg t Pa kPa MPa)',
  ].join('\n');
}

/** Format a single engine command/query as a Python call signature. */
export function formatPythonSignature(name: string, args?: { name: string; type?: string }[]): string {
  const [ns, ...rest] = name.split('.');
  const fn = rest.length ? ident(snake(rest.join('_'))) : ident(snake(ns));
  const pyName = rest.length ? `lapin.${ident(snake(ns))}.${fn}` : `lapin.${fn}`;
  const sig = (args ?? []).map((a) => `${ident(snake(a.name))}${a.type ? `: ${a.type}` : ''}`).join(', ');
  return `${pyName}(${sig})`;
}

/** Proactively select top-K matching `session.catalogue` commands/queries for the prompt. */
export function matchCatalogue(catalogue: Catalogue | null, prompt: string, limit = 10): string[] {
  if (!catalogue) return [];
  const tokens = expandQueryTokens(prompt);
  if (!tokens.length) return [];

  const score = (name: string, label?: string, mod?: string): number => {
    const lowerName = name.toLowerCase();
    const hay = `${lowerName} ${(label ?? '').toLowerCase()} ${(mod ?? '').toLowerCase()}`;
    let s = 0;
    for (const t of tokens) {
      if (lowerName.includes(t)) s += 3;
      else if (hay.includes(t)) s += 1;
    }
    return s;
  };

  return [
    // An old name kept for one release (deprecated) is left out: its replacement is offered instead.
    ...catalogue.commands.filter((c) => !c.deprecated).map((c) => ({ name: c.name, args: c.args, s: score(c.name, c.label, c.module) })),
    ...catalogue.queries.filter((q) => !q.deprecated).map((q) => ({ name: q.name, args: q.args, s: score(q.name, undefined, q.module) })),
  ]
    .filter((x) => x.s > 0)
    .sort((a, b) => b.s - a.s || a.name.localeCompare(b.name))
    .slice(0, limit)
    .map((x) => formatPythonSignature(x.name, x.args));
}

/** Select the top 2–3 cookbook recipes relevant to the prompt. */
export function matchRecipes(prompt: string, limit = 3): Recipe[] {
  const tokens = new Set(expandQueryTokens(prompt));
  if (!tokens.size) return RECIPES.slice(0, Math.min(2, limit));

  const scored = RECIPES.map((r) => {
    let s = 0;
    for (const tag of r.tags) if (tokens.has(tag)) s += 2;
    const titleTokens = normalizeText(r.title).split(/[^a-z0-9]+/);
    for (const tt of titleTokens) if (tokens.has(tt)) s += 1;
    return { r, s };
  })
    .filter((x) => x.s > 0)
    .sort((a, b) => b.s - a.s);

  if (scored.length === 0) return RECIPES.slice(0, Math.min(2, limit));
  return scored.slice(0, limit).map((x) => x.r);
}

/** Compact live summary of the open BIM model + exact attributes of selected elements. */
export function buildModelSnapshot(): string {
  const nodes = useSession.getState().nodes;
  const storeys: { id: string; name: string; elevation: unknown }[] = [];
  const counts: Record<string, number> = {};
  for (const n of nodes.values()) {
    counts[n.type] = (counts[n.type] ?? 0) + 1;
    if (n.type === 'IfcBuildingStorey') {
      storeys.push({ id: n.id, name: n.name, elevation: n.props.elevation ?? 0 });
    }
  }
  const ui = useUi.getState();
  const selIds = ui.selected.length ? ui.selected : ui.selection ? [ui.selection] : [];
  const selectedSample = selIds.slice(0, 4).map((id) => {
    const n = nodes.get(id);
    if (!n) return { id };
    const compactProps: Record<string, unknown> = {};
    for (const [k, v] of Object.entries(n.props ?? {}).slice(0, 10)) {
      if (typeof v === 'string' || typeof v === 'number' || typeof v === 'boolean') compactProps[k] = v;
    }
    return { id: n.id, type: n.type, name: n.name, props: compactProps };
  });

  const lines: string[] = [];
  if (storeys.length) {
    lines.push(`Storeys: ${storeys.map((s) => `${s.name} (id="${s.id}", z=${s.elevation}m)`).join(', ')}`);
  }
  const topClasses = Object.entries(counts)
    .filter(([k]) => !k.startsWith('Lapin') && k !== 'IfcProject' && k !== 'IfcSite' && k !== 'IfcBuilding')
    .sort((a, b) => b[1] - a[1])
    .slice(0, 12)
    .map(([k, v]) => `${k}:${v}`);
  if (topClasses.length) lines.push(`Elements: ${topClasses.join(', ')}`);
  if (selIds.length) {
    lines.push(`Selection (${selIds.length}): ${JSON.stringify(selectedSample)}`);
  }
  return lines.join('\n');
}

/** Format live kernel variables from `script.inspect` into a compact block. */
export function formatKernelVars(vars: readonly KernelVar[]): string {
  if (!vars.length) return '';
  return vars
    .slice(0, 25)
    .map((v) => `${v.name}: ${v.type}${v.len !== undefined ? ` (len=${v.len})` : ''} = ${v.preview}`)
    .join('\n');
}

export interface ContextPackOptions {
  prompt: string;
  catalogue: Catalogue | null;
  contextAbove?: string;
  kernelVars?: readonly KernelVar[];
  maxChars?: number;
  /** A layout's prompt (layoutPrompt.ts `isLayoutPrompt`): the layout grammar and a worked example come first, one recipe only. */
  layout?: boolean;
}

/**
 * Assemble a tight, high-signal context pack (~2,000–3,000 tokens) tailored for small local models.
 */
export function buildContextPack(opts: ContextPackOptions): string {
  const maxChars = opts.maxChars ?? 10_000;
  const sections: string[] = [];

  sections.push(shortApiBlock());
  // A space layout's prompt (docs/plan-space-layout.md, stage 4): the grammar and a worked example before anything else.
  if (opts.layout) sections.push(layoutGuideBlock());

  // A layout's answer is the layout and a build call: the catalogue's signatures would only lead it astray ("checks").
  const sigs = opts.layout ? [] : matchCatalogue(opts.catalogue, opts.prompt, 10);
  if (sigs.length) {
    sections.push(`Relevant lapin commands (exact Python signatures):\n${sigs.map((s) => `- ${s}`).join('\n')}`);
  }

  const recipes = matchRecipes(opts.prompt, opts.layout ? 1 : 3);
  if (recipes.length) {
    sections.push(
      `Verified lapinbim examples:\n${recipes.map((r) => `# ${r.title}\n${r.code}`).join('\n\n')}`,
    );
  }

  const model = buildModelSnapshot();
  if (model) {
    sections.push(`Open BIM model:\n${model}`);
  }

  const varsBlock = formatKernelVars(opts.kernelVars ?? []);
  if (varsBlock) {
    sections.push(`Live Python kernel variables in memory:\n${varsBlock}`);
  }

  const joined = sections.join('\n\n');
  const capped = joined.length > maxChars ? joined.slice(0, maxChars) : joined;
  // The notebook transcript (promptContext) is already within its own budget: never cut here.
  if (opts.contextAbove?.trim()) {
    const transcript = `The notebook above this prompt, in order (earlier requests with the cells they wrote, notes and code):\n${opts.contextAbove.trim()}`;
    return capped ? `${capped}\n\n${transcript}` : transcript;
  }
  return capped;
}
