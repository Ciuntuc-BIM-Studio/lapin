import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { ask, choiceField } from '../../shell/AskBox';

/** The steel elements a connection joins: members, and beams and columns of a steel profile. */
const STEEL_CLASSES = ['LapinSteelMember', 'IfcBeam', 'IfcColumn'];

/** The kinds of connection one is made of by hand, as the engine names them (SteelNodes.Label). */
export const NODE_KINDS: [string, string][] = [
  ['base', 'Column base'], ['eaves', 'Eaves connection'], ['apex', 'Apex connection'], ['splice', 'Splice'], ['post', 'Gable post connection'],
  ['cleat', 'Cleat'], ['gusset', 'Gusset plate'], ['fly', 'Fly brace connection'],
];

/** What Connection… sends for the members picked, in the order they were picked: each end the engine's to work out (auto). */
export const addNodeArgs = (kind: string, ids: readonly string[]): Record<string, unknown> => ({ kind, members: ids.map((id) => ({ id, end: 'auto' })) });

/**
 * Connection…: one connection of a kind chosen, on the steel members picked (steel.addNode, one undo step), where Find
 * connections finds none or another one is wanted (a cleat, a gusset, a fly brace). The first member picked is the one the
 * others come to (a column for an eaves, a rafter for a fly brace); a base takes its column alone.
 */
export async function addConnection(): Promise<void> {
  const nodes = useSession.getState().nodes;
  const ids = useUi.getState().selected.filter((x) => STEEL_CLASSES.includes(nodes.get(x)?.type ?? ''));
  if (!ids.length) { notify('Select the steel members it joins: first the one the others come to.'); return; }
  const v = await ask('Connection', [choiceField('kind', 'Kind', ids.length === 1 ? 'base' : 'eaves', NODE_KINDS.map(([value, label]) => ({ value, label })))]);
  if (!v) return;
  const r = await execute('steel.addNode', addNodeArgs(String(v.kind), ids)) as { id?: string } | null;
  if (r?.id && !useSession.getState().error) useUi.setState({ selected: [r.id], selection: r.id });
}
