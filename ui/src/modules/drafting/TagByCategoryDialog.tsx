/**
 * Annotate → Tag by category… (forum topic 367, ravk; decision 1189): every element of the ticked categories that the view
 * shows (a plan, a section, an elevation or a saved 3D view: its texts say view, decision 4733), and that has no such tag in
 * it yet, gets one in one undo step, as Revit's Tag by Category: slope tags on the roof planes (and sloping floors and
 * ramps), spot levels on each roof's top and each floor, door and window markers. The tags are ordinary annotations: they move, hide and delete one by one. A plan's roof slope arrows give way to its slope tags.
 * The categories come from the engine (`view.tagCategories`), so a product without architecture offers what it has. Materials
 * (decision 1197) tags each material a plan, a section, an elevation or a saved 3D view (opened as a drawing) shows once.
 * On a plan with regions, Within region keeps it to one (forum topic 635, decision 4784; the selected region first): the categories
 * as the region draws them (its cut, or the other level it shows), tagged only inside its outline.
 */

import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { execute, query } from '../../engine/session';
import { frontView } from '../../viewport/frontView';
import { DialogFooter } from '../../shell/Dialog';
import { RegionScopeSelect, chosenRegion, regionArg } from '../core/regionScope';

interface Category { id: string; label: string }

/** What each category places, for its tooltip. */
const HINTS: Record<string, string> = {
  slopes: 'A slope tag on each roof plane, sloping floor and ramp the plan sees from above; the roofs\' generated arrows go off in this plan',
  levels: 'A spot level on the top of each roof (its ridge) and of each floor the plan sees',
  doors: 'A marker on each door of the plan\'s level',
  windows: 'A marker on each window of the plan\'s level',
  // In-app question #236 (decision 1197): Revit's material tags.
  materials: 'A material tag on each material the view shows (cut, or seen in a section, an elevation or a 3D view), where it shows most: its name in a box',
  // Forum topic 634 (decision 4664): rooms tagged in a section as on plans.
  rooms: 'A tag on each room the section cuts, in the middle of its cut: its name, number and area, as the room tag type says',
};

export function TagByCategoryDialog() {
  const [viewId, setViewId] = useState<string | null>(null);
  const [cats, setCats] = useState<Category[] | null>(null);
  const [ticked, setTicked] = useState<Set<string>>(new Set(['slopes', 'levels', 'rooms']));
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => {
    let live = true;
    void (async () => {
      const id = await frontView();
      if (!live || !id) return;
      setViewId(id);
      const list = await query<Category[]>('view.tagCategories', { viewId: id });
      if (live) setCats(list ?? []);
    })();
    return () => { live = false; };
  }, []);
  const go = async () => {
    if (!viewId) return;
    const categories = (cats ?? []).map((c) => c.id).filter((c) => ticked.has(c));
    const r = await execute('view.tagByCategory', { viewId, categories, ...regionArg(chosenRegion(viewId)) }) as { tagged?: number } | null;
    if (!r) return;
    notify(r.tagged ? 'Tags placed.' : 'Nothing new to tag here.');
    close();
  };
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Tag by category">
      <div className="dialog" data-tag-by-category>
        <header className="dialog-head">
          <span className="panel-title">Tag by category</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          {cats === null ? <p className="muted">…</p> : cats.length === 0 ? <p className="muted">This view has nothing to tag by category: tags by category go on plans, sections, elevations and saved 3D views.</p> : (
            <dl className="fields">
              {cats.map((c) => (
                <div key={c.id} style={{ display: 'contents' }}>
                  <dt title={HINTS[c.id]}>{c.label}</dt>
                  <dd><input type="checkbox" data-tag-category={c.id} checked={ticked.has(c.id)}
                    onChange={(e) => setTicked((s) => { const n = new Set(s); if (e.target.checked) n.add(c.id); else n.delete(c.id); return n; })} /></dd>
                </div>
              ))}
            </dl>
          )}
          {viewId && <RegionScopeSelect viewId={viewId} />}
          <p className="muted small">Every element of the ticked categories that this view shows gets one tag, unless it has one here already. Each tag moves, hides and deletes on its own.</p>
        </div>
        <DialogFooter mode="commit"
          onClose={close}
          primary={{ label: 'Tag', 'data-tag-by-category-go': true, disabled: !cats?.some((c) => ticked.has(c.id)), onClick: () => void go() }} />
      </div>
    </div>
  );
}
