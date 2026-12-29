/**
 * A part of an element picked at the Select menu's part level (forum topic 643): a steel connection's plate, bolt or anchor,
 * a roof's timber member, a panel. Read-only: its name, material, property set and quantities as IFC writes them on the
 * part's own element (`core.partInfo`); the element owns it, so a change is made on the element (Select the element). One thing
 * is set here: the part's material (forum topic 660: a lamp's bulb given a material that lights), kept on the element
 * (`element.setPartMaterial`, one undo step), its body as its file had it.
 */

import { useEffect, useState } from 'react';
import { ArrowUp, Focus } from 'lucide-react';
import { select } from '../app/store';
import { execute, query, useSession } from '../engine/session';
import { MaterialPicker } from '../modules/core/MaterialPicker';
import type { NodeDto } from '../engine/protocol';
import { isolateIds } from '../viewport/temporary';
import { t } from '../i18n';

export interface PartInfo {
  key: string;
  name: string;
  material?: string | null;
  propertySet?: string | null;
  properties: { name: string; value: string }[];
  measures: { name: string; value: number; kind: string }[];
  quantities: { name: string; quantities: { name: string; value: number; kind: string }[] }[];
  volume?: number | null;
}

/** A measure as the panel shows it: lengths in mm, areas in m², volumes in m³, masses in kg, counts as they are. */
export function measureText(value: number, kind: string): string {
  switch (kind) {
    case 'length': return `${Math.round(value * 1000)} mm`;
    case 'area': return `${value.toFixed(3)} m²`;
    // A bolt's few cubic centimetres would read 0.0000 m³.
    case 'volume': return Math.abs(value) < 0.001 ? `${(value * 1e6).toFixed(1)} cm³` : `${value.toFixed(4)} m³`;
    case 'weight': case 'mass': return `${value.toFixed(2)} kg`;
    default: return String(Math.round(value * 1000) / 1000);
  }
}

export function PartPanel({ owner, partKey }: { owner: NodeDto; partKey: string }) {
  // A part's material is the material's id, or its name when it is none of the project's.
  const nodes = useSession((s) => s.nodes);
  const [info, setInfo] = useState<PartInfo | null | undefined>(undefined);
  useEffect(() => {
    let live = true;
    setInfo(undefined);
    void query<PartInfo>('core.partInfo', { id: owner.id, key: partKey }).then((x) => { if (live) setInfo(x); });
    return () => { live = false; };
  }, [owner.id, partKey, owner.props.materialsByPart]);
  const given = (owner.props.materialsByPart as Record<string, string> | undefined)?.[partKey] ?? null;
  const setMaterial = (id: string | null) => void execute('element.setPartMaterial', { id: owner.id, key: partKey, material: id });
  return (
    <aside className="panel props" aria-label="Properties" data-testid="part-panel">
      <h2><span data-no-i18n>{info?.name ?? partKey}</span></h2>
      <p className="muted pad">{t('A part of')} <span data-no-i18n>{owner.name || owner.type}</span> · {t('read-only: change it on the element')}</p>
      {info === null && <p className="muted pad">{t('This part has no data of its own.')}</p>}
      {info && (
        <dl className="fields pad" data-testid="part-panel-fields">
          <dt title={t('The material of this part alone: a lamp\'s bulb in a material that lights. The element\'s body stays as it was.')}>{t('Material')}</dt>
          <dd data-testid="part-material">
            <MaterialPicker byId value={info.material && nodes.get(info.material) ? info.material : ''} allowEmpty placeholder={info.material && !nodes.get(info.material) ? info.material : '—'}
              onChange={(id) => setMaterial(id || null)} />
            {given && <button type="button" className="btn compact" onClick={() => setMaterial(null)} data-testid="part-material-reset">{t('Its own')}</button>}
          </dd>
          {info.properties.map((p) => <span key={`p:${p.name}`} style={{ display: 'contents' }}><dt data-no-i18n>{p.name}</dt><dd data-no-i18n>{p.value}</dd></span>)}
          {info.measures.map((m) => <span key={`m:${m.name}`} style={{ display: 'contents' }}><dt data-no-i18n>{m.name}</dt><dd data-no-i18n>{measureText(m.value, m.kind)}</dd></span>)}
          {info.quantities.flatMap((set) => set.quantities.map((q) => <span key={`q:${set.name}:${q.name}`} style={{ display: 'contents' }}><dt data-no-i18n>{q.name}</dt><dd data-no-i18n>{measureText(q.value, q.kind)}</dd></span>))}
          {info.volume != null && info.volume > 0 && <><dt>{t('Volume')}</dt><dd data-no-i18n>{measureText(info.volume, 'volume')}</dd></>}
          {info.propertySet && <><dt>{t('Property set')}</dt><dd data-no-i18n>{info.propertySet}</dd></>}
        </dl>
      )}
      <div className="pad"><button type="button" className="btn" data-testid="part-panel-owner" onClick={() => select(owner.id)}><ArrowUp size={14} />{t('Select the element')}</button></div>
      <div className="pad"><button type="button" className="btn" onClick={() => isolateIds([owner.id])}><Focus size={14} />{t('Isolate the element')}</button></div>
    </aside>
  );
}
