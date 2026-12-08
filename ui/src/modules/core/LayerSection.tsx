/**
 * An element's layer in Properties (decision 1400; in-app idea #232): one of the project's layers, a new one by name, or none.
 * A layer switched off in Draft → Layers hides its elements in every view; the IFC export writes it as an
 * IfcPresentationLayerAssignment. Manage → Layers by IFC class puts elements on their class's layer in one go.
 */

import type { NodeDto } from '../../engine/protocol';
import { execute } from '../../engine/session';
import { promptText } from '../../shell/prompts';
import { useLayers } from '../../viewport/cad/layers';

const NEW = '\u0000new';

export function LayerSection({ node }: { node: NodeDto }) {
  const layers = useLayers();
  const current = typeof node.props.layer === 'string' ? node.props.layer : '';
  const names = layers.map((l) => l.name).filter((n) => n !== '0');
  if (current && !names.includes(current)) names.push(current);
  const pick = async (value: string) => {
    if (value === NEW) {
      const name = await promptText('New layer');
      if (name?.trim()) void execute('layers.set', { ids: [node.id], layer: name.trim() });
      return;
    }
    void execute('layers.set', { ids: [node.id], layer: value || null });
  };
  return (
    <dl className="fields">
      <dt>Layer</dt>
      <dd>
        <select className="cell" value={current} aria-label="Layer" data-testid="element-layer" onChange={(e) => pick(e.target.value)}>
          <option value="">None</option>
          {names.map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
          <option value={NEW}>New layer…</option>
        </select>
      </dd>
    </dl>
  );
}
