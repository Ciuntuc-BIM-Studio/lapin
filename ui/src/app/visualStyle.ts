/** The 3D view's visual styles (report #142): shaded, shaded with edges, X-ray (see-through with edges), wireframe. */

export type VisualStyle = 'shaded' | 'edges' | 'xray' | 'wireframe' | 'hidden';

/** The style View → Visual style goes to next. */
export function nextVisualStyle(s: VisualStyle): VisualStyle {
  const next = s === 'shaded' ? 'edges' : s === 'edges' ? 'xray' : s === 'xray' ? 'wireframe' : s === 'wireframe' ? 'hidden' : 'shaded';
  if (next === 'xray' && s !== 'xray') beforeXray = s;
  return next;
}

/** How opaque an element is drawn in X-ray (the selection stays solid). */
export const XRAY_OPACITY = 0.25;

export const XRAY_NOTICE = 'The 3D view shows every surface see-through, with its edges; the selection stays solid. Transparency per category is in Visibility / Graphics.';

/** The style the view had before X-ray went on (forum topic 551): turning X-ray off returns to it, not always to shaded with edges. */
let beforeXray: Exclude<VisualStyle, 'xray'> = 'edges';

/** What the view's style becomes when X-ray is switched (on over the current style, or off back to the one it was over). */
export function xraySwitched(current: VisualStyle): VisualStyle {
  if (current === 'xray') return beforeXray;
  beforeXray = current;
  return 'xray';
}

/** The words for a style in the Display menu. */
export function styleName(s: VisualStyle): string {
  return s === 'shaded' ? 'shaded' : s === 'edges' ? 'shaded with edges' : s === 'wireframe' ? 'wireframe' : s === 'hidden' ? 'hidden line' : 'X-ray';
}

/** The notice after X-ray is switched: the X-ray one, or the style it went back to. */
export function xrayNotice(next: VisualStyle): string {
  return next === 'xray' ? XRAY_NOTICE : next === 'edges' ? 'The 3D view is back to shaded with edges.' : next === 'shaded' ? 'The 3D view is back to shaded.' : next === 'hidden' ? 'The 3D view is back to hidden line.' : 'The 3D view is back to wireframe.';
}
