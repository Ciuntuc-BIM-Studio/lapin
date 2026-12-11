import { collectDiagnostics } from '../app/diagnostics';
import { notify } from '../app/store';
import { saveFile } from '../engine/files';
import { buildPerfLog, perfLogName, perfSource } from './perfStats';

/** Save the performance log (perfStats.ts buildPerfLog) as a small JSON file the user attaches to a report. */
export async function exportPerfLog(appVersion: string): Promise<void> {
  const at = new Date();
  const d = await collectDiagnostics();
  const src = perfSource();
  const nav = typeof navigator !== 'undefined' ? (navigator as Navigator & { deviceMemory?: number }) : undefined;
  const log = buildPerfLog({ appVersion, at, diagnostics: d, view: src ? { sampler: src.sampler, context: src.context() } : null, hardwareConcurrency: nav?.hardwareConcurrency, deviceMemoryGb: nav?.deviceMemory });
  const name = await saveFile(new TextEncoder().encode(JSON.stringify(log, null, 2)), perfLogName(at), 'application/json');
  if (name) notify('Performance log saved.');
}
