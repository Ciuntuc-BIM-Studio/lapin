/**
 * The Look step's styles as cards (docs/plan-shell-simple.md item 7, decision 3849; the helpers in styleCards.ts): Modern,
 * Traditional, Brick and the project's own, each with a picture drawn from its rules; a click builds the shell in it. Under the
 * chosen card three fields: the shell walls' thickness, the roof, the frames' colour; a change saves the project's copy of the
 * style (as Edit styles… does), and the house follows. The rules' JSON (Edit styles…) is under Advanced.
 */

import { useEffect, useRef, useState } from 'react';
import { Palette } from 'lucide-react';
import { execute, useSession } from '../../../engine/session';
import { t } from '../../../i18n';
import { layoutStyles, StylesDialog, type LayoutStyle } from './StylesDialog';
import { cardOrder, pictureOf, ROOF_KINDS, ROOF_LABELS, roofKind, saveArgs, wallThickness, withFrame, withRoof, withWallThickness, type Picture, type RoofKind } from './styleRules';
import type { ShellSpec } from './read';

/** A small house in the style: its walls' finish, its roof, two windows and a door in its frames' colour. */
export function StylePicture({ p }: { p: Picture }) {
  const roof = p.roof === 'flat' ? <rect x={14} y={22} width={92} height={6} fill={p.wall} stroke="#555" strokeWidth={1} />
    : p.roof === 'gable' ? <path d="M10 30 L60 6 L110 30 Z" fill="#8c4a35" stroke="#555" strokeWidth={1} />
      : p.roof === 'hipped' ? <path d="M10 30 L36 10 L84 10 L110 30 Z" fill="#6f4b3e" stroke="#555" strokeWidth={1} />
        : null;
  const win = (x: number) => <rect x={x} y={40} width={16} height={18} fill="#9cc8e8" stroke={p.frame} strokeWidth={2.5} />;
  return (
    <svg viewBox="0 0 120 80" className="shell-style-picture" aria-hidden data-roof={p.roof} data-frame={p.frame}>
      <rect x={0} y={0} width={120} height={80} fill="#e9f1f6" />
      <rect x={0} y={72} width={120} height={8} fill="#b9cfa8" />
      <rect x={14} y={30} width={92} height={42} fill={p.wall} stroke="#555" strokeWidth={1} />
      {roof}
      {win(24)}{win(80)}
      <rect x={52} y={46} width={16} height={26} fill="#a47148" stroke={p.frame} strokeWidth={2.5} />
    </svg>
  );
}

export function StyleCards({ spec, op }: { spec: ShellSpec | null; op: (o: Record<string, unknown>) => Promise<boolean> }) {
  const nodes = useSession((s) => s.nodes);
  const [styles, setStyles] = useState<LayoutStyle[]>([]);
  const [open, setOpen] = useState(false);
  const [frame, setFrame] = useState<string | null>(null);
  const timer = useRef<number | undefined>(undefined);
  useEffect(() => { void layoutStyles().then(setStyles); }, [nodes]);
  const current = (spec?.style as string | undefined) ?? '';
  const chosen = styles.find((s) => s.name.toLowerCase() === current.toLowerCase()) ?? null;
  // The shell's own roof (the body's, or set in a notebook) wins over the style's.
  const ownRoof = (spec?.rules as { roof?: unknown } | undefined)?.roof;
  const save = async (rules: Record<string, unknown>) => {
    if (!chosen) return;
    await execute('architecture.saveLayoutStyle', saveArgs(chosen, rules));
    setStyles(await layoutStyles());
  };
  const setRoof = async (kind: RoofKind) => {
    if (!chosen) return;
    await save(withRoof(chosen.rules, kind));
    // The style's roof shown: the shell's own taken away (it would win over the style's).
    if (ownRoof !== undefined) {
      const rules = { ...(spec?.rules as Record<string, unknown> | undefined ?? {}) };
      delete rules.roof;
      await op({ op: 'rules', rules: Object.keys(rules).length ? rules : null });
    }
  };
  const thick = chosen ? wallThickness(chosen.rules) : null;
  return (
    <div className="shell-style" data-testid="shell-style">
      <div className="shell-style-cards" data-testid="shell-style-cards">
        <button type="button" className={`shell-style-card${current === '' ? ' on' : ''}`} onClick={() => void op({ op: 'style', style: null })} data-style-card="">
          <StylePicture p={{ wall: '#e7e2d8', roof: 'hipped', frame: '#f2f2f2', label: 'render' }} />
          <span>{t('Lapin\'s defaults')}</span>
        </button>
        {cardOrder(styles).map((s) => (
          <button key={s.id} type="button" className={`shell-style-card${s.name === chosen?.name ? ' on' : ''}`} onClick={() => void op({ op: 'style', style: s.name })}
            data-style-card={s.name} data-built-in={s.builtIn ? '' : undefined} title={s.builtIn ? t('A style Lapin ships (indicative values)') : t('The project\'s own style')}>
            <StylePicture p={pictureOf(s)} />
            <span data-no-i18n>{s.name}</span>
          </button>
        ))}
      </div>
      {chosen && (
        <div className="shell-style-fields" data-testid="shell-style-fields">
          <label className="row small"><span className="grow">{t('Wall thickness')}</span>
            <input className="input small num" type="number" step={0.005} min={0.05} max={1.5} defaultValue={thick ?? ''} placeholder={thick == null ? t('a type') : undefined}
              key={`${chosen.id}:${thick}`}
              onBlur={(e) => { const v = Number(e.target.value); if (v > 0.04 && Math.abs(v - (thick ?? 0)) > 1e-6) void save(withWallThickness(chosen.rules, v)); }}
              onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }}
              data-testid="shell-style-wall" /> <span className="muted">m</span></label>
          <label className="row small"><span className="grow">{t('Roof')}</span>
            <select className="input small" value={roofKind(chosen.rules.roof)} onChange={(e) => void setRoof(e.target.value as RoofKind)} data-testid="shell-style-roof">
              {ROOF_KINDS.map((k) => <option key={k} value={k}>{t(ROOF_LABELS[k])}</option>)}
            </select></label>
          {ownRoof !== undefined && <p className="muted small" data-testid="shell-style-own-roof">{t('The shell\'s own roof (the body\'s) wins over the style\'s; choosing one here takes it away.')}</p>}
          <label className="row small"><span className="grow">{t('Frames\' colour')}</span>
            <input type="color" className="input small" value={frame ?? chosen.frame ?? '#f2f2f2'} data-testid="shell-style-frame"
              onChange={(e) => {
                // Saved a moment after the picker stops moving, not at every step of it.
                const v = e.target.value;
                setFrame(v);
                window.clearTimeout(timer.current);
                timer.current = window.setTimeout(() => void save(withFrame(chosen.rules, v)).then(() => setFrame(null)), 400);
              }} /></label>
          {chosen.builtIn && <p className="muted small">{t('Changed here, it becomes the project\'s own copy of the style, which wins over Lapin\'s.')}</p>}
        </div>
      )}
      <details className="shell-advanced" data-testid="shell-style-advanced">
        <summary className="small">{t('Advanced')}</summary>
        <p className="muted small">{t('A style is a set of build rules kept in the project: wall types by role, the slab, doors and windows, the stair, the roof. The shell\'s own rules win over it.')}</p>
        <button type="button" className="btn small" onClick={() => setOpen(true)} data-testid="shell-styles-edit"><Palette size={12} />{t('Edit styles…')}</button>
      </details>
      {open && <StylesDialog initial={current || null} onClose={() => setOpen(false)} />}
    </div>
  );
}
