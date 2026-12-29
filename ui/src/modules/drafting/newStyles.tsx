/**
 * The styles new dimensions and texts take, chosen in the Dimension and Text tools' bars before the first click (audit 24.12.2026
 * P13, forum topic 607): for this session, and with ★ Use for new the project's for every session (`dimStyle`, `textStyle`). None
 * chosen: what the project keeps for new ones, else Standard, as before. The engine gives a dimension or text made without a style
 * the project's default itself, so the bar sends one only when it was chosen here.
 */

import { useEffect, useState } from 'react';
import { create } from 'zustand';
import { query, useSession } from '../../engine/session';
import { toolDefault, useToolDefault } from '../../app/toolDefaults';
import { UseForNew } from '../../shell/UseForNew';
import type { StyleEntry } from './textProps';

export type NewStyleKind = 'dimStyle' | 'textStyle';

/** The style picked in a bar for the next ones (null: the project's default, else Standard). */
export const useNewStyles = create<Record<NewStyleKind, string | null>>(() => ({ dimStyle: null, textStyle: null }));

/** What a new dimension or text is told of its style: the one picked in the bar, else nothing (the engine takes the project's). */
export const newStyleArg = (kind: NewStyleKind): Record<string, string> => {
  const picked = useNewStyles.getState()[kind];
  return picked ? { [kind]: picked } : {};
};

/** The style a new one gets: picked, else the project's for new ones, else Standard. */
export const newStyleOf = (kind: NewStyleKind, picked: string | null = useNewStyles.getState()[kind], kept: string | null = toolDefault(kind)): string => picked ?? kept ?? 'standard';

/** The project's dimension and text styles (standards.get), refreshed as the project changes. */
export function useDraftStyles(): { textStyles: StyleEntry[]; dimStyles: StyleEntry[] } {
  const version = useSession((s) => s.version);
  const [book, setBook] = useState<{ textStyles: StyleEntry[]; dimStyles: StyleEntry[] }>({ textStyles: [], dimStyles: [] });
  useEffect(() => {
    let live = true;
    void query<{ textStyles?: StyleEntry[]; dimStyles?: StyleEntry[] }>('standards.get').then((b) => { if (live && b) setBook({ textStyles: b.textStyles ?? [], dimStyles: b.dimStyles ?? [] }); });
    return () => { live = false; };
  }, [version]);
  return book;
}

/** The bar's style list for new dimensions or texts and its ★ Use for new. */
export function NewStylePicker({ kind }: { kind: NewStyleKind }) {
  const book = useDraftStyles();
  const picked = useNewStyles((s) => s[kind]);
  const kept = useToolDefault(kind);
  const list = kind === 'dimStyle' ? book.dimStyles : book.textStyles;
  const value = newStyleOf(kind, picked, kept);
  const known = list.some((s) => s.id === value);
  return (
    <>
      <select className="cad-layer" value={value} data-testid={`new-${kind}`} data-field={`new-${kind}`}
        title={kind === 'dimStyle' ? 'The dimension style new dimensions take' : 'The text style new texts take'}
        onChange={(e) => useNewStyles.setState({ [kind]: e.target.value } as Partial<Record<NewStyleKind, string | null>>)}>
        {!known && <option value={value} data-no-i18n>{value === 'standard' ? 'Standard' : value}</option>}
        {list.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
      </select>
      <UseForNew field={kind} value={value} builtin="standard" compact testId={`new-${kind}-use-for-new`} />
    </>
  );
}
