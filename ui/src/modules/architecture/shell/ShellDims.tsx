/**
 * The shell's temporary dimensions in plan (docs/plan-shell-simple.md item 4, decision 3848): the line selected in Rooms, or the
 * façade selected in Shape, measured to the nearest axis, line or side on each side (dims.ts), drawn as the walls' are
 * (`viewport/TempDimMarks.tsx`). A click on a value types it: the line moves there exactly (a façade is pushed). A knife's
 * dimensions carry a padlock: shut, it keeps that distance for good (the line follows that axis, line or façade); a click opens
 * it. A mouse drag still snaps to the axes and the 10 cm module.
 */

import type { PlanOverlayProps } from '../../../platform/module';
import { t } from '../../../i18n';
import { framePoint } from '../../../viewport/lineDims';
import { Marks, type Shown } from '../../../viewport/TempDimMarks';
import { knifeDims, lineHost, lockOp, setDimOp, sideDims, sideLine, type ShellDim } from './dims';
import type { ShellKnife, ShellRead, ShellSegment, ShellStorey } from './read';

export function ShellDims({ storey, read, knife, side, op, toScreen, scale }: {
  storey: ShellStorey; read: ShellRead; knife?: ShellKnife | null; side?: ShellSegment | null;
  /** The draft's edit (shellOp), one draft step. */
  op: (o: Record<string, unknown>) => Promise<boolean>;
} & Pick<PlanOverlayProps, 'toScreen' | 'scale'>) {
  const host = knife ? lineHost(knife.id, knife.a, knife.b) : side ? lineHost(sideLine(side), side.a, side.b) : null;
  if (!host) return null;
  const dims: ShellDim[] = knife ? knifeDims(knife, storey, read) : side ? sideDims(side, storey, read) : [];
  if (!dims.length) return null;
  const items: Shown[] = dims.map((d) => ({
    key: d.key, row: 0, a: d.a, b: d.b, steps: 1, value: d.value,
    pt: (s, out) => toScreen(framePoint(host, s, d.station + out / scale)),
    data: { to: d.to, ref: d.target.kind, parent: String(d.parent), locked: String(d.locked) },
    valueTitle: knife ? t('Click to type the distance: the line moves there exactly') : t('Click to type the distance: the façade moves there exactly'),
    commit: async (v) => {
      const o = setDimOp(knife ? { knife: knife.id } : { side: side!.id }, d, v, storey.storeyId);
      if (o) await op(o);
    },
    ...(knife ? {
      permanent: () => void op(lockOp(knife, d, storey.storeyId)),
      locked: d.locked,
      lockTitle: d.locked ? t('Kept: this line follows it. Click to let it go') : t('Keep this distance: the line follows it from now on'),
    } : {}),
  }));
  return (
    <g className="temp-dims shell-dims" data-testid="shell-dims" data-host={host.id}>
      <Marks items={items} live />
    </g>
  );
}
