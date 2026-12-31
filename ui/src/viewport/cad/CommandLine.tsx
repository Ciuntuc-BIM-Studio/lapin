/**
 * The command line: the last lines, the prompt and what is being typed;
 * snap, ortho and polar switches; the current layer. Under each 2D view
 * (its own line), or as one line with the status (View → Interface:
 * Compact, Focus), where it also carries the mode and, when the tool's
 * prompt goes in the command line, the length and angle inputs.
 */

import { layoutPartOn, useLayoutStyle } from '../../app/layoutStyle';
import { useEffect, useRef, type KeyboardEvent as ReactKeyboard, type PointerEvent as ReactPointer } from 'react';
import { DrawFillBar } from './DrawFillBar';
import { FILL_COMMANDS } from './drawFill';
import { useShallow } from 'zustand/react/shallow';
import { useUi } from '../../app/store';
import { useInterface } from '../../app/interface';
import { bindingText, useBindings } from '../../app/commands';
import { toolHint } from '../../shell/ViewportHud';
import { LiveBar } from '../LiveBox';
import { dragPrompt, setDynamicInput, useLive } from '../liveInput';
import { findTool, useToolTick } from '../../platform/modules';
import { ROLES, findCommand, roleLabel, useCad } from './session';
import { useLayers } from './layers';
import { GridStepChip, openSnapMenu, UcsChip, useSnapSummary } from '../../shell/CursorCoords';
import { setPrefs, usePrefs } from '../../app/prefs';
import { toggleThinLines, useDisplay } from '../../app/display';
import { t } from '../../i18n';
import { localPrompt } from './prompts';
import { CommandSuggest } from './CommandSuggest';
import './suggestSources';
import { ROW_PX, maxLogPx, minLogPx, resetLogPx, rowsOf, setLogPx, useCmdHeight } from './cmdline';
import './PlineOptions';
import './RectangleOptions';
import './HatchOptions';
import { NewLineType } from './NewLineType';
import { recordsConstraints, switchRecordConstraints } from './recordSwitch';
// WBLOCK (in-app report #238): registered with the command line's commands.
import '../wblock';

/** The prompt, what is typed, the switches and the layer: the part both kinds of line have. */
export function CadPrompt({ inline }: { inline?: boolean }) {
  // Only what the prompt shows: not the cursor, which moves on every pointer move.
  const { buffer, takeAll, step, command, osnap, gridOnly, ortho, polar, layer, role } = useCad(useShallow((s) => ({ buffer: s.buffer, takeAll: s.takeAll, step: s.step, command: s.command, osnap: s.osnap, gridOnly: s.gridOnly, ortho: s.ortho, polar: s.polar, layer: s.layer, role: s.role })));
  const tool = useUi((s) => s.tool);
  const snaps = useSnapSummary();
  const polarStep = usePrefs((s) => s.polarStep);
  // Record constraints for the place in front (decision 3804): a sketch's switch, or plain Draft's (off by default).
  usePrefs((s) => s.constrainWhileDrawing); usePrefs((s) => s.recordConstraintsDraft);
  const hostView = useCad((s) => s.host?.viewId ?? null);
  const constrain = recordsConstraints(hostView, role);
  const dynamicInput = usePrefs((s) => s.dynamicInput);
  const showArcCenters = usePrefs((s) => s.showArcCenters);
  const thinLines = useDisplay((s) => s.thinLines);
  const view = useUi((s) => s.view);
  const promptHere = useInterface((s) => s.parts.prompt === 'commandLine');
  // With the Info bar open, the tool's options stand there once (forum topic 661), not again here.
  const optionsInBar = useLayoutStyle((s) => layoutPartOn(s, 'infoBar') && !s.infoBarFolded);
  useBindings();
  const layers = useLayers();
  useToolTick((s) => s.n); // Space while a tool is on changes what its hint says (a wall's line)
  // An end grip is being dragged: its own prompt (decision 865).
  const dragging = useLive((s) => dragPrompt(s));
  const hint = promptHere ? toolHint(tool) : null;
  const twoD = view === 'plan' || view === 'drawing';
  const key = (id: string) => { const k = bindingText(id).split(', ')[0]; return k ? ` (${k})` : ''; };
  const root = useRef<HTMLDivElement>(null);
  // A click on the prompt gives the line the typing, as the ` key does (the way to its suggestions with the mouse).
  const take = () => { if (!step) useCad.setState({ takeAll: true }); };
  return (
    <div ref={root} className={`cad-prompt${inline ? ' inline' : ''}${takeAll ? ' takeall' : ''}`} data-takeall={takeAll ? 'on' : undefined}>
      <CommandSuggest anchor={root} />
      <span className="cad-label" onClick={take}>{dragging ? <span data-testid="angle-lock-prompt">{t(dragging)}</span> : step ? `${command}: ${localPrompt(step.prompt)}` : hint ?? 'Command'}</span>
      <span className="cad-buffer" onClick={take}>{buffer}<span className="caret" /></span>
      {takeAll && <span className="cad-takeall" data-no-i18n>{t('All typing goes to the command line')} · {(bindingText('app.commandLine').split(', ')[0] || '`')} {t('or Esc to leave')}</span>}
      {promptHere && !takeAll && <LiveBar inline />}
      <span className="grow" />
      {!optionsInBar && (() => { const Options = findTool(tool)?.options ?? (command ? findCommand(command)?.options : undefined); return Options ? <Options /> : null; })()}
      {/* The fill new shapes take, chosen before drawing (in-app report #226, decision 1124). */}
      {command && FILL_COMMANDS.has(command) && <DrawFillBar />}
      <button type="button" className={`cad-toggle${osnap ? ' on' : ''}`} data-testid="snap-toggle" title={`${t('Object snap')}${key('app.osnap')}: ${snaps}. ${t('Right click: which snaps')}`} onClick={() => useCad.setState({ osnap: !osnap })}
        onContextMenu={(e) => { e.preventDefault(); openSnapMenu(e.clientX, e.clientY); }}>SNAP</button>
      <button type="button" className="cad-toggle cad-more" data-testid="snap-menu" title="Snap settings" aria-label="Snap settings" onClick={(e) => { const r = e.currentTarget.getBoundingClientRect(); openSnapMenu(r.left, r.top); }}>▾</button>
      <button type="button" className={`cad-toggle${gridOnly ? ' on' : ''}`} data-testid="grid-only-toggle" aria-pressed={gridOnly}
        title={t('Grid only: every other snap is off; only the grid axes, their crossings and ends snap (type GRID for one point). Esc turns it off')} onClick={() => useCad.setState({ gridOnly: !gridOnly })}>GRID</button>
      <GridStepChip />
      <button type="button" className={`cad-toggle${ortho ? ' on' : ''}`} title={bindingText('app.ortho') ? `Ortho (${bindingText('app.ortho').split(', ')[0]}; hold Shift)` : 'Ortho (hold Shift)'} onClick={() => useCad.setState({ ortho: !ortho })}>ORTHO</button>
      <UcsChip />
      <button type="button" className={`cad-toggle${polar ? ' on' : ''}`} title={`${t('Polar tracking every')} ${polarStep}°${key('app.polar')}`} onClick={() => useCad.setState({ polar: !polar })}>POLAR</button>
      <button type="button" className={`cad-toggle${dynamicInput ? ' on' : ''}`} data-testid="dyn-toggle" aria-pressed={dynamicInput}
        title={`${t('Dynamic input')}${key('app.dynamicInput')}: ${t('show length, angle and coordinate input at the cursor')}`} onClick={() => setDynamicInput(!dynamicInput)}>DYN</button>
      <button type="button" className={`cad-toggle${thinLines ? ' on' : ''}`} data-testid="thin-lines-toggle" aria-pressed={thinLines}
        title={`${t('Thin lines')}${key('app.thinLines')}: ${t('draw every line one pixel wide on screen')}`} onClick={toggleThinLines}>THIN</button>
      {twoD && <button type="button" className={`cad-toggle${showArcCenters ? ' on' : ''}`} data-testid="arc-centers-toggle" aria-pressed={showArcCenters}
        title={t('Show circle and arc centerpoints permanently (off: show on hover and selection)')} onClick={() => setPrefs({ showArcCenters: !showArcCenters })}>CEN</button>}
      {twoD && <button type="button" className={`cad-toggle${constrain ? ' on' : ''}`} data-testid="constrain-toggle" aria-pressed={constrain}
        title={t('Record constraints: snaps and typed values become constraints of the sketch (hold Ctrl on a click for a free point); off by default on plain drafting')} onClick={() => switchRecordConstraints(hostView, role)}>CNSTR</button>}
      {(!inline || twoD) && <>
        <select className="cad-layer" value={layer} title="The layer new shapes go on" onChange={(e) => useCad.setState({ layer: e.target.value })}>
          {(layers.length ? layers : [{ name: '0' }]).map((l) => <option key={l.name} value={l.name}>{l.name}</option>)}
        </select>
        <NewLineType />
        <select className={`cad-layer${role ? ' on' : ''}`} value={role} title="The role new shapes take: a profile, a path… (Studio finds them by it); construction lines are never printed" onChange={(e) => useCad.setState({ role: e.target.value })}>
          <option value="">no role</option>
          {ROLES.map((r) => <option key={r} value={r}>{roleLabel(r)}</option>)}
        </select>
      </>}
    </div>
  );
}

/** The log shows this many of the last lines (the whole history is the Prompt history, F2). */
const LOG_LINES = 300;

/** The grip on the line's top edge: drag it, or use the arrow keys when it has the focus; a double-click gives the default height back. */
function LogGrip() {
  const px = useCmdHeight((s) => s.px);
  const drag = useRef<{ y: number; px: number } | null>(null);
  const win = typeof window === 'undefined' ? 900 : window.innerHeight;
  const down = (e: ReactPointer<HTMLDivElement>) => { drag.current = { y: e.clientY, px }; e.currentTarget.setPointerCapture(e.pointerId); e.preventDefault(); };
  const move = (e: ReactPointer<HTMLDivElement>) => { if (drag.current) setLogPx(drag.current.px + (drag.current.y - e.clientY), false); };
  const up = (e: ReactPointer<HTMLDivElement>) => { if (!drag.current) return; drag.current = null; e.currentTarget.releasePointerCapture(e.pointerId); setLogPx(useCmdHeight.getState().px); };
  const key = (e: ReactKeyboard<HTMLDivElement>) => {
    const by = e.key === 'ArrowUp' ? ROW_PX : e.key === 'ArrowDown' ? -ROW_PX : 0;
    if (by) setLogPx(px + by);
    else if (e.key === 'Home') setLogPx(minLogPx());
    else if (e.key === 'End') setLogPx(maxLogPx(win));
    else if (e.key === 'Enter') resetLogPx();
    else return;
    e.preventDefault(); e.stopPropagation();
  };
  return <div className="cad-grip" role="separator" aria-orientation="horizontal" tabIndex={0} data-testid="command-line-grip"
    aria-label={t('Command line height')} aria-valuemin={1} aria-valuemax={rowsOf(maxLogPx(win))} aria-valuenow={rowsOf(px)}
    title={t('Drag to change the height of the command line; double-click for the default height')}
    onPointerDown={down} onPointerMove={move} onPointerUp={up} onPointerCancel={up} onDoubleClick={resetLogPx} onKeyDown={key} />;
}

/** The lines of the log: the newest in sight, older ones a scroll away. */
function LogLines({ history, px }: { history: string[]; px: number }) {
  const box = useRef<HTMLDivElement>(null);
  const lines = history.slice(-LOG_LINES);
  useEffect(() => { const b = box.current; if (b) b.scrollTop = b.scrollHeight; }, [history, px]);
  return <div ref={box} className="cad-history cad-log" data-testid="command-log" style={{ height: px }} tabIndex={-1}>{lines.map((l, i) => <div key={i}>{l || ' '}</div>)}</div>;
}

/**
 * A line publishes its height as `--cad-line-h` so overlays at the view's bottom (the Zoom control) stand above it: a docked line on its
 * pane (report #379), the line floating over the 3D view on that view's area, as tall as its history makes it (forum topic 606).
 */
function useLineHeight(ref: { current: HTMLDivElement | null }, on: boolean, floating = false): void {
  useEffect(() => {
    const el = ref.current;
    // Always the view's area: the overlay docks are its children, beside whatever wrapper the view has.
    const pane = el?.closest<HTMLElement>('.view-area') ?? (floating ? null : el?.parentElement);
    if (!on || !el || !pane) return;
    const set = () => pane.style.setProperty('--cad-line-h', `${Math.round(el.getBoundingClientRect().height)}px`);
    set();
    const ro = typeof ResizeObserver === 'undefined' ? null : new ResizeObserver(set);
    ro?.observe(el);
    return () => { ro?.disconnect(); pane.style.removeProperty('--cad-line-h'); };
  }, [ref, on, floating]);
}

/** The command line under a 2D view (when it has a line of its own). */
/** `floating`: in 3D, where the view has no row for it, the line sits along the view's bottom edge, above the overlays. */
export function CommandLine({ floating }: { floating?: boolean } = {}) {
  const history = useCad((s) => s.history);
  const own = useInterface((s) => s.parts.commandLine === 'own');
  const px = useCmdHeight((s) => s.px);
  const line = useRef<HTMLDivElement>(null);
  useLineHeight(line, own && !floating);
  const floatLine = useRef<HTMLDivElement>(null);
  useLineHeight(floatLine, own && !!floating, true);
  if (!own) return null;
  // Over the 3D view the line keeps its two lines; under a 2D view the log has the height the user gave it.
  if (floating) {
    return (
      <div className="cad-line floating" data-testid="command-line" ref={floatLine}>
        <div className="cad-history">{history.slice(-2).map((l, i) => <div key={i}>{l || ' '}</div>)}</div>
        <CadPrompt />
      </div>
    );
  }
  return (
    <div className="cad-line" data-testid="command-line" ref={line}>
      <LogGrip />
      <LogLines history={history} px={px} />
      <CadPrompt />
    </div>
  );
}
