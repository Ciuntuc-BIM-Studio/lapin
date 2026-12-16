/**
 * The optional layout's parts as drawn (app/layoutStyle.ts holds the list, its storage and where each mounts): each part's
 * component, and the slot the shell puts at each mount. A later stage adds its component to `LAYOUT_COMPONENTS`; until it
 * does, its part is neither offered in View → Interface… nor drawn. A slot draws nothing when no part there is on, so the
 * Lapin interface stays exactly as it is with the layout off. The shell has a slot at `aboveRibbon`, `underRibbon` and
 * `leftEdge` (App.tsx, Workspace); the project map (A4) puts `<LayoutSlot at="sidePanel" />` where it joins the browser's column.
 */

import type { ComponentType } from 'react';
import { chooseLayoutStyle, LAYOUT_PARTS, LAYOUT_STYLES, layoutPartOn, showLayoutPart, useLayoutStyle, type LayoutMount, type LayoutPartDef, type LayoutPartId, type LayoutStyleState } from '../app/layoutStyle';
import { PartBoundary } from './PartBoundary';
import { InfoBar } from './InfoBar';
import { ClassicMenusPart } from './ClassicMenuBar';
import { setMenusInsteadOfRibbon, useClassicMenus } from '../app/classicMenus';

/** Each built part's component (A2 adds the Info bar; A3–A5 add theirs here). */
/**
 * The project map (A4) is a window the Workspace draws itself, shown at any time from View → Panels, so its part draws nothing
 * here: registering it offers it in View → Interface… and lets the layout show the window by default (`projectMapState.ts`).
 */
const ProjectMapPart = () => null;
/** The tool column (A3) likewise: the Workspace draws it beside the quick tools' rail, shown at any time from View → Panels (`toolColumnState.ts`). */
const ToolColumnPart = () => null;

/** The Classic menus (A5): a bar over the ribbon, or in the ribbon's row when the user chose menus instead of it (ClassicMenuBar.tsx). Looked up when drawn: that file reads this one too. */
const ClassicMenusSlot = () => <ClassicMenusPart />;

export const LAYOUT_COMPONENTS: Partial<Record<LayoutPartId, ComponentType>> = { infoBar: InfoBar, toolColumn: ToolColumnPart, projectMap: ProjectMapPart, classicMenus: ClassicMenusSlot };

/** The parts built so far: those the Interface dialog offers. */
export const builtLayoutParts = (): LayoutPartDef[] => LAYOUT_PARTS.filter((p) => !!LAYOUT_COMPONENTS[p.id]);

/** The built parts on at a mount, in the list's order: none while the layout is off. */
export const partsAt = (s: LayoutStyleState, at: LayoutMount): LayoutPartDef[] =>
  s.style ? LAYOUT_PARTS.filter((p) => p.mount === at && LAYOUT_COMPONENTS[p.id] && layoutPartOn(s, p.id)) : [];

/** The parts on at a mount, drawn each inside its own boundary (one failing never takes the window); `state` for a picture drawn apart (the tests). */
export function LayoutSlot({ at, state }: { at: LayoutMount; state?: LayoutStyleState }) {
  const kept = useLayoutStyle();
  const here = partsAt(state ?? kept, at);
  if (!here.length) return null;
  return (
    <>
      {here.map((p) => {
        const Part = LAYOUT_COMPONENTS[p.id]!;
        return <PartBoundary key={p.id} part={p.label} overlay><Part /></PartBoundary>;
      })}
    </>
  );
}

/**
 * View → Interface…'s row (shown once a part is built): Lapin as it is, or the layout; with the layout on, each built part
 * shown or hidden on its own. Applied at once, kept for this user.
 */
export function LayoutStyleChoice({ state }: { state?: LayoutStyleState } = {}) {
  const kept = useLayoutStyle();
  const s = state ?? kept;
  const insteadOfRibbon = useClassicMenus((m) => m.insteadOfRibbon);
  const built = builtLayoutParts();
  if (!built.length) return null;
  return (
    <div className="part-row" data-testid="layout-style-row">
      <span className="part-label">Layout</span>
      <div className="seg small" role="radiogroup" aria-label="Layout">
        <button type="button" role="radio" aria-checked={!s.style} className={`seg-item${!s.style ? ' on' : ''}`} data-action="layout-off" onClick={() => chooseLayoutStyle(null)}>Lapin (as it is)</button>
        {LAYOUT_STYLES.map((l) => (
          <button type="button" key={l.id} role="radio" aria-checked={s.style === l.id} className={`seg-item${s.style === l.id ? ' on' : ''}`} data-action={`layout-${l.id}`}
            title={l.note} onClick={() => chooseLayoutStyle(l.id)}>{l.label}</button>
        ))}
      </div>
      {s.style && (
        <div className="seg small" role="group" aria-label="Layout parts">
          {built.map((p) => (
            <label className="check small" key={p.id} title={p.note}>
              <input type="checkbox" data-field={`layout-part-${p.id}`} checked={layoutPartOn(s, p.id)} onChange={(e) => showLayoutPart(p.id, e.target.checked)} /> <span>{p.label}</span>
            </label>
          ))}
          {layoutPartOn(s, 'classicMenus') && (
            <label className="check small" title="Hides the ribbon's tabs and tools: every tool is in the menus. Window → Menus instead of the ribbon brings the ribbon back.">
              <input type="checkbox" data-field="layout-menus-instead" checked={insteadOfRibbon} onChange={(e) => setMenusInsteadOfRibbon(e.target.checked)} /> <span>Menus instead of the ribbon</span>
            </label>
          )}
        </div>
      )}
      <span className="muted small">Optional: an arrangement inspired by other BIM programs, with the ribbon, the command line and the panels kept. Off, the interface is as it always was; your projects are not touched.</span>
    </div>
  );
}
