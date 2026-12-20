/**
 * The Quad's panel (in-app idea #296): four quadrants at the cursor for the selection. Properties (type, name, level and a few
 * key fields, editable) and Edit (the commands that change it) above; Recent and Selection below. Esc, a click elsewhere, the
 * window losing focus or resizing close it; a command closes it as it runs. See quad.ts.
 */

import { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useUi } from '../app/store';
import { usePrefs } from '../app/prefs';
import { startCommand } from '../viewport/cad/session';
import { VOCABULARY } from '../viewport/cad/vocabulary';
import { addedFor, addedId, arrange, countsFor, hiddenByLevel, hoverLevel, quadClass, type QuadShown } from './quadSets';
import { noteQuadSeen, noteQuadUse, useQuadSettings, useQuadUser } from './quadStore';
import { sheetEdits } from './quadSheet';
import { useSession } from '../engine/session';
import { bindingText } from '../app/commands';
import { placeMenu, openContextMenu } from './ContextMenu';
import { FieldRow } from './PropertiesPanel';
import { commitRename, useRenameReadOnly } from './NameEdit';
import {
  builtInEdits, classLabel, closeQuad, fromMenuItems, levelName, noteRecent, preferredFields, quadFields, readRecent, recentCommands,
  selectedNodes, selectionCommands, takesModify, useQuad, type QuadCommand,
} from './quad';

function Item({ c, onRun }: { c: QuadCommand; onRun: (c: QuadCommand) => void }) {
  return (
    <button type="button" role="menuitem" className="quad-item" data-command={c.id} disabled={c.disabled} aria-haspopup={c.submenu ? 'menu' : undefined} onClick={(e) => {
      if (c.submenu) { const r = e.currentTarget.getBoundingClientRect(); closeQuad(); openContextMenu(r.right, r.top, c.submenu); return; }
      onRun(c);
    }}>
      <span>{c.label}</span>
      {c.shortcut ? <span className="quad-keys" data-no-i18n="">{c.shortcut}</span> : c.submenu ? <span className="quad-keys">▸</span> : null}
    </button>
  );
}

export function QuadPanel() {
  const { at, items, place } = useQuad();
  const ref = useRef<HTMLDivElement>(null);
  const [pos, setPos] = useState<{ x: number; y: number } | null>(null);
  useUi((s) => s.selected);
  const nodes = useSession((s) => s.nodes);
  const info = useSession((s) => s.info);
  const readOnly = useRenameReadOnly();
  const hoverLevels = usePrefs((p) => p.quadHoverLevels);
  const learn = usePrefs((p) => p.quadLearn);
  const { settings } = useQuadSettings();
  const counts = useQuadUser((u) => u.counts);
  const [level, setLevel] = useState<QuadShown>(1);
  const insideSince = useRef<number | null>(null);

  // The hover levels: the Quad opens at the first level and widens as the pointer stays or hovers over it; it never narrows again.
  useEffect(() => {
    setLevel(1);
    insideSince.current = null;
    if (!at || !hoverLevels) return;
    const opened = Date.now();
    const tick = window.setInterval(() => {
      const now = Date.now();
      const l = hoverLevel(now - opened, insideSince.current == null ? 0 : now - insideSince.current);
      setLevel((cur) => (l > cur ? l : cur));
      if (l === 3) window.clearInterval(tick);
    }, 80);
    return () => window.clearInterval(tick);
  }, [at, hoverLevels]);

  useLayoutEffect(() => {
    const el = ref.current;
    if (!at || !el) { setPos(null); return; }
    setPos(placeMenu(at, { w: el.offsetWidth, h: el.offsetHeight }, { w: window.innerWidth, h: window.innerHeight }));
  }, [at, items]);

  useEffect(() => {
    if (!at) return;
    const away = (e: PointerEvent) => { if (!ref.current?.contains(e.target as Node)) closeQuad(); };
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); closeQuad(); } };
    window.addEventListener('pointerdown', away, true);
    window.addEventListener('keydown', key, true);
    window.addEventListener('blur', closeQuad);
    window.addEventListener('resize', closeQuad);
    return () => {
      window.removeEventListener('pointerdown', away, true);
      window.removeEventListener('keydown', key, true);
      window.removeEventListener('blur', closeQuad);
      window.removeEventListener('resize', closeQuad);
    };
  }, [at]);

  const selected = at ? selectedNodes() : [];
  const node = selected[selected.length - 1];
  const model = useMemo(() => {
    if (!at || !node) return null;
    const ctx = { node, selected, nodes, place };
    // A view on a sheet or the sheet itself: their own commands instead of the modify ones (quadSheet.ts).
    const builtIn = [...builtInEdits(ctx), ...sheetEdits(ctx)];
    const known = new Set(builtIn.map((c) => c.label));
    // The context menu's own entries, those the built-in edits do not already say.
    const menu = fromMenuItems(items).filter((c) => !known.has(c.label));
    const sel = takesModify(ctx) ? selectionCommands() : [];
    const selKnown = new Set(sel.map((c) => c.label));
    const edit = [...builtIn, ...menu.filter((c) => !selKnown.has(c.label))];
    // The vocabulary's commands the user added for this class (the Quad editor).
    const added = addedFor(settings, quadClass(node, place)).flatMap((a) => {
      const w = VOCABULARY.find((v) => v.command === a.command);
      return w ? [{ tab: a.tab, c: { id: addedId(a.command), label: w.label, disabled: false, run: () => void startCommand(a.command) } as QuadCommand }] : [];
    });
    for (const a of added) (a.tab === 'edit' ? edit : sel).push(a.c);
    const cls = info?.nodeTypes.find((t) => t.type === node.type);
    const fields = !place && selected.every((n) => n.type === node.type) && node.editable ? quadFields(cls?.fields ?? [], node, preferredFields(ctx)) : [];
    return { edit, sel, fields, recent: recentCommands(readRecent(), [...edit, ...sel]) };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [at, items, place, node, selected.length, nodes, info, settings]);

  // The class the sets are told by: an annotation by its kind, a view on a sheet as such (quadSets.ts `quadClass`).
  const type = node ? quadClass(node, place) : '';
  useEffect(() => {
    if (model && type) noteQuadSeen(type, [...model.edit.map((c) => ({ id: c.id, label: c.label, tab: 'edit' as const })), ...model.sel.map((c) => ({ id: c.id, label: c.label, tab: 'selection' as const }))]);
  }, [model, type]);

  if (!at || !node || !model) return null;
  const run = (c: QuadCommand) => { noteRecent(c.id); if (learn) noteQuadUse(type, c.id); closeQuad(); c.run(); };
  // Without the levels every command not hidden shows, as the Quad always did.
  const upTo: QuadShown | 'all' = hoverLevels ? level : 'all';
  const own = learn ? countsFor(counts, type) : null;
  const edit = arrange(model.edit, 'edit', type, settings, upTo, own);
  const sel = arrange(model.sel, 'selection', type, settings, upTo, own);
  const more = hoverLevels && level < 3 && (hiddenByLevel(model.edit, 'edit', type, settings, level) + hiddenByLevel(model.sel, 'selection', type, settings, level) > 0 || level < 2);
  const showRecent = !hoverLevels || level >= 2;
  const showSel = !hoverLevels || sel.length > 0 || level >= 3;
  const many = !place && selected.length > 1;
  const placed = place ? nodes.get(place.viewId) : undefined;
  const storey = levelName(node, nodes);
  const openKeys = bindingText('app.quad').split(', ')[0];

  return (
    <div ref={ref} className="quad" role="dialog" aria-label="Quad" data-testid="quad" style={{ left: (pos ?? at).x, top: (pos ?? at).y, visibility: pos ? 'visible' : 'hidden' }}
      onContextMenu={(e) => e.preventDefault()} data-level={hoverLevels ? level : undefined}
      onPointerMove={() => { if (insideSince.current == null) insideSince.current = Date.now(); }} onPointerLeave={() => { insideSince.current = null; }}>
      <section className="quad-q quad-props" aria-label="Properties">
        <h5>{many ? <>Several elements <span data-no-i18n="">({selected.length})</span></> : classLabel(type, info?.nodeTypes)}</h5>
        {place && (
          <dl className="quad-fields" data-testid="quad-place">
            <dt>View</dt><dd data-no-i18n="">{placed?.name ?? (place.viewId.startsWith('plan:') ? nodes.get(place.viewId.slice(5))?.name ?? '' : '')}</dd>
            {!place.content && <><dt>Scale</dt><dd data-no-i18n="">1:{place.scale}</dd></>}
            <dt>Sheet</dt><dd data-no-i18n="">{[node.props.number, node.name].filter(Boolean).join(' · ')}</dd>
          </dl>
        )}
        {!many && !place && (
          <dl className="quad-fields">
            <dt>Name</dt>
            <dd>{node.editable && !readOnly
              ? <input className="cell" data-testid="quad-name" defaultValue={node.name} key={node.id} data-no-i18n=""
                onBlur={(e) => commitRename(node.id, node.name, e.target.value)}
                onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
              : <span data-no-i18n="">{node.name}</span>}</dd>
            {storey && <><dt>Level</dt><dd data-no-i18n="">{storey}</dd></>}
            {model.fields.map((f) => <FieldRow key={f.key} node={node} field={f} />)}
          </dl>
        )}
        {many && model.fields.length > 0 && <dl className="quad-fields">{model.fields.map((f) => <FieldRow key={f.key} node={node} field={f} />)}</dl>}
      </section>
      <section className="quad-q" aria-label="Edit">
        <h5>Edit</h5>
        {edit.map((c) => <Item key={c.id} c={c} onRun={run} />)}
      </section>
      {showRecent && <section className="quad-q" aria-label="Recent">
        <h5>Recent</h5>
        {model.recent.length ? model.recent.map((c) => <Item key={c.id} c={c} onRun={run} />) : <p className="muted small">Commands you use here come back in this list.</p>}
      </section>}
      {showSel && <section className="quad-q" aria-label="Selection">
        <h5>Selection</h5>
        {sel.length ? sel.map((c) => <Item key={c.id} c={c} onRun={run} />) : <p className="muted small">Nothing more to do with this selection.</p>}
        {openKeys && <p className="muted small quad-foot">Open or close the Quad with <kbd data-no-i18n="">{openKeys}</kbd></p>}
      </section>}
      {more && <button type="button" className="quad-item quad-more" data-testid="quad-more" onClick={() => setLevel((l) => (l < 3 ? ((l + 1) as QuadShown) : l))}>More…</button>}
    </div>
  );
}
