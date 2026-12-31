/**
 * A DXF into the view in front, as Lapin's own drafting: the file's units (or
 * a guess from its extents), where its origin lands, a turn, whether the view
 * mirrors it (a section or elevation looking towards −X or −Y does, so what
 * the file drew from the left still reads from the left), an extra factor,
 * which layers, and whether texts, hatches and dimensions come along. Into a
 * plan, a drawing in map coordinates (a cadastral plan in Stereo 70) is laid by
 * them, through the project's survey point (Manage → Location).
 */

import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { dxfFile } from '../../engine/files';
import { execute, useSession } from '../../engine/session';
import { proposedLayers, readDxfInfo, sizeInMetres, type LapinDxfInfo, surfaceCounts, surfacesTo, terrainSummary, unitFactor, unitsReading, type DxfTerrain, type DxfUnitsInfo, type SurfacesTo } from './dxfInfo';
import { tp } from '../../viewport/cad/prompts';
import { hasModule } from '../../platform/brand';
import { frontView } from '../../viewport/frontView';
import { zoomHost } from '../../viewport/zoom';
import { openConvertLayers } from './convert/convert';
import { recallLayer, rememberLayers } from '../core/tables/tableModel';
import { shortNumber } from '../../platform/vec';
import { askGeo, type GeoCheck } from '../../shell/geoConfirm';

interface Info {
  version: string;
  /** DXF, or DWG: read by Lapin's DWG reader into the same drawing (docs/dxf-import.md, DWG), with its release ("2018"). */
  format?: 'DXF' | 'DWG';
  release?: string | null;
  /** What a DWG holds that its reader leaves out, and the way round it (saved as DXF). */
  leftOutNote?: string | null;
  units: DxfUnitsInfo;
  extents: { min: number[]; max: number[] } | null;
  counts: Record<string, number>;
  unsupported: Record<string, number>;
  layers: { name: string; color: string; visible: boolean; locked: boolean; count: number; lineType: string }[];
  blocks: number;
  view: { kind: string; scale: number; flip: boolean } | null;
  /** Whether the drawing looks like map coordinates, and whether the project is tied to the map. */
  map?: { likely: boolean; units?: string; georeferenced: boolean; crs: string | null; geo?: GeoCheck };
  /** A file Lapin wrote (decision 1523): its profile, map, proposed conversions, elements by GlobalId; null: not one. */
  lapin?: LapinDxfInfo | null;
}

/** The 3D faces and meshes brought into the model: the DXF entities read, the faces made, the references they became. */
interface Surfaces { faces3d: number; meshes: number; faces: number; triangles: number; elements: number; terrains?: DxfTerrain[] }

interface Result { file: string; entities: number; shapes: number; hatches: number; texts: number; dimensions: number; symbols?: number; instances?: number; surfaces?: Surfaces; notes?: string[]; layers: string[]; patterns: string[]; skipped: Record<string, number>; units: string; unitsGuessed: boolean; flipped: boolean }
const UNITS = [['auto', 'as the file says'], ['mm', 'millimetres'], ['cm', 'centimetres'], ['m', 'metres'], ['in', 'inches'], ['ft', 'feet']];

export function ImportDxfDialog() {
  const file = dxfFile.current;
  // File → Link DXF… (decision 2400): the same questions, linked onto the level's plan instead of imported.
  const xref = file?.mode === 'xref';
  const nodes = useSession((s) => s.nodes);
  const [viewId, setViewId] = useState<string | null>(null);
  const [info, setInfo] = useState<Info | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [detail, setDetail] = useState<string | null>(null);
  const [units, setUnits] = useState('auto');
  const [at, setAt] = useState({ x: '0', y: '0' });
  const [rotation, setRotation] = useState('0');
  const [flip, setFlip] = useState<'auto' | 'yes' | 'no'>('auto');
  const [scale, setScale] = useState('1');
  const [texts, setTexts] = useState(true);
  // How its texts are sized (in-app report #377): as the file has them (annotative on paper, the others in the model), or all one way.
  const [textSize, setTextSize] = useState<'file' | 'paper' | 'model'>('file');
  const [hatches, setHatches] = useState(true);
  const [surfaces, setSurfaces] = useState(true);
  // Where they go (decision 960): references (the default) or each layer's a terrain, asked each import.
  const [surfacesAs, setSurfacesAs] = useState<SurfacesTo>('proxy');
  const [dimensions, setDimensions] = useState('native');
  const [joinDimensions, setJoinDimensions] = useState(true);
  const [link, setLink] = useState(false);
  const [blocks, setBlocks] = useState(false);
  const [convertAfter, setConvertAfter] = useState(false);
  const [place, setPlace] = useState<'origin' | 'map'>('origin');
  const [off, setOff] = useState<Set<string>>(new Set());
  const [busy, setBusy] = useState(false);
  const close = () => { dxfFile.current = null; useUi.setState({ dialog: null }); };

  useEffect(() => {
    if (!file) return;
    let alive = true;
    void (async () => {
      const id = await frontView();
      if (!alive) return;
      if (!id || id === '3d') { setProblem(xref ? 'Open a level\'s floor plan to link onto.' : 'Open a plan, a section or an elevation to import into.'); return; }
      setViewId(id);
      // Its answer or why there is none: never left on "Reading the file…" (forum topic 217).
      const r = await readDxfInfo<Info>(file, id);
      if (!alive) return;
      if ('problem' in r) { setProblem(r.problem); setDetail(r.detail ?? null); return; }
      if (xref && r.info.view && r.info.view.kind !== 'plan') { setProblem('Open a level\'s floor plan to link onto.'); return; }
      setInfo(r.info);
      // A Lapin file whose layers imply conversions (decision 1523): Convert layers… offered after the import, filled with them.
      if ((r.info as Info).lapin?.proposals.length) setConvertAfter(true);
      if (r.info.map?.likely && r.info.view?.kind === 'plan') setPlace('map');
    })().catch((e: unknown) => { if (alive) setProblem(e instanceof Error ? e.message : String(e)); });
    return () => { alive = false; };
  }, [file]);

  // How long the reading has gone on, past a few seconds: a big drawing takes a while, and should not look stuck.
  const [seconds, setSeconds] = useState(0);
  const reading = Boolean(file) && !problem && !info;
  useEffect(() => {
    if (!reading) return;
    const started = Date.now();
    const timer = setInterval(() => setSeconds(Math.floor((Date.now() - started) / 1000)), 1000);
    return () => { clearInterval(timer); setSeconds(0); };
  }, [reading]);

  if (!file) return null;
  const view = viewId ? nodes.get(viewId) : undefined;
  const byMap = place === 'map' && info?.view?.kind === 'plan';
  const willFlip = !byMap && (flip === 'auto' ? Boolean(info?.view?.flip) : flip === 'yes');
  const found = surfaceCounts(info?.counts ?? {});
  const extent = info?.extents ? `${shortNumber(info.extents.max[0] - info.extents.min[0])} × ${shortNumber(info.extents.max[1] - info.extents.min[1])} units` : null;
  const linkXref = async () => {
    if (!viewId || busy || !file) return;
    setBusy(true);
    try {
      // By the map's coordinates, the drawing's system said or chosen first, as the import asks (decision 4912); a project not
      // tied to the map is asked nothing here (the engine says to tie it first), nor a link placed by its origin.
      const geo = byMap && info?.map?.georeferenced ? await askGeo(info.map.geo) : {};
      if (!geo) { setBusy(false); return; }
      const { mode: _mode, ...source } = file;
      const r = await execute('drafting.linkDxf', {
        ...source, viewId,
        units: units === 'auto' ? 'auto' : units,
        at: [Number(at.x.replace(',', '.')) / 1000 || 0, Number(at.y.replace(',', '.')) / 1000 || 0],
        rotation: Number(rotation.replace(',', '.')) || 0,
        scale: Number(scale.replace(',', '.')) || 1,
        layersOff: [...off], ...(byMap ? { map: true, ...geo } : {}),
      }) as { file: string; entities: number; segments: number; units: string } | null;
      if (r) notify(tp('Linked {0} ({1}): {2} objects shown read-only; nothing was added to the project.', r.file, r.units, String(r.entities)));
      close();
      setTimeout(() => zoomHost()?.fitAll(), 400);
    } catch (e) {
      notify(e instanceof Error ? e.message : String(e));
      setBusy(false);
    }
  };
  const run = async () => {
    if (xref) return linkXref();
    if (!viewId || busy) return;
    setBusy(true);
    try {
      // By the map's coordinates, the drawing's system said or chosen first, as the Site tab's imports ask (forum topic 645): a DXF names none.
      const geo = byMap ? await askGeo(info?.map?.geo) : {};
      if (!geo) { setBusy(false); return; }
      const layers = info ? info.layers.map((l) => l.name).filter((n) => !off.has(n)) : undefined;
      const r = await execute('drafting.importDxf', {
        ...file, viewId,
        units: units === 'auto' ? 'auto' : units,
        at: [Number(at.x.replace(',', '.')) / 1000 || 0, Number(at.y.replace(',', '.')) / 1000 || 0],
        rotation: Number(rotation.replace(',', '.')) || 0,
        ...(flip === 'auto' ? {} : { flip: flip === 'yes' }),
        scale: Number(scale.replace(',', '.')) || 1,
        ...(layers && off.size ? { layers } : {}),
        texts, ...(texts && textSize !== 'file' ? { textSize } : {}), hatches, surfaces, ...(surfaces && surfacesTo(surfacesAs, link, hasModule('civil')) === 'terrain' ? { surfacesTo: 'terrain' } : {}), dimensions, joinDimensions, link, ...(blocks ? { blocks: 'symbols' } : {}), ...(byMap ? { map: true, ...geo } : {}),
      }) as Result | null;
      if (r) {
        const parts = [r.shapes ? `${r.shapes} shapes` : '', r.hatches ? `${r.hatches} hatches` : '', r.texts ? `${r.texts} texts` : '', r.dimensions ? `${r.dimensions} dimensions` : '', r.symbols ? `${r.symbols} symbols` : '', r.instances ? `${r.instances} block instances` : '', r.surfaces?.elements ? `${r.surfaces.faces} 3D faces in ${r.surfaces.elements} model elements` : '', terrainSummary(r.surfaces?.terrains)].filter(Boolean);
        const skipped = Object.entries(r.skipped ?? {});
        notify(`Imported ${r.file} (${r.units}${r.flipped ? ', mirrored' : ''}): ${parts.join(', ') || 'nothing'}${r.layers.length ? `; ${r.layers.length} new layers` : ''}${r.patterns.length ? `; patterns ${r.patterns.join(', ')}` : ''}.${skipped.length ? ` Left out: ${skipped.map(([k, n]) => `${n} ${k}`).join(', ')}.` : ''}`);
        // What Lapin does not read (ACIS solids), said on its own so it can be read and translated.
        for (const note of r.notes ?? []) notify(note);
      }
      close();
      // The layers offered for conversion to walls, columns, bars… (Convert layers…), when asked.
      if (convertAfter && viewId) {
        if (info?.lapin?.proposals.length) rememberLayers(proposedLayers(info.lapin, recallLayer));
        openConvertLayers(viewId);
      }
      // The drawing framed: a map's lies far from where the plan was looking.
      setTimeout(() => zoomHost()?.fitAll(), 250);
    } catch (e) {
      notify(e instanceof Error ? e.message : String(e));
      setBusy(false);
    }
  };
  // A DWG goes through the same dialog, named for what was picked.
  const dwg = /\.dwg$/i.test(file.name);
  const title = xref ? (dwg ? 'Link DWG' : 'Link DXF') : dwg ? 'Import DWG' : 'Import DXF';
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label={title} onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">{title} · {file.name}</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {problem && <p className="muted" role="alert" data-field="dxf-problem">{problem}</p>}
          {problem && detail && <p className="muted small" data-field="dxf-problem-detail">{detail}</p>}
          {reading && <p className="muted" data-field="dxf-reading"><span>Reading the file…</span>{seconds >= 3 && <span className="small"> {seconds} s</span>}</p>}
          {info && (
            <>
              <dl className="fields">
                <dt>{xref ? 'Onto' : 'Into'}</dt><dd>{view ? `${view.name} (${info.view?.kind ?? 'view'}, 1:${info.view?.scale ?? 100})` : '…'}</dd>
                <dt>File</dt><dd className="muted small" data-field="dxf-file">{info.format === 'DWG' ? `DWG${info.release ? ` ${info.release}` : ''} (${info.version})` : info.version || 'DXF'}{extent ? ` · ${extent}` : ''}{info.blocks ? ` · ${info.blocks} blocks` : ''}</dd>
                {info.view?.kind === 'plan' && (
                  <>
                    <dt title="By the map's coordinates: the file's x and y are eastings and northings (a cadastral plan in Stereo 70), laid through the project's survey point and its angle to true north (Manage → Location)">Placed</dt>
                    <dd>
                      <select value={place} onChange={(e) => setPlace(e.target.value as 'origin' | 'map')} aria-label="Placed">
                        <option value="origin">by its origin</option>
                        <option value="map">by the map's coordinates</option>
                      </select>
                    </dd>
                  </>
                )}
                <dt>Units</dt>
                <dd>
                  <select value={units} onChange={(e) => setUnits(e.target.value)}>
                    {UNITS.map(([v, l]) => <option key={v} value={v}>{v === 'auto' ? (byMap ? (info.map?.units && info.map.units !== 'm' ? `${info.map.units} (map coordinates)` : 'metres (map coordinates)') : tp(unitsReading(info.units).phrase, ...unitsReading(info.units).args)) : l}</option>)}
                  </select>
                </dd>
                {/* The drawing's size in the units chosen (decision 998, stage 3): a wrong unit shows before importing. */}
                {!byMap && sizeInMetres(info.extents, unitFactor(units, info.units), shortNumber) && <>
                  <dt title="The drawing's size in the units chosen: change them if it is far from what was drawn">Size</dt>
                  <dd className="muted small" data-field="dxf-size">{sizeInMetres(info.extents, unitFactor(units, info.units), shortNumber)}</dd>
                </>}
                {!byMap && <>
                  <dt title="Where the drawing's origin lands, in the view (mm)">Origin at</dt>
                  <dd className="pair"><input className="num" value={at.x} onChange={(e) => setAt({ ...at, x: e.target.value })} /><input className="num" value={at.y} onChange={(e) => setAt({ ...at, y: e.target.value })} /><span className="muted"> mm</span></dd>
                  <dt>Rotation</dt><dd className="pair"><input className="num" value={rotation} onChange={(e) => setRotation(e.target.value)} /><span className="muted"> °</span></dd>
                  <dt>Scale factor</dt><dd className="pair"><input className="num" value={scale} onChange={(e) => setScale(e.target.value)} /></dd>
                </>}
                {!xref && info.view && info.view.kind !== 'plan' && (
                  <>
                    <dt title="A section or elevation looking towards −X or −Y mirrors the drawing about its y axis, so what the file drew from the left still reads from the left">Mirror</dt>
                    <dd>
                      <select value={flip} onChange={(e) => setFlip(e.target.value as 'auto' | 'yes' | 'no')}>
                        <option value="auto">by the view: {info.view.flip ? 'mirrored' : 'as drawn'}</option>
                        <option value="yes">mirrored</option>
                        <option value="no">as drawn</option>
                      </select>
                    </dd>
                  </>
                )}
                {!xref && <>
                <dt>Bring</dt>
                <dd className="pair">
                  <label><input type="checkbox" checked={texts} onChange={(e) => setTexts(e.target.checked)} /> texts</label>
                  <label><input type="checkbox" checked={hatches} onChange={(e) => setHatches(e.target.checked)} /> hatches</label>
                </dd>
                {texts && <>
                  <dt title="In the model, a text grows and shrinks with the drawing when the view's scale changes; on the paper (annotative), it keeps its printed height at any scale">Text size</dt>
                  <dd>
                    <select data-field="dxf-text-size" value={textSize} onChange={(e) => setTextSize(e.target.value as 'file' | 'paper' | 'model')}>
                      <option value="file">as in the file (annotative on the paper, the others in the model)</option>
                      <option value="model">all in the model</option>
                      <option value="paper">all on the paper (annotative)</option>
                    </select>
                  </dd>
                </>}
                {(found.faces3d > 0 || found.meshes > 0) && <>
                  <dt title="3DFACE, polyface and polygon meshes and MESH entities, as references in the model on the view's storey: one per layer for the 3D faces, one per mesh while there are few; selected, moved, hidden, seen in 3D and in schedules, in the layer's colour">3D surfaces</dt>
                  <dd className="pair" data-field="dxf-surfaces">
                    {found.faces3d > 0 && <span>{`3D faces: ${found.faces3d}`}</span>}
                    {found.meshes > 0 && <span>{`Meshes: ${found.meshes}`}</span>}
                    <label><input type="checkbox" data-field="dxf-surfaces-on" checked={surfaces} onChange={(e) => setSurfaces(e.target.checked)} /> into the model</label>
                    {hasModule('civil') && (
                      <select data-field="dxf-surfaces-to" aria-label="3D surfaces" disabled={!surfaces || link} value={link ? 'proxy' : surfacesAs} onChange={(e) => setSurfacesAs(e.target.value as SurfacesTo)}
                        title="Where the 3D surfaces go: references in the model, or a terrain for each layer (its triangles kept as the terrain's TIN when they are a ground's surface, else triangulated from their corners; a terrain already in the project is left as it is)">
                        <option value="proxy">Model reference (proxy)</option>
                        <option value="terrain">Terrain</option>
                      </select>
                    )}
                  </dd>
                </>}
                {info.blocks > 0 && <>
                  <dt title="Each block of the file becomes a symbol of the project, each insert an instance placed, turned and turned over as it was; without: the blocks are exploded into lines">Blocks</dt>
                  <dd>
                    <label><input type="checkbox" data-field="dxf-blocks" checked={blocks} onChange={(e) => setBlocks(e.target.checked)} /> keep as symbols</label>
                    {blocks && (found.faces3d > 0 || found.meshes > 0) && <span className="muted small" data-field="dxf-blocks-surfaces"> 3D surfaces inside blocks kept as symbols are left out: a symbol is 2D.</span>}
                  </dd>
                </>}
                {info.lapin && <>
                  <dt title="Lapin wrote this file: Convert layers… is filled from its layer map, and its elements' GlobalIds are kept on the drafting">Made by Lapin</dt>
                  <dd data-field="dxf-lapin">
                    {info.lapin.profile ? <span>{tp('profile {0}, layer map {1}', info.lapin.profile, info.lapin.map ?? '?')}</span>
                      : info.lapin.map ? <span>{tp('layer map {0}', info.lapin.map)}</span> : null}
                    {info.lapin.elements.length > 0 && <div className="muted small">{tp('{0} elements of this project, found by their GlobalIds (nothing in the model changes)', String(info.lapin.elements.length))}</div>}
                    {info.lapin.otherElements > 0 && <div className="muted small">{tp('{0} elements of another project', String(info.lapin.otherElements))}</div>}
                    {info.lapin.proposals.length > 0 && <div className="muted small" data-field="dxf-lapin-proposals">{tp('Convert layers… proposes: {0}', info.lapin.proposals.map((p) => `${p.layer} → ${p.converter}`).join(', '))}</div>}
                    {info.lapin.types.length > 0 && <div className="muted small">{tp("{0} blocks match the project's types: {1}", String(info.lapin.types.length), info.lapin.types.map((t) => t.type).join(', '))}</div>}
                  </dd>
                </>}
                <dt title="Opens Convert layers… after the import: A-WALL to walls, A-COLS to columns, steel layers to bars">Then</dt>
                <dd><label><input type="checkbox" data-field="dxf-convert" checked={convertAfter} onChange={(e) => setConvertAfter(e.target.checked)} /> convert its layers to elements…</label></dd>
                <dt title="Read-only, managed under Manage → Links: shown or hidden, halftone, unlinked, converted to native, read again from its file">As a link</dt>
                <dd><label><input type="checkbox" checked={link} onChange={(e) => setLink(e.target.checked)} /> read-only, kept with the file</label></dd>
                <dt>Dimensions</dt>
                <dd>
                  <select value={dimensions} onChange={(e) => setDimensions(e.target.value)}>
                    <option value="native">as Lapin dimensions (linear, aligned); the rest as lines</option>
                    <option value="geometry">as the lines and texts drawn</option>
                    <option value="skip">left out</option>
                  </select>
                </dd>
                {dimensions === 'native' && <>
                  <dt title="AutoCAD's continued dimensions (one per segment) on one dimension line, each starting where another ends, become one string of points, edited as one object">Continued</dt>
                  <dd><label><input type="checkbox" checked={joinDimensions} onChange={(e) => setJoinDimensions(e.target.checked)} /> joined into strings</label></dd>
                </>}
                </>}
              </dl>
              {xref && <p className="muted small" data-field="dxf-xref-note">Linked, not imported: the file stays where it is and is never changed. The plan draws it and snaps to it; Manage → Links places it, turns its layers off, reads it again or imports it.</p>}
              <p className="muted small">{byMap ? (info.map?.georeferenced ? `Laid by the project's map coordinates${info.map.crs ? ` (${info.map.crs})` : ''}.` : xref ? 'The project is not tied to the map yet: tie it first (Manage → Location), or place the drawing by its origin.' : 'The project is not tied to the map yet: the drawing ties it, its survey point on the drawing\'s lower-left corner (Manage → Location).') : willFlip ? 'The drawing will be mirrored for this view.' : 'The drawing keeps its orientation.'} {Object.keys(info.unsupported).length ? `Not brought in: ${Object.entries(info.unsupported).map(([k, n]) => `${n} ${k.toLowerCase()}`).join(', ')}.` : ''}</p>
              {info.leftOutNote && <p className="muted small" data-field="dxf-dwg-left-out">{info.leftOutNote}</p>}
              <table className="layer-table dxf-layers">
                <thead><tr><th>{xref ? 'Shown' : 'Import'}</th><th data-i18n-ctx="cad">Layer</th><th>Colour</th><th>Line</th><th>Shown</th><th>Entities</th></tr></thead>
                <tbody>
                  {info.layers.map((l) => (
                    <tr key={l.name}>
                      <td><input type="checkbox" checked={!off.has(l.name)} onChange={(e) => { const next = new Set(off); if (e.target.checked) next.delete(l.name); else next.add(l.name); setOff(next); }} /></td>
                      <td>{l.name}</td>
                      <td><span className="swatch" style={{ background: l.color }} /> {l.color}</td>
                      <td>{l.lineType}</td>
                      <td>{l.visible ? 'yes' : 'hidden'}</td>
                      <td className="num">{l.count}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </>
          )}
        </div>
        <DialogFooter mode="commit"
          onClose={close}
          primary={{ label: xref ? (busy ? 'Linking…' : 'Link') : busy ? 'Importing…' : 'Import', disabled: !info || !viewId || busy, onClick: () => void run() }} />
      </div>
    </div>
  );
}
