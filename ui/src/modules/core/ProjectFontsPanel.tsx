/**
 * Fonts loaded from any file (decision 1860, GitHub #195), in Manage → Drafting standards → Text: the fonts this project keeps
 * (in its .lapin, so it opens with them anywhere, the browser too) and, on the desktop, the user's own fonts on this computer
 * (for every project). Load font files… takes .ttf, .otf, .ttc and .otc, several at once (a whole family); the engine reads
 * each font's licence and refuses what may not travel, saying why. A text style then names the family as any font.
 */

import { HardDrive, Package, Trash2, Upload } from 'lucide-react';
import { execute, query } from '../../engine/session';
import { toBase64 } from '../../engine/files';
import { notify } from '../../app/store';
import { t as tr } from '../../i18n';

export interface KeptFontRow { id: string; family: string; fileName: string; size?: number | null; families?: string[]; faces?: { style?: string }[] }
export interface LibraryFontRow { fileName: string; family: string; embeddable: boolean; keepable: boolean; styles: string[] }

/** The file kinds a font is loaded from. */
export const FONT_ACCEPT = '.ttf,.otf,.ttc,.otc';

/** A load's answer as one line: what was refused and why (the reasons the engine gave), or null when all came in. */
export function refusedLine(r: unknown): string | null {
  const refused = (r as { refused?: { name: string; reason: string }[] } | null)?.refused ?? [];
  return refused.length ? refused.map((x) => x.reason).join(' ') : null;
}

/** A file's size as the list shows it. */
export const sizeText = (n?: number | null) => (n == null ? '' : n >= 1024 * 1024 ? `${(n / 1024 / 1024).toFixed(1)} MB` : `${Math.max(1, Math.round(n / 1024))} KB`);

/** Font files chosen by the user (several at once), each as {name, data}. */
function chooseFonts(then: (files: { name: string; data: string }[]) => void) {
  const input = document.createElement('input');
  input.type = 'file';
  input.multiple = true;
  input.accept = FONT_ACCEPT;
  input.onchange = async () => {
    const list = [...(input.files ?? [])];
    if (!list.length) return;
    try {
      then(await Promise.all(list.map(async (f) => ({ name: f.name, data: toBase64(new Uint8Array(await f.arrayBuffer())) }))));
    } catch (e) {
      notify(`${tr('The font files could not be read:')} ${e instanceof Error ? e.message : String(e)}`);
    }
  };
  input.click();
}

export function ProjectFontsPanel({ project, library, libraryAvailable, onChanged }: {
  project: KeptFontRow[];
  library: LibraryFontRow[];
  libraryAvailable: boolean;
  /** The font lists asked again (a library change is not a change to the project). */
  onChanged: () => void;
}) {
  const loadIntoProject = () => chooseFonts(async (files) => {
    const r = await execute('fonts.load', { files });
    const line = refusedLine(r);
    if (line) notify(line);
    onChanged();
  });
  const addToLibrary = () => chooseFonts(async (files) => {
    try {
      const r = await query('fonts.libraryAdd', { files });
      const line = refusedLine(r);
      if (line) notify(line);
    } catch (e) {
      notify(e instanceof Error ? e.message : String(e));
    }
    onChanged();
  });
  const removeFromLibrary = async (fileName: string) => {
    try { await query('fonts.libraryRemove', { fileName }); } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
    onChanged();
  };

  return (
    <div className="project-fonts" data-project-fonts>
      <p className="muted small">{FONTS_HELP}</p>
      <div className="row">
        <span className="eyebrow"><Package size={12} /> Fonts kept in this project</span>
        <button type="button" className="btn" data-field="fonts-load" title="Load .ttf, .otf, .ttc or .otc files into the project (several at once: a whole family); the project then opens with them on any computer and in the browser" onClick={loadIntoProject}>
          <Upload size={14} />Load font files…
        </button>
      </div>
      {project.length === 0 ? <p className="muted small">None yet.</p> : (
        <ul className="plain" data-field="fonts-project">
          {project.map((f) => (
            <li key={f.id} className="row">
              <span data-no-i18n>{f.family}</span>
              <span className="muted small" data-no-i18n>{(f.faces ?? []).map((x) => x.style).filter(Boolean).join(', ')} · {f.fileName} {sizeText(f.size)}</span>
              <button type="button" className="icon-btn" title="Remove the font from the project: texts in it print in Lapin Sans (or in the font installed on this computer)" aria-label="Remove the font from the project: texts in it print in Lapin Sans (or in the font installed on this computer)" onClick={() => void execute('fonts.remove', { id: f.id })}><Trash2 size={13} /></button>
            </li>
          ))}
        </ul>
      )}
      {libraryAvailable && <>
        <div className="row">
          <span className="eyebrow"><HardDrive size={12} /> My fonts on this computer</span>
          <button type="button" className="btn" data-field="fonts-library-add" title="Keep font files in your own fonts folder, for every project on this computer; fonts licensed for preview and print only go here" onClick={addToLibrary}>
            <Upload size={14} />Add to my fonts…
          </button>
        </div>
        {library.length === 0 ? <p className="muted small">None yet.</p> : (
          <ul className="plain" data-field="fonts-library">
            {library.map((f) => (
              <li key={f.fileName} className="row">
                <span data-no-i18n>{f.family}</span>
                <span className="muted small" data-no-i18n>{f.styles.join(', ')} · {f.fileName}</span>
                {f.keepable && <button type="button" className="mini" title="Keep this font in the project too, so it travels with it" onClick={() => void execute('fonts.keep', { family: f.family }).then(onChanged)}>Keep in project</button>}
                <button type="button" className="icon-btn" title="Remove the file from your fonts on this computer" aria-label="Remove the file from your fonts on this computer" onClick={() => void removeFromLibrary(f.fileName)}><Trash2 size={13} /></button>
              </li>
            ))}
          </ul>
        )}
      </>}
    </div>
  );
}

export const FONTS_HELP = 'Load your own fonts from any file. A font kept in the project travels in its file, so the drawings measure and print the same on every computer and in the browser; its licence must allow it (fonts licensed for preview and print only stay in your fonts on this computer).';
