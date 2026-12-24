/**
 * More species (docs/plan-plant-providers.md S5, decision 3471): the catalogues extensions add to the planting library
 * (viewport/plantCatalogues.ts), searched by name or Latin name, filtered by region and kind; a species chosen is copied into
 * the planting (its own copy with the catalogue's tag), so the project never needs the extension for its plans and quantities.
 */

import { useMemo, useState } from 'react';
import { X } from 'lucide-react';
import { execute, useSession } from '../../engine/session';
import { notify, useUi } from '../../app/store';
import { phrase } from '../../shell/prompts';
import { usePlantPicker } from './plantPicker';
import { searchCatalogue, speciesCopy, useCatalogues, type CatalogueSpecies, type PlantCatalogue } from '../../viewport/plantCatalogues';

const LIMIT = 200;

export function PlantCatalogueDialog() {
  const close = () => useUi.setState({ dialog: null });
  const catalogues = useCatalogues((s) => s.list);
  const planting = usePlantPicker((s) => s.planting);
  const node = useSession((s) => (planting ? s.nodes.get(planting) : undefined));
  const [which, setWhich] = useState(0);
  const [text, setText] = useState('');
  const [region, setRegion] = useState('');
  const [kind, setKind] = useState('');
  const cat: PlantCatalogue | undefined = catalogues[Math.min(which, catalogues.length - 1)];
  const regions = useMemo(() => { try { return cat?.regions?.() ?? []; } catch { return []; } }, [cat]);
  const kinds = useMemo(() => { try { return cat?.kinds?.() ?? []; } catch { return []; } }, [cat]);
  const found = useMemo(() => (cat ? searchCatalogue(cat, { text: text.trim(), region: region || null, kind: kind || null, limit: LIMIT }) : []), [cat, text, region, kind]);
  const add = (s: CatalogueSpecies) => {
    if (!cat || !node) return;
    const now = Array.isArray(node.props.species) ? (node.props.species as unknown[]) : [];
    void execute('civil.updatePlanting', { id: node.id, species: [...now, speciesCopy(cat, s)] });
    notify(phrase('{name} added to the planting.', { name: s.name }));
  };
  return (
    <div className="dialog-backdrop" onMouseDown={(e) => { if (e.target === e.currentTarget) close(); }}>
      <div className="dialog wide plant-catalogue" role="dialog" aria-label="More species" data-testid="plant-catalogue" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">More species</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body plant-catalogue-body">
          {!cat ? <p className="muted">No extension adds species to the planting library.</p> : (
            <>
              <div className="plant-catalogue-filters">
                {catalogues.length > 1 && (
                  <select value={which} onChange={(e) => setWhich(Number(e.target.value))} aria-label="Catalogue">
                    {catalogues.map((c, i) => <option key={c.id} value={i} data-no-i18n>{c.name}</option>)}
                  </select>
                )}
                <input type="search" placeholder="Name or Latin name" value={text} onChange={(e) => setText(e.target.value)} autoFocus data-testid="plant-catalogue-search" />
                <select value={region} onChange={(e) => setRegion(e.target.value)} aria-label="Region">
                  <option value="">Any region</option>
                  {regions.map((r) => <option key={r} value={r} data-no-i18n>{r}</option>)}
                </select>
                <select value={kind} onChange={(e) => setKind(e.target.value)} aria-label="Kind">
                  <option value="">Any kind</option>
                  {kinds.map((k) => <option key={k} value={k} data-no-i18n>{k}</option>)}
                </select>
              </div>
              <div className="plant-catalogue-list">
                {!found.length && <p className="muted">No species found.</p>}
                <table className="panel-grid">
                  <tbody>
                    {found.map((s) => (
                      <tr key={s.ref}>
                        <td><span className="swatch" style={{ background: s.color }} /> <span data-no-i18n>{s.name}</span> {s.latin && <i className="muted small" data-no-i18n>{s.latin}</i>}</td>
                        <td className="muted small" data-no-i18n>{s.kind ?? s.type}</td>
                        <td className="muted small" data-no-i18n>{Math.round(s.height * 10) / 10} m · ⌀ {Math.round(s.crown * 10) / 10} m</td>
                        <td className="muted small" data-no-i18n>{(s.regions ?? []).slice(0, 4).join(', ')}</td>
                        <td><button type="button" className="btn small" disabled={!node} onClick={() => add(s)} data-species={s.ref}>Add</button></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <p className="muted small">A species added is copied into this project: plans, sections and quantities keep it without the extension, and the 3D view draws it with Lapin's own plants when the extension is not there.</p>
            </>
          )}
        </div>
      </div>
    </div>
  );
}
