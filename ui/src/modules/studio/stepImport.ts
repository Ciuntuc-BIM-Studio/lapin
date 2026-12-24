/**
 * File → Import → Import STEP… (docs/plan-studio-parametric.md X2): a STEP file's solids (AP203, AP214, AP242 B-reps) brought in as
 * Studio body solids by `studio.importStep`, placed as the file's assemblies place them, in the file's units, on the level in front,
 * as one group named after the file, in one undo step. The answer says what was read: how many faces, those drawn approximately and
 * those left out with why; a solid with a face left out stays a reference (the fidelity rule of IFC imports).
 */

import { notify } from '../../app/store';
import { activeStorey, execute, useSession } from '../../engine/session';
import { isDesktop, pickFile, pickPath, toBase64 } from '../../engine/files';
import { fitAfterImport, poseKey } from '../../viewport/camera';
import { tp } from '../../viewport/cad/prompts';

export const STEP_EXTENSIONS = ['step', 'stp'];

/** What studio.importStep answers. */
export interface StepImportResult {
  file: string;
  units: string;
  solids: number;
  made: number;
  references: number;
  kept: Record<string, number>;
  triangles: number;
  faces: { total: number; read: number; approximated: Record<string, number>; skipped: Record<string, number> };
  ids: string[];
  notes: string[];
}

const list = (o: Record<string, number>): string => Object.entries(o).map(([why, n]) => `${n} ${why}`).join(', ');

/** The answer said in a sentence or three: what came in, in what unit, and what of the file was not read as it is. */
export function stepSummary(r: StepImportResult): string {
  const parts = [tp('Imported {0}: {1} solids in {2}, {3} of them Studio solids.', r.file, String(r.solids), r.units, String(r.made))];
  parts.push(tp('Faces: {0} of {1} read as the file has them.', String(r.faces.read), String(r.faces.total)));
  if (Object.keys(r.faces.approximated).length) parts.push(tp('Drawn approximately: {0}.', list(r.faces.approximated)));
  if (Object.keys(r.faces.skipped).length) parts.push(tp('Left out: {0}.', list(r.faces.skipped)));
  if (r.references) parts.push(tp('{0} kept as references: {1}.', String(r.references), list(r.kept)));
  return [...parts, ...r.notes].join(' ');
}

export async function importStep(): Promise<void> {
  if (!useSession.getState().connected) { notify('Open a project first.'); return; }
  const picked = isDesktop() ? null : await pickFile('STEP model', STEP_EXTENSIONS);
  const path = isDesktop() ? await pickPath('open', undefined, [{ name: 'STEP model', extensions: STEP_EXTENSIONS }]) : picked?.name ?? null;
  if (!path) return;
  const name = path.split(/[\\/]/).pop() ?? path;
  const { ask, choiceField } = await import('../../shell/AskBox');
  const a = await ask(tp('Import {0}', name), [
    choiceField('as', 'As', 'solids', [{ value: 'solids', label: 'Studio solids (editable)' }, { value: 'references', label: 'references' }]),
  ], { message: 'Its solids come in where the file places them, in its own units, on the level in front. A solid Lapin cannot read whole stays a reference.' });
  if (!a) return;
  const storeyId = activeStorey()?.id;
  const source = picked ? { name: picked.name, data: toBase64(picked.bytes) } : { name, path };
  const pose = poseKey();
  const r = await execute('studio.importStep', { ...source, ...(storeyId ? { storeyId } : {}), ...(a.as === 'references' ? { asReferences: true } : {}) }) as StepImportResult | null;
  if (!r) return;
  notify(stepSummary(r));
  fitAfterImport(pose);
}
