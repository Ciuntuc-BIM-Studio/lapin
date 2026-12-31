import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { confirmAction } from '../../shell/prompts';

/**
 * Drafting standards → Project → Renumber keys: the gaps closed, every numbered material 1, 2, 3… in its order now
 * (`material.renumberKeys`, one undo step). Asked first, as it changes keys sheets already show; a guest of a shared
 * session is refused by the engine (the host's alone, as Renumber parts).
 */
export async function renumberMaterialKeys(): Promise<void> {
  if (!(await confirmAction('Number every keyed material again from 1, closing the gaps? Keys already on sheets change with them; codes of a material\'s own stay.'))) return;
  const r = await execute('material.renumberKeys', {}) as { numbered?: number } | null;
  if (r && !useSession.getState().error) notify('The material keys are numbered again.');
}
