/**
 * Where the 3D view's last right-click landed (forum topic 390): the element, the point and the triangle's normal, so an entry
 * of its menu can act on the face under the cursor (Finish edges… ticks the floor's edge clicked). Kept a minute.
 */

export interface MenuPick { id: string; point: [number, number, number]; normal?: [number, number, number]; at: number }

let last: MenuPick | null = null;

export function setMenuPick(p: Omit<MenuPick, 'at'> | null, now = Date.now()): void {
  last = p ? { ...p, at: now } : null;
}

/** The last right-click's pick on `id`, if it was on it within the last minute. */
export function menuPickOn(id: string, now = Date.now()): MenuPick | null {
  return last && last.id === id && now - last.at < 60_000 ? last : null;
}
