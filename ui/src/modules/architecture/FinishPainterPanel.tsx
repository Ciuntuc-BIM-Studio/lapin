/**
 * The finish painter's panel (forum topic 83): its tools, Whole face, and the palette — the project's surface finishes, its
 * room finishes split into their walls, floor and ceiling, the library's not yet brought in, and a layer of one material
 * with a thickness. Shown over the view while the painter's edit mode is on.
 */

import { Docked } from '../../shell/OverlayDock';
import { parseDecimal } from '../../shell/parseDecimal';
import { useEffect, useState } from 'react';
import { ChevronDown, ChevronRight, CircleCheckBig, Pencil, Plus } from 'lucide-react';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { ofClass } from '../../engine/model';
import { useScope } from '../../platform/scope';
import { activate } from '../../platform/modules';
import { editSurfaceFinish, filterPalette, leavePainter, paintBrush, paintClear, paintEyedropper, paletteQuery, PAINTER, splitLine, splitRect, usePainter, type PainterUseFilter, type PaletteEntry, type PaintFinish } from './finishPainter';

const mm = (layers: { thickness: number }[]) => `${Math.round(layers.reduce((s, l) => s + l.thickness, 0) * 1000 * 10) / 10} mm`;

const sameFinish = (a: PaintFinish | null, e: PaletteEntry) =>
  !!a && (e.library ? a.library && a.name === e.name : !!a.typeId && a.typeId === e.typeId && (a.part ?? null) === (e.part ?? null));

export function FinishPainterPanel() {
  const scope = useScope((s) => s.scope);
  const on = scope?.kind === PAINTER;
  const nodes = useSession((s) => s.nodes);
  const tool = useUi((s) => s.tool);
  const { finish, whole } = usePainter();
  const [palette, setPalette] = useState<PaletteEntry[] | null>(null);
  const [material, setMaterial] = useState('Paint');
  const [thickness, setThickness] = useState('1');
  const [search, setSearch] = useState('');
  const [useFilter, setUseFilter] = useState<PainterUseFilter>('all');
  const [collapsed, setCollapsed] = useState<Record<string, boolean>>({});
  useEffect(() => {
    if (!on) return;
    let live = true;
    void paletteQuery().then((r) => { if (live) setPalette(r ?? []); });
    return () => { live = false; };
  }, [on, nodes]);
  if (!on) return null;
  const materials = ofClass(useSession.getState(), 'IfcMaterial').map((n) => n.name).sort();
  const shown = filterPalette(palette ?? [], search, useFilter);
  const groups: [string, PaletteEntry[]][] = [
    ['Surface finishes', shown.filter((e) => e.kind === 'surface' && !e.library)],
    // A wall type's finish on either side of its core (forum topic 390): a floor's edge rendered as the facade is.
    ['Wall finishes', shown.filter((e) => e.kind === 'wall')],
    ['Room finishes', shown.filter((e) => e.kind === 'room')],
    ['Library', shown.filter((e) => e.library)],
  ];
  const toggleGroup = (title: string) => setCollapsed((c) => ({ ...c, [title]: !c[title] }));
  const own = () => {
    const t = parseDecimal(thickness, { min: 0 });
    if (!material.trim() || t === null) return;
    usePainter.setState({ finish: { name: `${material.trim()} ${t} mm`, layers: [{ material: material.trim(), thickness: t / 1000 }] } });
    activate(paintBrush);
  };
  const tools = [paintBrush, splitRect, splitLine, paintEyedropper, paintClear];
  return (
    <Docked at="bl" order={5}>
      <div data-overlay="finish-painter" className="sel-card finish-painter" role="region" aria-label="Finish painter" data-testid="finish-painter">
        <div className="row between">
          <b>Finish painter</b>
          <button type="button" className="btn small" data-testid="finish-painter-done" title="Leave the finish painter (Esc)" onClick={leavePainter}><CircleCheckBig size={12} />Done</button>
        </div>
        <div className="row wrap finish-painter-tools">
          {tools.map((t) => {
            const Icon = t.icon;
            return (
              <button key={t.id} type="button" className={`icon${tool === t.id ? ' on' : ''}`} data-testid={t.id} title={t.label} aria-label={t.label} onClick={() => activate(t)}>
                <Icon size={16} />
              </button>
            );
          })}
        </div>
        <label className="row small" title="The brush and Clear take the whole face, not the region under the cursor">
          <input type="checkbox" checked={whole} onChange={(e) => usePainter.setState({ whole: e.target.checked })} />Whole face
        </label>
        <p className="muted small">{finish ? <>Painting with <b data-no-i18n>{finish.name}</b></> : 'Choose a finish, then click a face'}</p>
        <div className="row" style={{ gap: 4 }}>
          <input className="input small grow" value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Filter finishes…" aria-label="Filter finishes" data-testid="finish-painter-search" />
          {/* A surface finish of one's own (architecture.createSurfaceFinishType): beside the filter, so the panel grows no taller. */}
          <button type="button" className="icon" data-testid="finish-new" title="New surface finish…: one of your own, its name, what it is for and its layers from the face out, kept in the project" aria-label="New surface finish…" onClick={() => void editSurfaceFinish()}><Plus size={14} /></button>
        </div>
        <div className="catalog-kinds" role="tablist" aria-label="Finish use">
          {([['all', 'All'], ['walls', 'Walls'], ['floors', 'Floors'], ['ceilings', 'Ceilings']] as const).map(([id, label]) => (
            <button key={id} type="button" role="tab" aria-selected={useFilter === id} className={`kind-chip${useFilter === id ? ' on' : ''}`} onClick={() => setUseFilter(id)}>{label}</button>
          ))}
        </div>
        {!palette && <p className="muted small">Reading the palette…</p>}
        {palette && groups.every(([, list]) => list.length === 0) && <p className="muted small">No matching finishes.</p>}
        {groups.filter(([, list]) => list.length > 0).map(([title, list]) => {
          const isCollapsed = !!collapsed[title];
          return (
            <div key={title} className="part-section">
              <button type="button" className="part-title row between" style={{ width: '100%', background: 'none', border: 0, padding: 0, cursor: 'pointer' }} onClick={() => toggleGroup(title)}>
                <span className="row" style={{ gap: 4 }}>{isCollapsed ? <ChevronRight size={12} /> : <ChevronDown size={12} />}{title}</span>
                <span className="muted small" data-no-i18n>{list.length}</span>
              </button>
              {!isCollapsed && (
                <ul className="part-list">
                  {list.map((e) => (
                    <li key={e.key} className={sameFinish(finish, e) ? 'on' : ''}>
                      <button type="button" className="link" data-palette={e.name}
                        onClick={() => { usePainter.setState({ finish: { name: e.name, typeId: e.typeId, part: e.part, library: e.library } }); if (tool !== paintBrush.id) activate(paintBrush); }}>
                        <span data-no-i18n>{e.name}</span>
                      </button>
                      <span className="muted small" title={e.layers.map((l) => `${l.material} ${Math.round(l.thickness * 10000) / 10} mm`).join(' + ')}>{mm(e.layers)}</span>
                      {e.kind === 'surface' && !e.library && e.typeId && (
                        <button type="button" className="icon mini" data-testid="finish-edit" title="Change this finish: its name, what it is for and its layers (what it painted follows)" aria-label="Change this finish"
                          onClick={() => void editSurfaceFinish(e)}><Pencil size={11} /></button>
                      )}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          );
        })}
        <div className="part-section">
          <div className="part-title">A material</div>
          <div className="row finish-painter-own">
            <input className="input small" list="finish-painter-materials" value={material} onChange={(e) => setMaterial(e.target.value)} aria-label="Material" />
            <input className="input small num" value={thickness} onChange={(e) => setThickness(e.target.value)} aria-label="Thickness (mm)" title="Thickness (mm)" style={{ width: 56 }} />
            <button type="button" className="btn small" onClick={own}>Paint with it</button>
          </div>
          <datalist id="finish-painter-materials">{materials.map((m) => <option key={m} value={m} />)}</datalist>
        </div>
      </div>
    </Docked>
  );
}
