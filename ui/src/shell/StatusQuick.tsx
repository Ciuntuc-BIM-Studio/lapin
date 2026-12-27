/**
 * Quick controls at the right of the status bar (forum topic 439, T6 of docs/plan-ui-consolidation.md): the drafting layers and
 * the graphic overrides of the view in front, each a pill with its current value that opens a small popover to switch. They
 * run the same commands as the Layers dialog, View settings and Visibility / Graphics (one undo step each) and read the same
 * data, so nothing is kept twice. Each is shown or hidden in View → Interface… (Status bar). Design options are not here: the
 * project has none yet.
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import { Layers, Lock, SlidersHorizontal } from 'lucide-react';
import { useShallow } from 'zustand/react/shallow';
import { useUi } from '../app/store';
import { activeStorey, execute, query, useSession } from '../engine/session';
import { useCad } from '../viewport/cad/session';
import { useLayerCombos, useLayers } from '../viewport/cad/layers';
import { frontView } from '../viewport/frontView';
import { storeyPlanView } from '../viewport/storeyPlan';
import { useViewStyles } from '../modules/core/viewStyles';
import { graphicsGroups, graphicsValue, layerItems, layersValue, ownGraphicsCount, peekFrontView, stepIndex, useStatusQuick, type QuickGroup, type ViewGraphicsInfo } from '../app/statusQuick';
import { t } from '../i18n';

/** A pill and its popover: opens above the bar, closes on Esc, a click elsewhere or a choice that asks to; arrows move between its rows. */
export function QuickPill({ id, icon, label, value, title, children, onOpen, disabled, className }: {
  id: string; icon: React.ReactNode; label: string; value: string; title: string; disabled?: boolean; className?: string;
  children: (close: (refocus?: boolean) => void) => React.ReactNode; onOpen?: () => void;
}) {
  const [open, setOpen] = useState(false);
  const btn = useRef<HTMLButtonElement>(null);
  const pop = useRef<HTMLDivElement>(null);
  const [at, setAt] = useState<{ left: number; bottom: number } | null>(null);
  const close = (refocus = true) => { setOpen(false); if (refocus) btn.current?.focus(); };
  useEffect(() => {
    if (!open) return;
    const r = btn.current!.getBoundingClientRect();
    setAt({ left: Math.max(4, Math.min(r.left, window.innerWidth - 280)), bottom: window.innerHeight - r.top + 4 });
    pop.current?.querySelector<HTMLElement>('[data-qi]')?.focus();
    const away = (e: PointerEvent) => { if (!pop.current?.contains(e.target as Node) && !btn.current?.contains(e.target as Node)) setOpen(false); };
    const resize = () => setOpen(false);
    window.addEventListener('pointerdown', away, true);
    window.addEventListener('resize', resize);
    return () => { window.removeEventListener('pointerdown', away, true); window.removeEventListener('resize', resize); };
  }, [open]);
  const key = (e: React.KeyboardEvent) => {
    if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); close(); return; }
    if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(e.key)) return;
    const rows = [...(pop.current?.querySelectorAll<HTMLElement>('[data-qi]') ?? [])];
    e.preventDefault();
    const next = stepIndex(e.key, rows.indexOf(document.activeElement as HTMLElement), rows.length);
    rows[next]?.focus();
  };
  return (
    <span className="status-quick-item">
      <button type="button" ref={btn} className={`status-link status-pill${open ? ' open' : ''}${className ? ` ${className}` : ''}`} data-testid={`quick-${id}`} aria-haspopup="menu" aria-expanded={open} disabled={disabled}
        title={title} onClick={() => { if (!open) onOpen?.(); setOpen(!open); }}>
        {icon}<span className="sq-text"><span className="sq-label">{t(label)}:</span> <span className="sq-value">{value}</span></span>
      </button>
      {open && at && <div ref={pop} className="status-pop" role="menu" aria-label={t(label)} data-testid={`quick-${id}-pop`} style={{ left: at.left, bottom: at.bottom }} onKeyDown={key}>{children(close)}</div>}
      {open && !at && <div ref={pop} className="status-pop" style={{ visibility: 'hidden' }} />}
    </span>
  );
}

function LayersPill() {
  const layers = useLayers();
  const combos = useLayerCombos();
  const current = useCad((s) => s.layer);
  const { text } = layersValue(layers);
  const items = layerItems(layers, current);
  if (layers.length === 0) return null;
  const shownText = text === 'All' ? t('All') : text;
  const tip = `${t('Layers')}: ${shownText} · ${t('New shapes go on')} ${current}`;
  return (
    <QuickPill id="layers" icon={<Layers size={12} aria-hidden="true" />} label="Layers" value={shownText} title={tip}>
      {(close) => (
        <>
          <div className="status-pop-head">{t('Layers')}</div>
          {items.map((l) => (
            <div className="status-pop-row" key={l.name} role="none">
              <button type="button" role="menuitemcheckbox" aria-checked={l.visible} data-qi className={`sq-main${l.visible ? '' : ' off'}`} title={t('Show or hide this layer')}
                onClick={() => void execute('drafting.setLayer', { name: l.name, visible: !l.visible })}>
                <span className="sq-tick" aria-hidden="true">{l.visible ? '✓' : ''}</span><span data-no-i18n>{l.name}</span>{l.locked && <Lock size={10} aria-label={t('Locked')} />}
              </button>
              <button type="button" role="menuitemradio" aria-checked={l.current} data-qi className={`sq-cur${l.current ? ' on' : ''}`} title={t('The layer new shapes go on')}
                onClick={() => useCad.setState({ layer: l.name })}>{l.current ? t('Current') : t('Make current')}</button>
            </div>
          ))}
          {/* The layer combinations (decision 3130): one click shows and locks the layers as one says. */}
          {combos.combos.length > 0 && <div className="status-pop-head">{t('Layer combinations')}</div>}
          {combos.combos.map((c) => (
            <div className="status-pop-row" key={`combo:${c.name}`} role="none">
              <button type="button" role="menuitemradio" aria-checked={combos.current === c.name} data-qi data-combo={c.name} className={`sq-main${combos.current === c.name ? '' : ' off'}`} title={t('Show and lock the layers as this combination says')}
                onClick={() => void execute('drafting.applyLayerCombo', { name: c.name })}>
                <span className="sq-tick" aria-hidden="true">{combos.current === c.name ? '●' : ''}</span><span data-no-i18n>{c.name}</span>
              </button>
            </div>
          ))}
          <div className="status-pop-foot"><button type="button" role="menuitem" data-qi onClick={() => { close(false); useUi.setState({ dialog: 'draftLayers' }); }}>{t('Layers…')}</button></div>
        </>
      )}
    </QuickPill>
  );
}

interface VisibilityRead { graphics?: unknown; graphicsSet?: string | null; fromStyle?: boolean; sets: { id: string; name: string }[] }
interface StyleRead { style: { id: string; name: string }; named: boolean }

function GraphicsPill() {
  const nodes = useSession((s) => s.nodes);
  const ui = useUi(useShallow((s) => ({ view: s.view, view3dId: s.view3dId, drawingViewId: s.drawingViewId, planViewId: s.planViewId, storeyId: s.storeyId })));
  const styles = useViewStyles();
  const storey = activeStorey();
  const plan = useMemo(() => {
    if (ui.view !== 'plan' || !storey) return null;
    if (ui.planViewId && nodes.get(ui.planViewId)?.props.storeyId === storey.id) return ui.planViewId;
    return storeyPlanView(nodes, storey.id)?.id ?? null;
  }, [ui.view, ui.planViewId, storey, nodes]);
  const peeked = peekFrontView(ui, plan);
  const [made, setMade] = useState<string | null>(null);
  const id = peeked ?? (ui.view === 'plan' ? made : null);
  const [read, setRead] = useState<{ id: string; v: VisibilityRead; s: StyleRead | null } | null>(null);
  useEffect(() => {
    if (!id) return;
    let live = true;
    // The model changes often while drawing: one question a moment after the last change.
    const timer = setTimeout(() => {
      void Promise.all([query<VisibilityRead>('view.visibility', { id }), query<StyleRead>('view.style', { id })]).then(([v, s]) => { if (live && v) setRead({ id, v, s }); });
    }, 250);
    return () => { live = false; clearTimeout(timer); };
  }, [id, nodes]);
  const mine = id && read?.id === id ? read : null;
  const info: ViewGraphicsInfo | null = mine ? { graphicsSet: mine.v.graphicsSet, fromStyle: mine.v.fromStyle, ownCount: ownGraphicsCount(mine.v.graphics), sets: mine.v.sets } : null;
  const value = graphicsValue(info);
  const groups: QuickGroup[] = id && info ? graphicsGroups(id, info, styles, { id: mine?.s?.named ? mine.s.style.id : null, byDiscipline: mine?.s ? `${t('By the discipline')}: ${mine.s.style.name}` : t('By the discipline') }) : [];
  if (ui.view !== 'plan' && ui.view !== '3d' && ui.view !== 'drawing') return null;
  const open = () => { if (!id) void frontView().then((x) => { if (x) setMade(x); }); };
  return (
    <QuickPill id="graphics" icon={<SlidersHorizontal size={12} aria-hidden="true" />} label="Visibility / Graphics" value={t(value)} onOpen={open}
      title={`${t('Visibility / Graphics')}: ${t(value)} · ${t('The view in front: its style and its graphics set')}`}>
      {(close) => (
        <>
          {!info && <div className="status-pop-head">{t('Reading the view…')}</div>}
          {groups.map((g) => (
            <div key={g.heading} role="group" aria-label={t(g.heading)}>
              <div className="status-pop-head">{t(g.heading)}</div>
              {g.choices.map((c) => (
                <div className="status-pop-row" key={c.id || '·'} role="none">
                  <button type="button" role="menuitemradio" aria-checked={c.checked} data-qi className="sq-main"
                    onClick={() => { if (!c.checked) void execute(c.command, c.args); close(); }}>
                    <span className="sq-tick" aria-hidden="true">{c.checked ? '●' : ''}</span><span {...(c.raw ? { 'data-no-i18n': true } : {})}>{c.raw ? c.label : t(c.label)}</span>
                  </button>
                </div>
              ))}
            </div>
          ))}
          <div className="status-pop-foot">
            <button type="button" role="menuitem" data-qi onClick={() => { close(false); useUi.setState({ dialog: 'visibility' }); }}>{t('Visibility / Graphics…')}</button>
            <button type="button" role="menuitem" data-qi onClick={() => { close(false); useUi.setState({ dialog: 'viewStyles' }); }}>{t('View styles…')}</button>
          </div>
        </>
      )}
    </QuickPill>
  );
}

/** The pills the user has not hidden. */
export function StatusQuick() {
  const shown = useStatusQuick();
  if (!shown.layers && !shown.graphics) return null;
  return (
    <span className="status-quick" data-testid="status-quick">
      {shown.layers && <LayersPill />}
      {shown.graphics && <GraphicsPill />}
    </span>
  );
}
