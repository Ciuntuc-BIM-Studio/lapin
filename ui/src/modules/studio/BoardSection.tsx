/**
 * The Board section of a Studio solid's or a placed part's Properties (decision 1573, docs/plan-woodworking.md): its grain (its part's,
 * along the longest side, vertical, horizontal or a drawn direction in the part's axes), its part type (suggested, any word kept), and
 * its boards as the engine measures them (length along the grain × width × thickness). Each change is one `studio.setBoard`.
 */

import { useEffect, useState } from 'react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { formatLength } from '../../engine/unitsStore';
import { notify } from '../../app/store';
import { t as tr } from '../../i18n';
import { GRAIN_CHOICES, partTypes, boardLine, grainArg, grainOf, type BoardDto, type GrainMode } from './boardModel';

const said = () => { const e = useSession.getState().error; if (e) notify(e); };

export function BoardSection({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const catalogs = useSession((s) => s.info?.catalogs);
  const [boards, setBoards] = useState<BoardDto[]>([]);
  const own = grainOf(node.props.grain);
  const [direction, setDirection] = useState<string[]>(() => (own?.direction ?? [1, 0, 0]).map(String));
  const [partType, setPartType] = useState(typeof node.props.partType === 'string' ? node.props.partType : '');
  useEffect(() => { setPartType(typeof node.props.partType === 'string' ? node.props.partType : ''); }, [node.id, node.props.partType]);
  useEffect(() => {
    let live = true;
    void query<BoardDto[]>('studio.boards', { id: node.id }).then((r) => { if (live) setBoards(r ?? []); });
    return () => { live = false; };
  }, [node.id, version]);
  const setGrain = async (mode: GrainMode | '', dir = direction) => {
    const g = grainArg(mode, dir.map(Number));
    if (g && typeof g === 'object' && 'problem' in g) { notify(tr(g.problem)); return; }
    await execute('studio.setBoard', { ids: [node.id], grain: g });
    said();
  };
  const savePartType = async () => {
    if ((partType.trim() || null) === (typeof node.props.partType === 'string' ? node.props.partType : null)) return;
    await execute('studio.setBoard', { ids: [node.id], partType: partType.trim() || null });
    said();
  };
  return (
    <dl className="fields" data-section="board">
      <dt title={tr('Which way the wood\'s grain runs on its boards: the part list measures their length along it, and a wood texture is laid along it in 3D')}>Grain</dt>
      <dd>
        <select value={own?.mode ?? ''} data-field="board-grain" aria-label={tr('Grain')} onChange={(e) => void setGrain(e.target.value as GrainMode | '')}>
          <option value="">{tr('Its part\'s (along the longest side unless set)')}</option>
          {GRAIN_CHOICES.map((c) => <option key={c.value} value={c.value} title={tr(c.hint)}>{tr(c.label)}</option>)}
        </select>
      </dd>
      {own?.mode === 'direction' && (
        <>
          <dt>Direction</dt>
          <dd className="row" data-field="board-direction">
            {['x', 'y', 'z'].map((a, i) => (
              <input key={a} aria-label={a} style={{ width: 52 }} inputMode="decimal" value={direction[i] ?? ''} data-no-i18n onKeyDown={(e) => e.stopPropagation()}
                onChange={(e) => setDirection(direction.map((v, j) => (j === i ? e.target.value : v)))}
                onBlur={() => void setGrain('direction')} />
            ))}
          </dd>
        </>
      )}
      <dt>Part type</dt>
      <dd>
        <input value={partType} list="board-part-types" data-field="board-part-type" aria-label={tr('Part type')} data-no-i18n placeholder={tr('Its part\'s')}
          onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }}
          onChange={(e) => setPartType(e.target.value)} onBlur={() => void savePartType()} />
        <datalist id="board-part-types">{partTypes(catalogs).map((p) => <option key={p} value={p} />)}</datalist>
      </dd>
      {boards.length > 0 && (
        <>
          <dt title={tr('Length along the grain × width × thickness, measured on each board as built')}>Boards</dt>
          <dd data-field="board-list">
            {boards.map((b) => (
              <div key={b.board} className="row small" data-board={b.board}>
                <span data-no-i18n>{b.board}</span>
                <span className="muted" data-no-i18n>{boardLine(b, formatLength)}</span>
                {b.partType && <span className="muted" data-no-i18n>· {b.partType}</span>}
              </div>
            ))}
          </dd>
        </>
      )}
    </dl>
  );
}
