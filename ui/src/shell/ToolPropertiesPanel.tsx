/**
 * Tool Properties tab (forum #122): opens automatically when a tool with settings is chosen
 * and restores the previous tab when the tool finishes. Shows what the new element will be: the tool's own
 * properties panel (its type, its values), else its type picker. The tool's options (reference line, height,
 * line/arc…) stay in the command line's bar only, never shown twice (the user's choice, 16.11.2026).
 */

import { Settings2 } from 'lucide-react';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import { findTool, typesOf } from '../platform/modules';
import type { ToolDef } from '../platform/module';
import { typeKey, useToolDefault } from '../app/toolDefaults';
import { UseForNew } from './UseForNew';
import { NO_TYPE } from '../app/noType';

export function ToolPropertiesPanel() {
  useSession((s) => s.nodes);
  const toolId = useUi((s) => s.tool);
  useUi((s) => [s.wallTypeId, s.doorTypeId, s.windowTypeId, s.slabTypeId, s.stairTypeId, s.rampTypeId, s.ceilingTypeId, s.skirtingTypeId, s.curtainTypeId, s.memberTypeId, s.joistTypeId].join());
  const tool = findTool(toolId);
  if (!tool) {
    return (
      <aside className="panel props" aria-label="Tool Properties">
        <div className="panel-body" data-testid="tool-properties-panel">
          <p className="muted small">Pick a tool to see its settings here.</p>
        </div>
      </aside>
    );
  }
  const Props = tool.properties;
  // The same panel as Properties (aside.props), so the new element's fields look and are found the same way.
  return (
    <aside className="panel props" aria-label="Tool Properties">
    <div className="panel-body tool-properties" data-testid="tool-properties-panel">
      <div className="row between" style={{ marginBottom: 8 }}>
        <span className="row" style={{ gap: 6 }}>
          <tool.icon size={15} />
          <b>{tool.label}</b>
        </span>
        {tool.shortcut && <span className="muted small" data-no-i18n>{tool.shortcut}</span>}
      </div>
      {Props ? <Props /> : tool.typed && (
        <div className="part-section">
          <div className="part-title">Type</div>
          <ToolTypePicker tool={tool} testId="tool-props-type" />
        </div>
      )}
    </div>
    </aside>
  );
}

/**
 * A typed tool's type, chosen before the first click, and its Edit types… button: the one picker Tool Properties and the
 * Info bar (shell/InfoBar.tsx) both show, so a type chosen in one is the other's at once (the tool's own state).
 */
export function ToolTypePicker({ tool, testId }: { tool: ToolDef; testId?: string }) {
  useSession((s) => s.nodes);
  const typed = tool.typed;
  const kept = useToolDefault(typeKey(typed?.cls ?? ''));
  if (!typed) return null;
  const types = typesOf(tool);
  // No type (walls and floors, forum chat, Akani 18.12.2026): offered after the types; its layer is set in Tool Properties.
  const none = !!typed.noType && typed.get() === NO_TYPE;
  const currentType = none ? NO_TYPE : typed.get() ?? pickedForNew(types, kept) ?? types[0]?.id ?? '';
  return (
    <div className="row" style={{ gap: 4 }}>
      <select className="input small grow" value={currentType} onChange={(e) => typed.set(e.target.value || null)} data-testid={testId}>
        {types.length === 0 && <option value="">Default</option>}
        {types.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
        {typed.noType && <option value={NO_TYPE}>No type</option>}
      </select>
      {!none && <UseForNew field={typeKey(typed.cls)} value={currentType || null} compact testId={testId ? `${testId}-use-for-new` : undefined} />}
      {typed.dialog && (
        <button type="button" className="icon" title="Edit types…" aria-label="Edit types…" onClick={() => useUi.setState({ dialog: typed.dialog! })}>
          <Settings2 size={14} />
        </button>
      )}
    </div>
  );
}

/** The project's type for new elements (audit P13) when it is one of the tool's types. */
export const pickedForNew = (types: readonly { id: string }[], kept: string | null): string | null => (kept && types.some((t) => t.id === kept) ? kept : null);
