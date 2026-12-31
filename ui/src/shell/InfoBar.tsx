/**
 * The Info bar (docs/plan-archicad-interface.md, A2): a part of the optional Info bar layout (app/layoutStyle.ts), a band
 * under the ribbon that shows and edits what the active tool will make, or the selection's main fields, in one place.
 * It keeps no rules of its own: the tool's type is the same picker as Tool Properties (ToolTypePicker), its method, line and
 * height are the tool's own bar (the `options` the command line shows), and a selection's fields are the selection card's
 * (mainFields, FieldRow). Following darlie's point in forum topic 539, the command line stays the place of a command's
 * follow-up options: the bar repeats its prompt, read-only, and never replaces it. Folds to one line; kept per user.
 */

import { ChevronDown, ChevronUp, TerminalSquare } from 'lucide-react';
import { useShallow } from 'zustand/react/shallow';
import { useUi } from '../app/store';
import { setLayoutStyle, useLayoutStyle } from '../app/layoutStyle';
import { useSession } from '../engine/session';
import { findTool, useToolTick } from '../platform/modules';
import { findCommand, useCad } from '../viewport/cad/session';
import { FieldRow } from './PropertiesPanel';
import { ToolTypePicker } from './ToolPropertiesPanel';
import { mainFields } from './mainFields';
import { selectionTag } from './selectionTag';
import { t } from '../i18n';
import { toolHint } from './ViewportHud';
import { localPrompt } from '../viewport/cad/prompts';

/** How many of the selection's main fields the bar shows (the card shows the first three of the same list). */
export const INFO_BAR_FIELDS = 5;

/** What the bar is about now: a tool, a command-line command, a selection, or nothing. */
export type InfoSubject = { kind: 'tool'; id: string } | { kind: 'command'; name: string } | { kind: 'selection'; id: string } | { kind: 'none' };

/** The active tool first (it is what the next click makes), then a command the command line runs, then the selection. */
export function infoSubject(s: { tool: string | null; command: string | null; selection: string | null }): InfoSubject {
  if (s.tool) return { kind: 'tool', id: s.tool };
  if (s.command) return { kind: 'command', name: s.command };
  if (s.selection) return { kind: 'selection', id: s.selection };
  return { kind: 'none' };
}

/** The command line's prompt as it shows it now (a command's step, else the tool's hint), or null. */
export function promptOf(s: { command: string | null; step: { prompt: string } | null; hint: string | null }): string | null {
  if (s.step && s.command) return `${s.command}: ${localPrompt(s.step.prompt)}`;
  return s.hint;
}

/** What the bar reads from the stores, given as is for a picture drawn apart (the tests). */
export interface InfoBarLook { folded: boolean; tool: string | null; selection: string | null; command: string | null; step: { prompt: string } | null }

export function InfoBar({ look }: { look?: InfoBarLook } = {}) {
  const keptFolded = useLayoutStyle((s) => s.infoBarFolded);
  const ui = useUi(useShallow((s) => ({ tool: s.tool, selection: s.selection })));
  const cad = useCad(useShallow((s) => ({ command: s.command, step: s.step })));
  useToolTick((s) => s.n); // the tool's hint follows Space (a wall's line)
  const { folded, tool, selection, command, step } = look ?? { folded: keptFolded, ...ui, ...cad };
  const subject = infoSubject({ tool, command, selection });
  const prompt = promptOf({ command, step, hint: toolHint(tool) });
  const fold = () => setLayoutStyle({ infoBarFolded: !folded });
  return (
    <div className={`info-bar${folded ? ' folded' : ''}`} role="region" aria-label="Info bar" data-testid="info-bar">
      <button type="button" className="icon mini info-bar-fold" data-action="info-bar-fold" aria-expanded={!folded}
        title={folded ? 'Show the Info bar' : 'Fold the Info bar to one line'} aria-label={folded ? 'Show the Info bar' : 'Fold the Info bar to one line'} onClick={fold}>{folded ? <ChevronDown size={13} /> : <ChevronUp size={13} />}</button>
      {subject.kind === 'tool' ? <ToolInfo id={subject.id} folded={folded} />
        : subject.kind === 'command' ? <CommandInfo name={subject.name} folded={folded} />
        : subject.kind === 'selection' ? <SelectionInfo id={subject.id} folded={folded} />
        : <span className="muted small">Pick a tool or select an element: its settings show here.</span>}
      <span className="grow" />
      {prompt && (
        <span className="info-bar-prompt muted small" data-testid="info-bar-prompt" title="The command line asks the same: type an option's letter or a value there">
          <TerminalSquare size={12} aria-hidden="true" /> <span>{prompt}</span>
        </span>
      )}
    </div>
  );
}

/** A tool: its name, its type and what the type is, and the tool's own bar (methods, the line it draws on, its height…). */
function ToolInfo({ id, folded }: { id: string; folded: boolean }) {
  useSession((s) => s.nodes);
  useUi((s) => [s.wallTypeId, s.doorTypeId, s.windowTypeId, s.slabTypeId, s.stairTypeId, s.rampTypeId, s.ceilingTypeId, s.skirtingTypeId, s.curtainTypeId, s.memberTypeId, s.joistTypeId].join());
  const tool = findTool(id);
  if (!tool) return null;
  const typeId = tool.typed ? tool.typed.get() : null;
  const type = typeId ? useSession.getState().nodes.get(typeId) : undefined;
  const about = type && tool.typed?.about ? tool.typed.about(type) : null;
  const Options = tool.options;
  return (
    <>
      <span className="info-bar-what"><tool.icon size={14} /> <b>{tool.label}</b></span>
      {!folded && tool.typed && <span className="info-bar-type"><ToolTypePicker tool={tool} testId="info-bar-type" /></span>}
      {!folded && about && <span className="muted small" data-no-i18n>{about}</span>}
      {!folded && Options && <span className="info-bar-options"><Options /></span>}
    </>
  );
}

/** A command the command line runs (LINE, MOVE): its name and its own bar, as under the view. */
function CommandInfo({ name, folded }: { name: string; folded: boolean }) {
  const Options = findCommand(name)?.options;
  return (
    <>
      <span className="info-bar-what"><b data-no-i18n>{name}</b></span>
      {!folded && Options && <span className="info-bar-options"><Options /></span>}
    </>
  );
}

/** The selection: its class, its name, how many, and its main fields, edited as in Properties (one change for all of them). */
function SelectionInfo({ id, folded }: { id: string; folded: boolean }) {
  const node = useSession((s) => s.nodes.get(id));
  const info = useSession((s) => s.info);
  const selected = useUi((s) => s.selected);
  const count = selected.length;
  const nodes = useSession((s) => s.nodes);
  if (!node) return null;
  const tag = selectionTag(selected.map((i) => { const n = nodes.get(i); return n ? info?.nodeTypes.find((c) => c.type === n.type)?.label ?? n.type : ''; }).filter(Boolean));
  const cls = info?.nodeTypes.find((c) => c.type === node.type);
  const fields = node.editable ? mainFields(cls?.fields, node.props, INFO_BAR_FIELDS) : [];
  return (
    <>
      <span className="info-bar-what">
        {tag.kind === 'mixed' ? <b data-no-i18n>{count} {t('elements')}</b> : <><b data-i18n-ctx="class">{cls?.label ?? node.type}</b>{count > 1 && <span className="muted" data-no-i18n> · {count}</span>}</>}
        <span className="muted small" data-no-i18n> {node.name}</span>
      </span>
      {!folded && fields.length > 0 && <dl className="fields info-bar-fields">{fields.map((f) => <FieldRow key={f.key} node={node} field={f} />)}</dl>}
    </>
  );
}
