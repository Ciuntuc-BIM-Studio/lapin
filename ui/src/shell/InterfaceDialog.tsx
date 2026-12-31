/**
 * View → Interface… (Ctrl+.): the three presets as one choice, and each part
 * of the interface on its own; a part changed on its own makes the choice
 * Custom. Above them, the workspace (decision 243); under them, the ribbon's
 * tabs as the workspace shows them, each shown, hidden or moved, which makes the
 * user's own workspace; the tools of a hidden tab still in the palette and the
 * shortcuts. Applied at once, kept for this user.
 */

import { ChevronLeft, ChevronRight, X } from 'lucide-react';
import { useUi } from '../app/store';
import { ALWAYS_SHOWN_TABS, CHOICES, choosePart, choosePreset, moveTab, showTab, useInterface, visibleTabIds, type InterfaceParts, type InterfacePreset } from '../app/interface';
import { WorkspacePicker } from './WorkspacePicker';
import { QUICK_CONTROLS, setQuickShown, useStatusQuick, type QuickControl } from '../app/statusQuick';
import { turnOnFlowExtras } from '../app/prefs';
import { ribbonTabs } from '../platform/modules';
import { setRibbonOpen, useRibbonOpen } from '../app/ribbonOpen';
import { setPrefs, usePrefs, UI_TEXT_DEFAULT, UI_TEXT_MAX, UI_TEXT_MIN, UI_TEXT_STEP } from '../app/prefs';
import { setArrangement, useArrangement } from '../app/arrangement';
import { resetUiText, setUiTextSize } from '../app/uiTextSize';
import { resetLearned } from '../app/toolSuggest';
import { RAIL_PLACES, RIBBON_PLACES, allBarTools, barOf, clearFloatingBar, placeOf, railPlaceOf, setFloatingBarClosed, setRailPlace, setRibbonPlace, useRibbonDock, type RailPlace, type RibbonPlace } from '../app/ribbonDock';
import { bindingText } from '../app/commands';
import { useDialogFrames } from './dialogFrameState';
import { setProjectMapOpen, useProjectMapShown } from './projectMapState';
import { setToolColumnOpen, useToolColumnShown } from './toolColumnState';
import { LAYOUTS, layoutName, setLayout, usePanels, type LayoutName } from '../app/panels';
import { LayoutStyleChoice } from './layoutParts';
import { DialogFooter } from './Dialog';

const PRESET_LABELS: Record<InterfacePreset, { label: string; note: string }> = {
  comfortable: { label: 'Comfortable', note: 'The ribbon with names, a command line under each drawing, the HUD over the view.' },
  compact: { label: 'Compact', note: 'An icon band, one status line for the prompt and the command line, the quick tools on the view’s edge.' },
  focus: { label: 'Focus', note: 'The tabs and a command line: the ribbon drops from its tab, the panels hide (Tab brings them back).' },
  flow: { label: 'Flow', note: 'Spatial view first: a dropdown ribbon, the side panels folded, both tool rails kept, and the Flow extras (Preferences → General).' },
};

const PARTS: { key: keyof InterfaceParts; label: string; choices: Record<string, string> }[] = [
  { key: 'ribbon', label: 'Ribbon', choices: { large: 'Large with names', icons: 'Icons only', dropdown: 'Opens from its tab' } },
  { key: 'quickTools', label: 'Quick tools', choices: { floating: 'Floating at the bottom', docked: 'A rail at the window’s left edge', off: 'Off (the number keys still work)' } },
  { key: 'rightRail', label: 'General tools', choices: { shown: 'A rail at the window’s right edge', off: 'Off' } },
  { key: 'commandLine', label: 'Command line', choices: { own: 'Its own line', status: 'In the status line' } },
  { key: 'hud', label: 'HUD', choices: { over: 'Over the view', status: 'In the status line', off: 'Off' } },
  { key: 'prompt', label: 'Tool prompt and inputs', choices: { banner: 'Banner over the view', commandLine: 'In the command line' } },
  { key: 'keyPlan', label: 'Key plan', choices: { shown: 'Shown', button: 'A button' } },
  { key: 'panels', label: 'Panels', choices: { docked: 'Docked', browserRail: 'Browser folds to a rail', bothRail: 'Both fold', hidden: 'Hidden' } },
  { key: 'rows', label: 'Property rows', choices: { normal: 'Normal', dense: 'Dense (22 px)' } },
  { key: 'keyTips', label: 'Keys on tools', choices: { alt: 'While Alt is held', toggle: 'Toggle with Alt', always: 'Always' } },
];

/** Where the project browser and the properties stand (View → Panels offers the same). */
const SIDE_LABELS: Record<LayoutName, string> = {
  default: 'Browser left, Properties right', swapped: 'Browser right, Properties left', bothLeft: 'Both panels on the left', bothRight: 'Both panels on the right',
};

const QUICK_LABELS: Record<QuickControl, string> = { layers: 'Layers', graphics: 'Visibility / Graphics' };

const RAIL_PLACE_LABELS: Record<RailPlace, string> = { right: 'At the right edge', left: 'Beside the quick tools' };

const PLACE_LABELS: Record<RibbonPlace, string> = { top: 'At the top', left: 'On the left', right: 'On the right' };

export function InterfaceDialog() {
  const s = useInterface();
  const ribbonOpen = useRibbonOpen();
  const close = () => useUi.setState({ dialog: null });
  const keys = bindingText('app.interface');
  const sides = usePanels((p) => layoutName(p));
  const mapOpen = useProjectMapShown();
  const columnOpen = useToolColumnShown();
  const newFrame = useDialogFrames((f) => f.newFrame);
  const setNewFrame = useDialogFrames((f) => f.setNewFrame);
  const suggestOn = usePrefs((p) => p.suggestTools);
  const toolbarOn = usePrefs((p) => p.selectionToolbar);
  const classicBars = usePrefs((p) => p.classicBars);
  const quickEdge = usePrefs((p) => p.quickToolsEdge);
  const arrangement = useArrangement();
  const modifyOn = usePrefs((p) => p.modifyTab);
  const modifyGo = usePrefs((p) => p.modifyTabGo);
  const suggestNear = usePrefs((p) => p.suggestNearCursor);
  const iconColours = usePrefs((p) => p.iconColours);
  const compactProps = usePrefs((p) => p.compactProps);
  const iconPalette = usePrefs((p) => p.iconPalette);
  const textSize = usePrefs((p) => p.uiTextSize);
  const place = useRibbonDock((d) => placeOf(d, s.workspace));
  const bar = useRibbonDock((d) => barOf(d, s.workspace));
  const railPlace = useRibbonDock((d) => railPlaceOf(d, s.workspace));
  const quick = useStatusQuick();
  const all = ribbonTabs();
  const shownIds = visibleTabIds(s, all);
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Interface" onMouseDown={(e) => { if (e.target === e.currentTarget) close(); }}>
      <div className="dialog interface-dialog">
        <header className="dialog-head">
          <span className="panel-title">Interface</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <span className="part-label">Workspace</span>
          <WorkspacePicker />
          <p className="muted small">The tabs it shows, in its order; the project stays one. A tab shown, hidden or moved below makes it your own workspace, kept for next time; Workspaces… keeps several, with their own names and custom tabs.</p>
          <div className="seg presets" role="radiogroup" aria-label="Mode">
            {(Object.keys(PRESET_LABELS) as InterfacePreset[]).map((p) => (
              <button type="button" key={p} role="radio" aria-checked={s.preset === p} className={`seg-item${s.preset === p ? ' on' : ''}`} onClick={() => { choosePreset(p); if (p === 'flow') turnOnFlowExtras(); }}>
                <b>{PRESET_LABELS[p].label}</b><span className="muted small">{PRESET_LABELS[p].note}</span>
              </button>
            ))}
          </div>
          {s.preset === 'custom' && <p className="muted small">Custom: the parts below as you set them.</p>}
          <div className="interface-parts">
            {PARTS.map((part) => (
              <div className="part-row" key={part.key}>
                <span className="part-label">{part.label}</span>
                <div className="seg small" role="radiogroup" aria-label={part.label}>
                  {(CHOICES[part.key] as readonly string[]).map((v) => (
                    <button type="button" key={v} role="radio" aria-checked={s.parts[part.key] === v} className={`seg-item${s.parts[part.key] === v ? ' on' : ''}`}
                      onClick={() => choosePart(part.key, v as never)}>{part.choices[v]}</button>
                  ))}
                </div>
              </div>
            ))}
            {s.parts.ribbon === 'dropdown' && (
              <div className="part-row" data-testid="ribbon-opened">
                <span className="part-label">Ribbon when it opens</span>
                <div className="seg small" role="radiogroup" aria-label="Ribbon when it opens">
                  {(['icons', 'large'] as const).map((v) => (
                    <button type="button" key={v} role="radio" aria-checked={ribbonOpen.opened === v} className={`seg-item${ribbonOpen.opened === v ? ' on' : ''}`}
                      onClick={() => setRibbonOpen({ opened: v })}>{v === 'icons' ? 'Icons only' : 'Large with names'}</button>
                  ))}
                  <button type="button" role="checkbox" aria-checked={ribbonOpen.pinned} className={`seg-item${ribbonOpen.pinned ? ' on' : ''}`}
                    title="The pin beside the tabs does the same" onClick={() => setRibbonOpen({ pinned: !ribbonOpen.pinned })}>Pinned open</button>
                </div>
              </div>
            )}
            <div className="part-row" data-testid="ribbon-place">
              <span className="part-label">Ribbon position</span>
              <div className="seg small" role="radiogroup" aria-label="Ribbon position">
                {RIBBON_PLACES.map((v) => (
                  <button type="button" key={v} role="radio" aria-checked={place === v} className={`seg-item${place === v ? ' on' : ''}`} onClick={() => setRibbonPlace(s.workspace, v)}>{PLACE_LABELS[v]}</button>
                ))}
              </div>
            </div>
            <div className="part-row" data-testid="rail-place">
              <span className="part-label">General tools position</span>
              <div className="seg small" role="radiogroup" aria-label="General tools position">
                {RAIL_PLACES.map((v) => (
                  <button type="button" key={v} role="radio" aria-checked={railPlace === v} className={`seg-item${railPlace === v ? ' on' : ''}`} onClick={() => setRailPlace(s.workspace, v)}>{RAIL_PLACE_LABELS[v]}</button>
                ))}
              </div>
            </div>
            <div className="part-row" data-testid="quick-edge-row">
              <span className="part-label">Quick tools edge</span>
              <div className="seg small" role="radiogroup" aria-label="Quick tools edge">
                {([['left', 'At the left edge'], ['right', 'At the right edge']] as const).map(([v, label]) => (
                  <button type="button" key={v} role="radio" aria-checked={quickEdge === v} className={`seg-item${quickEdge === v ? ' on' : ''}`} onClick={() => setPrefs({ quickToolsEdge: v })}>{label}</button>
                ))}
              </div>
              <span className="muted small">The Quick tools rail stands at a window edge, never over the drawing. It shows when Quick tools is set to a rail.</span>
            </div>
            <div className="part-row" data-testid="floating-bar-row">
              <span className="part-label">Floating toolbar</span>
              <div className="seg small" role="group" aria-label="Floating toolbar">
                <label className="check small"><input type="checkbox" data-field="floating-bar-shown" checked={!bar?.closed} onChange={(e) => setFloatingBarClosed(s.workspace, !e.target.checked)} /> Show the floating toolbar</label>
                <span className="muted small">{bar && bar.tools.length > 0 ? '' : 'Right-click a ribbon tool → Add to the floating toolbar'}</span>
                {bar && allBarTools(bar).length > 0 && <button type="button" className="btn" onClick={() => clearFloatingBar(s.workspace)}>Remove</button>}
              </div>
            </div>
            <div className="part-row" data-testid="compact-props-row">
              <label className="part-label"><input type="checkbox" checked={compactProps} onChange={(e) => setPrefs({ compactProps: e.target.checked })} /> Compact Properties</label>
              <span className="muted small">Rows of 18 px, groups that fold with one line saying what is inside, and a dot with a reset where a value differs from its type. Unchecked, the panel stays as it is.</span>
            </div>
            <div className="part-row" data-testid="icon-colours-row">
              <span className="part-label">Icon colours</span>
              <div className="seg small" role="radiogroup" aria-label="Icon colours">
                {([['off', 'Off'], ['discipline', 'By discipline']] as const).map(([v, label]) => (
                  <button type="button" key={v} role="radio" aria-checked={iconColours === v} className={`seg-item${iconColours === v ? ' on' : ''}`} onClick={() => setPrefs({ iconColours: v })}>{label}</button>
                ))}
              </div>
              {iconColours === 'discipline' && (
                <div className="seg small" role="radiogroup" aria-label="Icon palette">
                  {([['default', 'Default palette'], ['safe', 'Colour-blind safe palette']] as const).map(([v, label]) => (
                    <button type="button" key={v} role="radio" aria-checked={iconPalette === v} className={`seg-item${iconPalette === v ? ' on' : ''}`} onClick={() => setPrefs({ iconPalette: v })}>{label}</button>
                  ))}
                </div>
              )}
              <span className="muted small">A subtle tint on the stroke of the tools of a discipline (architecture, structure, mechanical, electrical, plumbing, civil); the general tools stay as they are, and the shapes do not change.</span>
            </div>
            <div className="part-row" data-testid="arrangement-row">
              <span className="part-label">Arrangement</span>
              <div className="seg small" role="radiogroup" aria-label="Arrangement">
                <button type="button" role="radio" aria-checked={arrangement === 'new'} data-action="arrangement-new" className={`seg-item${arrangement === 'new' ? ' on' : ''}`} onClick={() => setArrangement('new')}>The new arrangement</button>
                <button type="button" role="radio" aria-checked={arrangement === 'old'} data-action="arrangement-old" className={`seg-item${arrangement === 'old' ? ' on' : ''}`} onClick={() => setArrangement('old')}>The arrangement from before</button>
              </div>
              <span className="muted small">The new one has the Modify tab and one selection toolbar with its suggestions; the one from before has neither, the seven-button toolbar and the suggestions on the floating toolbar. The Tool column and Compact Properties are settings of their own below.</span>
            </div>
            <div className="part-row" data-testid="modify-tab-row">
              <span className="part-label">Modify tab</span>
              <div className="seg small" role="group" aria-label="Modify tab">
                <label className="check small"><input type="checkbox" data-field="prefs-modifyTab" checked={modifyOn} onChange={(e) => setPrefs({ modifyTab: e.target.checked })} /> <span>Show the Modify tab when something is selected</span></label>
                <label className="check small"><input type="checkbox" data-field="prefs-modifyTabGo" disabled={!modifyOn} checked={modifyGo} onChange={(e) => setPrefs({ modifyTabGo: e.target.checked })} /> <span>Go to Modify when I select</span></label>
              </div>
              <span className="muted small">A tab after the others with every command that applies to what is selected, in groups. It only appears; your own tab stays in front unless you choose to go to Modify.</span>
            </div>
            <div className="part-row" data-testid="suggest-row">
              <span className="part-label">Selection toolbar</span>
              <div className="seg small" role="group" aria-label="Selection toolbar">
                <label className="check small"><input type="checkbox" data-field="prefs-selectionToolbar" checked={toolbarOn} onChange={(e) => setPrefs({ selectionToolbar: e.target.checked })} /> <span>Show it when something is selected</span></label>
                <label className="check small"><input type="checkbox" data-field="prefs-suggestTools" disabled={!toolbarOn} checked={suggestOn} onChange={(e) => setPrefs({ suggestTools: e.target.checked })} /> <span>Suggest tools</span></label>
                <label className="check small"><input type="checkbox" data-field="prefs-suggestNearCursor" disabled={!toolbarOn || !suggestOn} checked={suggestNear} onChange={(e) => setPrefs({ suggestNearCursor: e.target.checked })} /> <span>Near the cursor when something is selected</span></label>
                <button type="button" className="btn" onClick={resetLearned}>Forget what it learned</button>
                <button type="button" className="btn" data-action="selection-bar-reset" onClick={() => setPrefs({ selectionBar: null })}>Reset the toolbar</button>
                <label className="check small"><input type="checkbox" data-field="prefs-classicBars" checked={classicBars} onChange={(e) => setPrefs({ classicBars: e.target.checked })} /> <span>Classic bars (the old arrangement)</span></label>
              </div>
              <span className="muted small">One small toolbar by the selection: Move, Copy, Rotate, Mirror, Delete and Properties, a divider, then the tools you usually press next, counted on this computer only (nothing is sent). Right-click it to add, remove or reorder buttons and dividers. Classic bars bring back the seven-button toolbar and the suggestions on the floating toolbar, apart.</span>
            </div>
            <div className="part-row" data-testid="status-quick-row">
              <span className="part-label">Status bar</span>
              <div className="seg small" role="group" aria-label="Status bar">
                {QUICK_CONTROLS.map((c) => (
                  <label className="check small" key={c}><input type="checkbox" data-field={`status-quick-${c}`} checked={quick[c]} onChange={(e) => setQuickShown(c, e.target.checked)} /> <span>{QUICK_LABELS[c]}</span></label>
                ))}
              </div>
              <span className="muted small">Quick controls at the right of the status bar: switch a layer, or the view’s style and graphics set, without a dialog.</span>
            </div>
            <div className="part-row" data-testid="dialog-frame-row">
              <span className="part-label">Dialogs</span>
              <div className="seg small" role="group" aria-label="Dialogs">
                <label className="check small"><input type="checkbox" data-field="prefs-newDialogFrame" checked={newFrame} onChange={(e) => setNewFrame(e.target.checked)} /> <span>Use the new dialog frame</span></label>
              </div>
              <span className="muted small">Tabs, groups with a summary, a preview that answers a click, and a fixed Pick and Edit column. Doors and windows first; the old layout is kept until you choose.</span>
            </div>
            <div className="part-row" data-testid="ui-text-size-row">
              <span className="part-label">Interface text size</span>
              <div className="ui-text-size">
                <input type="range" data-field="ui-text-size" aria-label="Interface text size" min={UI_TEXT_MIN} max={UI_TEXT_MAX} step={UI_TEXT_STEP} value={textSize} onChange={(e) => setUiTextSize(Number(e.target.value))} />
                <output data-no-i18n>{textSize} %</output>
                <button type="button" className="btn" data-action="ui-text-size-reset" disabled={textSize === UI_TEXT_DEFAULT} onClick={resetUiText}>100 %</button>
              </div>
              <span className="muted small">Scales the ribbon, panels, rails, tool column, dialogs and status bar, not the drawing itself. Ctrl+= bigger, Ctrl+- smaller, Ctrl+0 back to 100 %.</span>
            </div>
            <LayoutStyleChoice />
            <div className="part-row" data-testid="panel-sides">
              <span className="part-label">Panel sides</span>
              <div className="seg small" role="radiogroup" aria-label="Panel sides">
                {(Object.keys(LAYOUTS) as LayoutName[]).map((v) => (
                  <button type="button" key={v} role="radio" aria-checked={sides === v} className={`seg-item${sides === v ? ' on' : ''}`} onClick={() => setLayout(v)}>{SIDE_LABELS[v]}</button>
                ))}
                {sides === 'custom' && <button type="button" role="radio" aria-checked className="seg-item on" disabled>Custom</button>}
              </div>
            </div>
            <div className="part-row" data-testid="tool-column-row">
              <span className="part-label">Tool column</span>
              <div className="seg small" role="group" aria-label="Tool column">
                <label className="check small"><input type="checkbox" data-field="tool-column" checked={columnOpen} onChange={(e) => setToolColumnOpen(e.target.checked)} /> <span>Show the tool column</span></label>
              </div>
              <span className="muted small">The ribbon's tools by function in a column at the left edge: a group opens to show its tools. The ribbon stays as it is.</span>
            </div>
            <div className="part-row" data-testid="project-map-row">
              <span className="part-label">Project map</span>
              <div className="seg small" role="group" aria-label="Project map">
                <label className="check small"><input type="checkbox" data-field="project-map" checked={mapOpen} onChange={(e) => setProjectMapOpen(e.target.checked)} /> <span>Show the project map</span></label>
              </div>
              <span className="muted small">The levels, views and sheets as one tree in a window over the view: double-click opens, F2 renames, a view drags onto an open sheet.</span>
            </div>
          </div>
          <div className="interface-tabs">
            <span className="part-label">Tabs</span>
            <div className="tab-order" role="group" aria-label="Tabs">
              {[...shownIds, ...all.map((t) => t.id).filter((id) => !shownIds.includes(id))].map((id) => {
                const t = all.find((x) => x.id === id)!;
                const fixed = ALWAYS_SHOWN_TABS.includes(id);
                const at = shownIds.indexOf(id);
                return (
                  <span key={id} className="tab-slot">
                    <label className="check small" title={fixed ? 'Always shown: Interface… is here' : undefined}>
                      <input type="checkbox" checked={at >= 0} disabled={fixed} onChange={(e) => showTab(id, e.target.checked, all)} /> <span data-i18n-ctx={t.i18nCtx}>{t.label}</span>
                    </label>
                    {at >= 0 && <>
                      <button type="button" className="icon mini" title="Move left" aria-label="Move left" disabled={at === 0} onClick={() => moveTab(id, -1, all)}><ChevronLeft size={12} /></button>
                      <button type="button" className="icon mini" title="Move right" aria-label="Move right" disabled={at === shownIds.length - 1} onClick={() => moveTab(id, 1, all)}><ChevronRight size={12} /></button>
                    </>}
                  </span>
                );
              })}
            </div>
            <span className="muted small">A hidden tab's tools stay in Commands… and the keyboard shortcuts.</span>
          </div>
          <p className="muted small"><span>The side panels fold in every mode: the button on their header, a double-click on their edge, or the keyboard.</span> <kbd data-no-i18n>{bindingText('app.toggleBrowser') || '—'}</kbd> <kbd data-no-i18n>{bindingText('app.toggleProps') || '—'}</kbd></p>
        </div>
        <DialogFooter>
          <button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'shortcuts' })}>Keyboard shortcuts…</button>
          <button type="button" className="btn" data-action="open-workspaces" onClick={() => useUi.setState({ dialog: 'workspaces' })}>Workspaces…</button>
          <button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'quickTools' })}>Quick tools…</button>
          <span className="grow" />
          {keys && <span className="muted small"><span>This dialog:</span> <kbd data-no-i18n>{keys}</kbd></span>}
          <button type="button" className="btn primary" onClick={close}>Done</button>
        </DialogFooter>
      </div>
    </div>
  );
}
