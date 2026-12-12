/**
 * The Quad's panel (in-app idea #296): four quadrants at the cursor for the selection. Properties (type, name, level and a few
 * key fields, editable) and Edit (the commands that change it) above; Recent and Selection below. Esc, a click elsewhere, the
 * window losing focus or resizing close it; a command closes it as it runs. See quad.ts.
 */

import { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import { bindingText } from '../app/commands';
import { placeMenu, openContextMenu } from './ContextMenu';
import { FieldRow } from './PropertiesPanel';
import { commitRename, useRenameReadOnly } from './NameEdit';
import {
  builtInEdits, classLabel, closeQuad, fromMenuItems, levelName, noteRecent, preferredFields, quadFields, readRecent, recentCommands,
  selectedNodes, selectionCommands, useQuad, type QuadCommand,
} from './quad';

function Item({ c, onRun }: { c: QuadCommand; onRun: (c: QuadCommand) => void }) {
  return (
    <button type="button" role="menuitem" className="quad-item" disabled={c.disabled} aria-haspopup={c.submenu ? 'menu' : undefined} onClick={(e) => {
      if (c.submenu) { const r = e.currentTarget.getBoundingClientRect(); closeQuad(); openContextMenu(r.right, r.top, c.submenu); return; }
      onRun(c);
    }}>
      <span>{c.label}</span>
      {c.shortcut ? <span className="quad-keys" data-no-i18n="">{c.shortcut}</span> : c.submenu ? <span className="quad-keys">▸</span> : null}
    </button>
  );
}

export function QuadPanel() {
  const { at, items } = useQuad();
  const ref = useRef<HTMLDivElement>(null);
  const [pos, setPos] = useState<{ x: number; y: number } | null>(null);
  useUi((s) => s.selected);
  const nodes = useSession((s) => s.nodes);
  const info = useSession((s) => s.info);
  const readOnly = useRenameReadOnly();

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
    const ctx = { node, selected, nodes };
    const builtIn = builtInEdits(ctx);
    const known = new Set(builtIn.map((c) => c.label));
    // The context menu's own entries, those the built-in edits do not already say.
    const menu = fromMenuItems(items).filter((c) => !known.has(c.label));
    const sel = selectionCommands();
    const selKnown = new Set(sel.map((c) => c.label));
    const edit = [...builtIn, ...menu.filter((c) => !selKnown.has(c.label))];
    const cls = info?.nodeTypes.find((t) => t.type === node.type);
    const fields = selected.every((n) => n.type === node.type) && node.editable ? quadFields(cls?.fields ?? [], node, preferredFields(ctx)) : [];
    return { edit, sel, fields, recent: recentCommands(readRecent(), [...edit, ...sel]) };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [at, items, node, selected.length, nodes, info]);

  if (!at || !node || !model) return null;
  const run = (c: QuadCommand) => { noteRecent(c.id); closeQuad(); c.run(); };
  const many = selected.length > 1;
  const level = levelName(node, nodes);
  const openKeys = bindingText('app.quad').split(', ')[0];

  return (
    <div ref={ref} className="quad" role="dialog" aria-label="Quad" data-testid="quad" style={{ left: (pos ?? at).x, top: (pos ?? at).y, visibility: pos ? 'visible' : 'hidden' }}
      onContextMenu={(e) => e.preventDefault()}>
      <section className="quad-q quad-props" aria-label="Properties">
        <h5>{many ? <>Several elements <span data-no-i18n="">({selected.length})</span></> : classLabel(node.type, info?.nodeTypes)}</h5>
        {!many && (
          <dl className="quad-fields">
            <dt>Name</dt>
            <dd>{node.editable && !readOnly
              ? <input className="cell" data-testid="quad-name" defaultValue={node.name} key={node.id} data-no-i18n=""
                onBlur={(e) => commitRename(node.id, node.name, e.target.value)}
                onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
              : <span data-no-i18n="">{node.name}</span>}</dd>
            {level && <><dt>Level</dt><dd data-no-i18n="">{level}</dd></>}
            {model.fields.map((f) => <FieldRow key={f.key} node={node} field={f} />)}
          </dl>
        )}
        {many && model.fields.length > 0 && <dl className="quad-fields">{model.fields.map((f) => <FieldRow key={f.key} node={node} field={f} />)}</dl>}
      </section>
      <section className="quad-q" aria-label="Edit">
        <h5>Edit</h5>
        {model.edit.map((c) => <Item key={c.id} c={c} onRun={run} />)}
      </section>
      <section className="quad-q" aria-label="Recent">
        <h5>Recent</h5>
        {model.recent.length ? model.recent.map((c) => <Item key={c.id} c={c} onRun={run} />) : <p className="muted small">Commands you use here come back in this list.</p>}
      </section>
      <section className="quad-q" aria-label="Selection">
        <h5>Selection</h5>
        {model.sel.length ? model.sel.map((c) => <Item key={c.id} c={c} onRun={run} />) : <p className="muted small">Nothing more to do with this selection.</p>}
        {openKeys && <p className="muted small quad-foot">Open or close the Quad with <kbd data-no-i18n="">{openKeys}</kbd></p>}
      </section>
    </div>
  );
}
