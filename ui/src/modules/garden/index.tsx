/**
 * Garden and small farm, experimental and non-commercial (docs/plan-garden.md, stages G1 and G2a; built in since decision 1232,
 * first the extension `ro.ciuntucbimstudio.garden`, whose projects open unchanged): Site → Garden: Bed, Row and Plot drawn on the
 * plan and sown with crops from the crop library; a bed's zones, spacing and planting date in Properties; the library in its own
 * dialog. Greenhouse (stage G2a): a polytunnel or greenhouse of a type of the greenhouse library drawn as a rectangle, its
 * configurator with the engine's preview (TypePreview), its grips and its quantities in Properties. In the realistic view its
 * plants are grown by its own generators (plants.ts), placed by the engine (garden.plantInstances), through `addPlantKind` and
 * `addPlantSource` (the same registries extensions use).
 */

import { BookOpen, Rows3, Settings2, Shovel, Warehouse, Wheat } from 'lucide-react';
import { useUi } from '../../app/store';
import { t, useLang } from '../../i18n';
import { addPlantKind } from '../../viewport/vegetation';
import { addPlantSource } from '../../viewport/plantSources';
import { TypePreview } from '../core/TypePreview';
import type { LapinModule, ToolDef } from '../../platform/module';
import { splitTool } from '../../shell/pulldown';
import { lazyPart } from '../../platform/lazyPart';
import { BedSection } from './BedSection';
import { CropPicker } from './CropPicker';
import { BED_CLASS, LIBRARY_DIALOG, MODULE_ID, pairs, pointsOf, vertexGrips, type Pt } from './garden';
import { corners, GREENHOUSE_CLASS, greenhouseGrips, groupTypes, KIND_LABELS, placedOf, placingRectangle, TYPES_DIALOG, typeName } from './greenhouse';
import { GreenhouseSection } from './GreenhouseSection';
import { BUDGETS, flower, maize, vegetable } from './plants';
import { useCrops, useGarden, useGreenhouseTool, useGreenhouseTypes, type GardenTools } from './state';
import './garden.css';

// The libraries' dialogs, fetched the first time they are opened (platform/lazyPart.tsx).
const CropLibraryDialog = lazyPart(() => import('./CropLibraryDialog').then((m) => m.CropLibraryDialog), { title: 'Crop library' });
const GreenhouseTypesDialog = lazyPart(() => import('./GreenhouseTypesDialog').then((m) => m.GreenhouseTypesDialog), { title: 'Greenhouse types' });

/** The realistic view's kinds of garden plant and where their plants come from (once: a second load keeps the first). */
function registerPlants() {
  addPlantKind('garden-vegetable', { grow: vegetable, budget: BUDGETS['garden-vegetable'], leaves: 'plain', small: true });
  addPlantKind('garden-maize', { grow: maize, budget: BUDGETS['garden-maize'], leaves: 'plain' });
  addPlantKind('garden-flower', { grow: flower, budget: BUDGETS['garden-flower'], leaves: 'plain', small: true, coloured: true });
  try { addPlantSource({ classes: [BED_CLASS], query: 'garden.plantInstances', keepParts: (part) => part === 'soil' }); } catch { /* there already */ }
}
registerPlants();

/** What the tool sows, shown in Properties while it is on. */
function toolCrop(which: keyof Omit<GardenTools, 'planted'>) {
  return function ToolCrop() {
    const { crops } = useCrops();
    const value = useGarden((s) => s[which]);
    return (
      <dl className="fields">
        <dt>Crop</dt><dd><CropPicker crops={crops} value={value} testId={`garden-tool-crop-${which}`} onChange={(k) => useGarden.setState({ [which]: k } as Partial<GardenTools>)} /></dd>
      </dl>
    );
  };
}

const add = (kind: 'bed' | 'row' | 'plot') => async ({ points }: { points: Pt[] }, ctx: { storeyId: string; execute: (c: string, a?: Record<string, unknown>) => Promise<unknown> }) => {
  const s = useGarden.getState();
  await ctx.execute('garden.addBed', { storeyId: ctx.storeyId, kind, points: pairs(points), crop: s[kind], ...(s.planted ? { planted: s.planted } : {}) });
};

const bed = {
  id: 'garden.bed', label: 'Garden bed', icon: Shovel, shortcut: 'GD', tooltip: 'Its outline, sown in rows across it with the crop chosen',
  gesture: { kind: 'polygon' as const, shapes: true }, complete: add('bed'), properties: toolCrop('bed'),
};
const row = {
  id: 'garden.row', label: 'Crop row', icon: Rows3, shortcut: 'GW', tooltip: 'A row of one crop along the path drawn',
  gesture: { kind: 'polyline' as const }, complete: add('row'), properties: toolCrop('row'),
};
const plot = {
  id: 'garden.plot', label: 'Field plot', icon: Wheat, shortcut: 'GF', tooltip: 'A field of a crop in rows: maize, potatoes, wheat',
  gesture: { kind: 'polygon' as const, shapes: true }, complete: add('plot'), properties: toolCrop('plot'),
};
/** The Greenhouse tool's options in Properties: the type it draws, and the engine's preview of it (as the configurator's). */
function GreenhouseToolType() {
  const lang = useLang((s) => s.lang);
  const { types } = useGreenhouseTypes();
  const value = useGreenhouseTool((s) => s.type);
  const type = types.find((c) => c.key === value);
  return (
    <div className="garden-gh-tool">
      <dl className="fields">
        <dt>Type</dt>
        <dd className="garden-gh-type">
          <select value={value} data-testid="garden-tool-greenhouse" onChange={(e) => useGreenhouseTool.setState({ type: e.target.value })}>
            {groupTypes(types, lang).map(([kind, list]) => (
              <optgroup key={kind} label={t(KIND_LABELS[kind])}>{list.map((c) => <option key={c.key} value={c.key} data-no-i18n>{typeName(c, lang)}</option>)}</optgroup>
            ))}
          </select>
          <button type="button" className="icon" title="Greenhouse types…" aria-label="Greenhouse types…" onClick={() => useUi.setState({ dialog: TYPES_DIALOG } as never)}><Settings2 size={14} /></button>
        </dd>
      </dl>
      <p className="muted small">Two points along one long side, then a third on the side it stands (its width). A lean-to's back is the side drawn.</p>
      {type && <div className="garden-gh-tool-preview"><TypePreview typeClass="LapinGreenhouseType" type={{ ...type }} caption={t('Drawn by the engine, as the model builds it: a greenhouse of this type, its own size, cut across its middle.')} /></div>}
    </div>
  );
}

const greenhouse = {
  id: 'garden.greenhouse', label: 'Greenhouse', icon: Warehouse, shortcut: 'GH', tooltip: 'A polytunnel or a greenhouse of the type chosen: two points along a side, a third for its width',
  gesture: { kind: 'threePoints' as const, preview: placingRectangle, hint: 'a long side, then its width' },
  complete: async ({ points }: { points: Pt[] }, ctx: { storeyId: string; execute: (c: string, a?: Record<string, unknown>) => Promise<unknown> }) => {
    await ctx.execute('garden.addGreenhouse', { storeyId: ctx.storeyId, type: useGreenhouseTool.getState().type, points: pairs(points) });
  },
  properties: GreenhouseToolType,
};
const greenhouseTypes = {
  id: 'garden.greenhouseTypes', label: 'Greenhouse types', icon: Settings2, tooltip: 'Polytunnels and greenhouses: Lapin\'s types, indicative, and this project\'s own, with the engine\'s preview',
  run: () => useUi.setState({ dialog: TYPES_DIALOG } as never),
};

const library = {
  id: 'garden.library', label: 'Crop library', icon: BookOpen, tooltip: 'The crops, their spacing and sizes: Lapin\'s, indicative, and this project\'s own',
  run: () => useUi.setState({ dialog: LIBRARY_DIALOG } as never),
};

type Node = { id: string; props: Record<string, unknown>; editable: boolean; type: string };
const kindOf = (n: Node) => (n.props.kind as string) ?? 'bed';

/** Bed, crop row and field plot: the kinds of one planting, under one button (forum topic 439, docs/plan-ui-consolidation.md T1). */
const plantingTools: ToolDef = splitTool('garden.plantingTools', [bed, row, plot]);

const garden: LapinModule = {
  id: MODULE_ID,
  name: 'Garden (experimental)',
  summary: 'Garden beds, crop rows and field plots sown with crops common in Romania, polytunnels and simple greenhouses over them (indicative values, editable), counted and drawn in plan and in 3D. Experimental, non-commercial.',
  tabs: [{ id: 'site', label: 'Site', order: 40, groups: [{ label: 'Garden', tools: [plantingTools, greenhouse], small: [library, greenhouseTypes], after: 'Landscape' }] }],
  propertySections: [
    { id: 'garden.bed', label: 'Garden', classes: [BED_CLASS], component: BedSection, replacesFields: () => true },
    { id: 'garden.greenhouse', label: 'Greenhouse', classes: [GREENHOUSE_CLASS], component: GreenhouseSection, replacesFields: () => true },
  ],
  dialogs: { [LIBRARY_DIALOG]: CropLibraryDialog, [TYPES_DIALOG]: GreenhouseTypesDialog },
  grips: {
    [BED_CLASS]: (n: Node) => vertexGrips(n.id, kindOf(n), pointsOf(n.props, kindOf(n))).map((g) => ({ ...g, kind: 'vertex' as const })),
    // Its ends' middles (its length) and its sides' middles (its width); it turns with Rotate, or by its Rotation in Properties.
    [GREENHOUSE_CLASS]: (n: Node) => greenhouseGrips(n.id, placedOf(n.props)).map((g) => ({ ...g, kind: 'edgeMid' as const })),
  },
  references: {
    [BED_CLASS]: (n: Node) => { const pts = pointsOf(n.props, kindOf(n)); return pts.length >= 2 ? [{ points: pts, closed: kindOf(n) !== 'row', kind: kindOf(n) === 'row' ? 'axis' as const : 'outline' as const }] : []; },
    [GREENHOUSE_CLASS]: (n: Node) => [{ points: corners(placedOf(n.props)), closed: true, kind: 'outline' as const }],
  },
  similar: {
    [BED_CLASS]: (n: Node) => { const k = kindOf(n); const z = (n.props.zones as { crop?: string }[] | undefined)?.[0]?.crop; if (z) useGarden.setState({ [k]: z } as Partial<GardenTools>); },
    [GREENHOUSE_CLASS]: (n: Node) => { if (typeof n.props.type === 'string') useGreenhouseTool.setState({ type: n.props.type }); },
  },
};

export default garden;
