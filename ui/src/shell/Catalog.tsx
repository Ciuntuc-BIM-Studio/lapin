/**
 * The Library (decision 263; called Catalog before the Parts editor, decision 1068), the browser's third tab: the project's types
 * for each tool that places typed elements (walls, doors, windows, floors…),
 * each drawn small (its layers, its elevation, its profile) with what it is
 * in a few words. A click makes it the tool's type and starts the tool; a
 * card dragged onto a quick slot puts the tool with that type there.
 */

import { useState } from 'react';
import { Copy, Settings2 } from 'lucide-react';
import { useUi } from '../app/store';
import { execute, useSession } from '../engine/session';
import { openContextMenu } from './ContextMenu';
import { openTypeDialog } from './typeToEdit';
import { slotOf, TOOL_DRAG } from '../app/hotbar';
import { activate, allTools, typesOf } from '../platform/modules';
import type { ToolDef } from '../platform/module';
import { CatalogLibrary } from './CatalogLibrary';
import { extraCatalogKinds } from './catalogKinds';

const KIND_KEY = 'lapin.catalog.kind';

/** One tool per type class, the shortest name standing for it (Wall, not Curved wall), in the tools' order. */
export function catalogKinds(tools: ToolDef[] = allTools()): ToolDef[] {
  const by = new Map<string, ToolDef>();
  for (const t of tools) {
    if (!t.typed) continue;
    const had = by.get(t.typed.cls);
    if (!had || t.label.length < had.label.length) by.set(t.typed.cls, t);
  }
  return [...by.values()];
}

const MODE_KEY = 'lapin.catalog.mode';

/** The Library: the project's types for the tools, or what the libraries can add (Lapin's, this computer's, the firm's, the extensions'). */
export function Catalog() {
  const [mode, setMode] = useState<'project' | 'libraries'>(() => { try { return localStorage.getItem(MODE_KEY) === 'libraries' ? 'libraries' : 'project'; } catch { return 'project'; } });
  const pick = (m: 'project' | 'libraries') => { setMode(m); try { localStorage.setItem(MODE_KEY, m); } catch { /* a convenience only */ } };
  return (
    <>
      <div className="catalog-kinds mode" role="tablist" aria-label="Library source">
        <button type="button" role="tab" aria-selected={mode === 'project'} className={`kind-chip${mode === 'project' ? ' on' : ''}`} data-mode="project" onClick={() => pick('project')}>In the project</button>
        <button type="button" role="tab" aria-selected={mode === 'libraries'} className={`kind-chip${mode === 'libraries' ? ' on' : ''}`} data-mode="libraries" onClick={() => pick('libraries')}>From the libraries</button>
      </div>
      {mode === 'project' ? <ProjectCatalog /> : <CatalogLibrary />}
    </>
  );
}

function ProjectCatalog() {
  useSession((s) => s.nodes);
  useUi((s) => [s.wallTypeId, s.doorTypeId, s.windowTypeId, s.slabTypeId, s.stairTypeId, s.rampTypeId, s.ceilingTypeId, s.skirtingTypeId, s.curtainTypeId, s.memberTypeId, s.joistTypeId].join());
  const kinds = catalogKinds();
  const extras = extraCatalogKinds();
  const [kindId, setKindId] = useState<string | null>(() => { try { return localStorage.getItem(KIND_KEY); } catch { return null; } });
  const pick = (id: string) => { setKindId(id); try { localStorage.setItem(KIND_KEY, id); } catch { /* a convenience only */ } };
  const extra = extras.find((k) => k.id === kindId);
  const tool = extra ? undefined : kinds.find((k) => k.id === kindId) ?? kinds[0];
  if (!tool?.typed && !extra && !extras.length) return <p className="muted small pad">This edition places no typed elements.</p>;
  // A module's own kind (the parts) lists itself under the same chips.
  if (!tool?.typed) {
    const own = extra ?? extras[0]!;
    return (
      <div className="catalog" data-testid="catalog">
        <div className="catalog-kinds" role="tablist" aria-label="Library">
          {kinds.map((k) => <button type="button" key={k.id} role="tab" aria-selected={false} className="kind-chip" data-kind={k.id} onClick={() => pick(k.id)}>{k.label}</button>)}
          {extras.map((k) => <button type="button" key={k.id} role="tab" aria-selected={k.id === own.id} className={`kind-chip${k.id === own.id ? ' on' : ''}`} data-kind={k.id} onClick={() => pick(k.id)}>{k.label}</button>)}
        </div>
        <own.Component />
      </div>
    );
  }
  const typed = tool.typed;
  const types = typesOf(tool);
  const current = typed.get() ?? types[0]?.id ?? null;
  const nodes = useSession.getState().nodes;
  const Thumb = typed.thumb;
  // A card's right-click: its type in the type editor, or a copy of it (the same copy as the editor's Duplicate).
  const cardMenu = (e: React.MouseEvent, id: string) => openContextMenu(e.clientX, e.clientY, [
    ...(typed.dialog ? [{ label: 'Edit type…', icon: <Settings2 size={13} />, onSelect: () => openTypeDialog(typed.dialog!, id) }] : []),
    { label: 'Duplicate', icon: <Copy size={13} />, onSelect: () => void execute('types.duplicate', { id }) },
  ]);
  return (
    <div className="catalog" data-testid="catalog">
      <div className="catalog-kinds" role="tablist" aria-label="Library">
        {kinds.map((k) => (
          <button type="button" key={k.id} role="tab" aria-selected={k.id === tool.id} className={`kind-chip${k.id === tool.id ? ' on' : ''}`} data-kind={k.id} onClick={() => pick(k.id)}>{k.label}</button>
        ))}
        {extras.map((k) => <button type="button" key={k.id} role="tab" aria-selected={false} className="kind-chip" data-kind={k.id} onClick={() => pick(k.id)}>{k.label}</button>)}
        {typed.dialog && <button type="button" className="kind-chip catalog-edit" data-testid="catalog-edit-types" title="Edit the types of this kind" onClick={() => useUi.setState({ dialog: typed.dialog! })}><Settings2 size={12} /> Edit types…</button>}
      </div>
      {types.length === 0 && <p className="muted small pad">No types yet: the first is made as you place one.</p>}
      <div className="catalog-cards">
        {types.map((x) => {
          const node = nodes.get(x.id)!;
          const about = typed.about?.(node);
          return (
            <button type="button" key={x.id} className={`catalog-card${x.id === current ? ' on' : ''}`} data-type={x.name}
              title={`${tool.label} · ${x.name}`} draggable
              onDragStart={(e) => { e.dataTransfer.setData(TOOL_DRAG, slotOf(tool.id, x.name)); e.dataTransfer.effectAllowed = 'copy'; }}
              onClick={() => { typed.set(x.id); activate(tool); }}
              onContextMenu={(e) => { e.preventDefault(); cardMenu(e, x.id); }}>
              <span className="catalog-thumb">{Thumb ? <Thumb type={node} /> : <tool.icon size={26} strokeWidth={1.3} />}</span>
              <span className="catalog-text">
                <span className="catalog-name" data-no-i18n>{x.name}</span>
                {about && <span className="muted small" data-no-i18n>{about}</span>}
              </span>
            </button>
          );
        })}
      </div>
      <p className="muted small pad">A click places it; drag a card onto a quick slot to keep it there.</p>
    </div>
  );
}
