/**
 * The keys an extension's plug-in keeps secrets under (`@lapin/sdk` 1.1, readSecret/writeSecret/deleteSecret): `ext:` before
 * the plug-in's own key, which starts with its module id and a colon (`convergeifc:https://cde.example.com`), so an extension's
 * secrets never take the name of the app's own kinds (`speckle:…`). The desktop shell checks the same shape
 * (desktop/src-tauri/src/lib.rs, `secret_key_allowed`). Kept apart from sdk.ts, which pulls the whole app in.
 */

/** A plug-in's key: a module id (lowercase, digits, dots, hyphens), a colon, then something printable; at most 290 characters. */
// eslint-disable-next-line no-control-regex -- the control characters are the point: a key holds none
const KEY = /^[a-z][a-z0-9.-]*:[^\u0000-\u001f\u007f]+$/;

/** The secure store's key for a plug-in's `key`; throws when the key is not of that shape. */
export function secretKeyOf(key: string): string {
  if (typeof key !== 'string' || key.length > 290 || !KEY.test(key)) throw new Error(`"${String(key).slice(0, 40)}" is not a key an extension keeps a secret under (<module id>:<name>).`);
  return `ext:${key}`;
}
