/**
 * Layout styles (docs/plan-shell-volume.md §2.5, decision 3672; stage 5): the project's named sets of build rules (wall types
 * by role, the slab, openings by function, the stair, the roof), edited here as the view styles are, and read and written by
 * a notebook (`style("Brick house", roof={…})`, `lapin.styles.save`). A shell names one; a space's `style=` takes its openings.
 */

import { useEffect, useState } from 'react';
import { Plus, Save, Trash2 } from 'lucide-react';
import { Dialog } from '../../../shell/Dialog';
import { execute, query, useSession } from '../../../engine/session';
import { t } from '../../../i18n';

/** A style; `builtIn`: one Lapin ships (Modern, decision 3812), saved as a project's copy of the same name that then wins over it. */
export interface LayoutStyle { id: string; name: string; rules: Record<string, unknown>; builtIn?: boolean;
  /** The colour its windows' frames build (decision 3849: its card's field). */
  frame?: string }

/** A style's rules as typed: a JSON object, or why it is not one. */
export function parseRules(text: string): { rules: Record<string, unknown> } | { error: string } {
  try {
    const v = JSON.parse(text.trim() || '{}') as unknown;
    if (!v || typeof v !== 'object' || Array.isArray(v)) return { error: 'The rules are an object: {"types": …, "roof": …}.' };
    if ('style' in (v as object)) return { error: 'A style does not name another style.' };
    return { rules: v as Record<string, unknown> };
  } catch (e) {
    return { error: e instanceof Error ? e.message : String(e) };
  }
}

/** A new style's rules to start from: Lapin's defaults written out, to change. */
export const STARTER_RULES = {
  types: { shell: 0.3, structural: 0.25, partition: 0.1 },
  slab: 0.2,
  openingDefaults: true,
  roof: { kind: 'hipped', pitch: 30, overhang: 0.5 },
};

export async function layoutStyles(): Promise<LayoutStyle[]> {
  return (await query<{ styles: LayoutStyle[] }>('architecture.layoutStyles', {}))?.styles ?? [];
}

export function StylesDialog({ onClose, initial }: { onClose: () => void; initial?: string | null }) {
  const nodes = useSession((s) => s.nodes);
  const [styles, setStyles] = useState<LayoutStyle[]>([]);
  const [id, setId] = useState<string | null>(null);
  const [shown, setShown] = useState<string | null>(null);
  const [name, setName] = useState('');
  const [text, setText] = useState('');
  const [problem, setProblem] = useState<string | null>(null);
  useEffect(() => { void layoutStyles().then(setStyles); }, [nodes]);
  const pick = (s: LayoutStyle | null) => {
    // A built-in style is shown, not edited: Save makes the project's copy of it.
    setId(s && !s.builtIn ? s.id : null);
    setShown(s?.id ?? null);
    setName(s?.name ?? '');
    setText(JSON.stringify(s?.rules ?? STARTER_RULES, null, 2));
    setProblem(null);
  };
  useEffect(() => {
    if (id == null && styles.length && name === '') pick(styles.find((s) => s.name === initial || s.id === initial) ?? styles[0]!);
    else if (id == null && !styles.length && text === '') pick(null);
  }, [styles]); // eslint-disable-line react-hooks/exhaustive-deps
  const save = async () => {
    const r = parseRules(text);
    if ('error' in r) { setProblem(r.error); return; }
    if (!name.trim()) { setProblem(t('A style has a name.')); return; }
    const made = await execute('architecture.saveLayoutStyle', { ...(id ? { id } : {}), name: name.trim(), rules: r.rules }) as { id?: string } | null;
    if (made?.id) { setId(made.id); setShown(made.id); setProblem(null); }
  };
  return (
    <Dialog title={t('Layout styles')} onClose={onClose} className="wide layout-styles-dialog" dataDialog="layoutStyles" testId="layout-styles">
      <div className="row layout-styles">
        <div className="layout-styles-list">
          {styles.map((s) => (
            <button key={s.id} type="button" className={`btn small${s.id === shown ? ' primary' : ''}`} onClick={() => pick(s)} data-style={s.name} data-built-in={s.builtIn ? '' : undefined}><span data-no-i18n>{s.name}</span>{s.builtIn && <span className="muted">{` (${t('built-in')})`}</span>}</button>
          ))}
          <button type="button" className="btn small" onClick={() => pick(null)} data-testid="layout-style-new"><Plus size={12} />{t('New style')}</button>
        </div>
        <div className="grow layout-style-edit">
          <label className="row small"><span>{t('Name')}</span><input className="input small grow" value={name} onChange={(e) => setName(e.target.value)} data-testid="layout-style-name" data-no-i18n /></label>
          <p className="muted small">{t('The build\'s rules, as in a notebook: types by role (a type\'s name or a thickness), slab, openings by function, stair, outdoor, roof. A shell or a build names the style; its own rules win.')}</p>
          <textarea className="input small layout-style-rules" rows={14} value={text} onChange={(e) => setText(e.target.value)} data-testid="layout-style-rules" data-no-i18n spellCheck={false} />
          {styles.find((s) => s.id === shown)?.builtIn && <p className="muted small" data-testid="layout-style-built-in">{t('A style Lapin ships. Saved, it becomes the project\'s own copy of the same name, which wins over it; change it there, or save it under another name.')}</p>}
          {problem && <p className="small warn" data-testid="layout-style-problem">{problem}</p>}
          <div className="row">
            <button type="button" className="btn small primary" onClick={() => void save()} data-testid="layout-style-save"><Save size={12} />{t('Save')}</button>
            {id && <button type="button" className="btn small" onClick={() => void execute('architecture.deleteLayoutStyle', { id }).then(() => pick(null))} data-testid="layout-style-delete"><Trash2 size={12} />{t('Delete')}</button>}
          </div>
        </div>
      </div>
    </Dialog>
  );
}
