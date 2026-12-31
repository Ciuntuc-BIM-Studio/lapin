/**
 * A project whose plantings use species from an extension's catalogue that this Lapin does not have (docs/plan-plant-providers.md
 * S5, decision 3453 c): a short notice, once per project and extension, with a way to the extension in the store (the Extensions
 * dialog on its entry). The plants are drawn meanwhile by Lapin's own generator, and the plans, sections and quantities are as
 * they were. Asked only once the extensions' plug-ins have loaded, so an installed one is never reported missing.
 */

import { useMemo, useState, useSyncExternalStore } from 'react';
import { X } from 'lucide-react';
import { useSession } from '../engine/session';
import { useUi } from '../app/store';
import { nodesOfType } from './nodeIndex';
import { phrase } from './prompts';
import { missingProviders, useCatalogues } from '../viewport/plantCatalogues';
import { onPlantProviders, plantProviders } from '../viewport/plantProviders';
import { plantSourceOf } from '../viewport/plantSources';
import { usePluginReport } from '../platform/extensions/plugins';
import { requestExtensionsEntry, requestExtensionsTab } from '../platform/extensions/absent';
import { useExtensions } from '../platform/extensions/runtime';

/** The notices closed in this session, by project and extension. */
const closed = new Set<string>();

let providersVersion = 0;
const subscribeProviders = (cb: () => void) => onPlantProviders((e) => { if (e.type !== 'ready') { providersVersion++; cb(); } });

export function MissingPlantsNotice() {
  const nodes = useSession((s) => s.nodes);
  const project = useSession((s) => s.doc?.path ?? '');
  const done = usePluginReport((s) => s.done);
  const catalogues = useCatalogues((s) => s.list);
  const providers = useSyncExternalStore(subscribeProviders, () => providersVersion);
  const names = useExtensions((s) => s.list);
  const installed = useExtensions((s) => s.installed);
  const [shown, redraw] = useState(0);
  const missing = useMemo(() => {
    if (!done) return [];
    const here = new Set([...catalogues.map((c) => c.id), ...plantProviders()]);
    const species = nodesOfType(nodes, 'LapinPlanting').filter((n) => plantSourceOf(n.type)).map((n) => n.props.species);
    return missingProviders(species, here).filter((id) => !closed.has(`${project}|${id}`));
    // `providers` and `shown`: the registry changed (a provider came or went), a notice was closed.
  }, [nodes, done, catalogues, providers, project, shown]);
  if (!missing.length) return null;
  const id = missing[0];
  // Its name as the store or this computer knows it; else the id's last part (treegen), more readable than the whole id.
  const name = names.find((m) => m.id === id)?.name ?? installed.find((x) => x.id === id)?.name ?? id.split('.').pop() ?? id;
  const close = () => { closed.add(`${project}|${id}`); redraw((n) => n + 1); };
  const open = () => {
    requestExtensionsTab('browse');
    requestExtensionsEntry({ id, search: name });
    useUi.setState({ dialog: 'extensions' });
    close();
  };
  return (
    <div className="notice notice-status notice-plants" role="status" data-testid="missing-plants">
      <span data-no-i18n>{phrase('This project has plants from {name}, which is not installed: Lapin draws them with its own. Plans, sections and quantities are unchanged.', { name })}</span>
      <button type="button" className="btn small" data-action="missing-plants-open" onClick={open}>Get it from the store</button>
      <button type="button" className="icon" title="Close" aria-label="Close" data-action="missing-plants-close" onClick={close}><X size={13} /></button>
    </div>
  );
}
