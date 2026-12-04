import { describe, expect, it } from 'vitest';
import { parseNamedDimension } from '../../viewport/cad/constraints';
import { namedDimensionSteps } from './partDimension';
import { hiddenWhileEditing, modelShown } from './PartsEditorBar';
import { hashText, pictureKey } from './parts/partPictureModel';
import { useScope } from '../../platform/scope';
import { editorOpenedFor, markEditorOpened, releaseEditor } from './editMode';

const mm = (t: string): number | null => { const n = Number(t.replace(/\s*mm$/, '').replace(',', '.')); return Number.isFinite(n) ? n / 1000 : null; };

describe('a dimension typed as name = value', () => {
  it('reads the name and the value, or the formula', () => {
    expect(parseNamedDimension('Width = 1200', 'distance', mm)).toEqual({ name: 'Width', value: { value: 1.2 } });
    expect(parseNamedDimension('  W=600 mm ', 'distanceX', mm)).toEqual({ name: 'W', value: { value: 0.6 } });
    expect(parseNamedDimension('Half = =Width / 2', 'distance', mm)).toEqual({ name: 'Half', value: { formula: 'Width / 2' } });
    expect(parseNamedDimension('Angle_1 = 45', 'angle', mm)).toEqual({ name: 'Angle_1', value: { value: 45 } });
  });

  it('leaves a plain value, a formula and a bad name to the old reading', () => {
    expect(parseNamedDimension('1200', 'distance', mm)).toBeNull();
    expect(parseNamedDimension('=W / 2', 'distance', mm)).toBeNull();
    expect(parseNamedDimension('2W = 5', 'distance', mm)).toBeNull();
    expect(parseNamedDimension('a b = 5', 'distance', mm)).toBeNull();
    expect(parseNamedDimension('W =', 'distance', mm)).toBeNull();
  });

  it('says what is wrong with the value', () => {
    expect(parseNamedDimension('R = -5', 'radius', mm)).toHaveProperty('error');
    // Words are a formula of the parameters (the engine says when there is no such parameter).
    expect(parseNamedDimension('A = W - 2*Leg', 'distance', mm)).toEqual({ name: 'A', value: { formula: 'W - 2*Leg' } });
  });
});

describe('what a named dimension does', () => {
  const c = { id: 'c1', kind: 'distance' };

  it('makes the parameter when the part has none, then binds the dimension to it', () => {
    const steps = namedDimensionSteps('p', c, { name: 'Width', value: { value: 1.2 } }, [{ key: 'H', kind: 'length' }]);
    expect(steps).toEqual([
      { command: 'studio.addPartParam', args: { partId: 'p', param: { key: 'Width', label: 'Width', kind: 'length', default: 1.2, instance: true, published: true } } },
      { command: 'studio.updateConstraint', args: { id: 'c1', formula: 'Width', driving: true } },
    ]);
  });

  it('makes an angle parameter for an angle, and a derived one for a formula', () => {
    expect(namedDimensionSteps('p', { id: 'c', kind: 'angle' }, { name: 'A', value: { value: 30 } }, [])[0]!.args.param).toMatchObject({ kind: 'angle', default: 30 });
    expect(namedDimensionSteps('p', c, { name: 'Half', value: { formula: 'W / 2' } }, [])[0]!.args.param).toMatchObject({ formula: 'W / 2' });
  });

  it('sets the value of one that exists, and binds to it', () => {
    const steps = namedDimensionSteps('p', c, { name: 'Width', value: { value: 0.9 } }, [{ key: 'Width', kind: 'length' }]);
    expect(steps.map((s) => s.command)).toEqual(['studio.updatePartParam', 'studio.updateConstraint']);
    expect(steps[0]!.args).toEqual({ partId: 'p', key: 'Width', changes: { default: 0.9, formula: null } });
  });
});

describe('the bar over the view', () => {
  it('hides the model for a part opened with no object of its own, unless chosen', () => {
    expect(modelShown(null, true)).toBe(false);
    expect(modelShown(null, false)).toBe(true);
    expect(modelShown(null, undefined)).toBe(true);
    expect(modelShown(true, true)).toBe(true);
    expect(modelShown(false, false)).toBe(false);
  });

  it('hides what the edit scope leaves out', () => {
    expect(hiddenWhileEditing(['a', 'b', 'c'], (id) => id === 'b')).toEqual({ a: { hidden: true }, c: { hidden: true } });
  });
});

describe('the pictures', () => {
  it('are kept by what the definition says', () => {
    expect(hashText('a')).not.toBe(hashText('b'));
    expect(pictureKey('p', { a: 1 })).toBe(pictureKey('p', { a: 1 }));
    expect(pictureKey('p', { a: 1 })).not.toBe(pictureKey('p', { a: 2 }));
    expect(pictureKey('p', { a: 1 })).not.toBe(pictureKey('q', { a: 1 }));
  });
});

describe('handing the part back to the engine', () => {
  it('does so when the edit mode it was opened for is over, once', () => {
    // Without a connection `execute` goes nowhere; what is checked is that the mark is let go.
    markEditorOpened('t1');
    expect(editorOpenedFor()).toBe('t1');
    useScope.setState({ scope: { id: 'part:t1', kind: 'Part', label: 'x', includes: () => true } });
    releaseEditor(useScope.getState().scope);
    expect(editorOpenedFor()).toBe('t1');
    useScope.setState({ scope: null });
    releaseEditor(null);
    expect(editorOpenedFor()).toBeNull();
    releaseEditor(null);
    expect(editorOpenedFor()).toBeNull();
  });
});
