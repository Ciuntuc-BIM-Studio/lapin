import { useEffect, useState } from 'react';
import { HelpCircle } from 'lucide-react';
import { activeStorey, execute, query, useSession } from '../engine/session';
import { useUi } from '../app/store';
import { runCommand } from '../app/commands';
import { formatLevel } from '../engine/unitsStore';
import { planViewIdOf } from '../viewport/storeyPlan';
import { t, useLang } from '../i18n';
import type { NodeDto } from '../engine/protocol';
import { CATEGORY_NAMES } from '../modules/core/VisibilityDialog';

/** A way out of a reason: a command to run, a dialog to open, a tool to start, or a storey's plan to open. */
export interface WhyAction { label: string; command?: string; args?: Record<string, unknown>; dialog?: string; tool?: string; storeyId?: string }
/** One reason `element.why` gives (audit P18): its kind, its phrase with `{…}` filled from `args`, its way out. */
export interface WhyReason { kind: string; text: string; args?: Record<string, unknown>; action?: WhyAction }

/** The view in front as `element.why` names it: the plan or the drawing, the 3D view (its own, or {3D}); '' for a sheet or a table. */
export function whyViewId(nodes: ReadonlyMap<string, NodeDto>): string {
  const ui = useUi.getState();
  if (ui.view === 'plan') {
    const st = ui.storeyId ?? activeStorey()?.id ?? null;
    if (ui.planViewId && (!st || nodes.get(ui.planViewId)?.props.storeyId === st)) return ui.planViewId;
    if (st) return planViewIdOf(nodes, st, null);
  }
  if (ui.view === 'drawing') return ui.drawingViewId ?? '';
  // A sheet, a schedule or another table: no view to say anything of.
  return ui.view === '3d' || !ui.view ? ui.view3dId ?? '3d' : '';
}

/** A reason's phrase in the language chosen, its `{…}` filled in after (a height as a level, a category by its name). */
export function whyText(r: WhyReason, say: (phrase: string) => string = t): string {
  return say(r.text).replace(/\{(\w+)\}/g, (all, key: string) => {
    const v = r.args?.[key];
    if (v == null) return all;
    if (key === 'height' && typeof v === 'number') return formatLevel(v);
    if (key === 'category' && typeof v === 'string') return say(CATEGORY_NAMES[v] ?? v);
    return String(v);
  });
}

/** What a reason's way out does. */
export function runWhyAction(a: WhyAction): void {
  if (a.command) void execute(a.command, a.args ?? {});
  else if (a.dialog) useUi.setState({ dialog: a.dialog });
  else if (a.tool) runCommand(a.tool);
  else if (a.storeyId) useUi.setState({ view: 'plan', storeyId: a.storeyId, planViewId: null });
}

/**
 * "Why is it like this?" in Properties (audit P18): for the element selected, what the engine says makes it look or behave as
 * it does in the view in front (hidden by which rule, cut or not by the plan, a wall end left unjoined, pinned, from a link, a
 * reference, a body not built), each with its one-click way out. Asked again whenever the model or the view changes; derived by
 * the engine on every ask, never kept.
 */
export function WhyLine({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const view = useUi((s) => `${s.view}|${s.storeyId ?? ''}|${s.planViewId ?? ''}|${s.drawingViewId ?? ''}|${s.view3dId ?? ''}`);
  useLang((s) => s.lang);
  const [reasons, setReasons] = useState<WhyReason[]>([]);
  useEffect(() => {
    let live = true;
    void query<{ items?: { id: string; reasons?: WhyReason[] }[] }>('element.why', { ids: [node.id], viewId: whyViewId(nodes) }).then((r) => {
      if (live) setReasons(r?.items?.find((x) => x.id === node.id)?.reasons ?? []);
    });
    return () => { live = false; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [node.id, version, view]);
  return <WhyList reasons={reasons} />;
}

/** The reasons as Properties lists them: nothing when there are none. */
export function WhyList({ reasons }: { reasons: WhyReason[] }) {
  if (!reasons.length) return null;
  return (
    <section className="props-why" data-testid="why-line" aria-label="Why is it like this?">
      <div className="props-why-title"><HelpCircle size={12} /> <span>Why is it like this?</span></div>
      <ul>
        {reasons.map((r, i) => (
          <li key={`${r.kind}-${i}`} data-kind={r.kind}>
            <span data-no-i18n>{whyText(r)}</span>
            {r.action && <button type="button" className="link-button" data-testid={`why-action-${r.kind}`} onClick={() => runWhyAction(r.action!)}>{r.action.label}</button>}
          </li>
        ))}
      </ul>
    </section>
  );
}
