/**
 * An element's coverage face by face, on one small line (decision 1695): "exterior side 98 % · interior side 0 % · top face
 * 100 % · touching other elements: end faces, bottom face". Each label its own phrase, so it is translated; the figures not.
 */

import { Fragment } from 'react';
import { faceLabel, faceSummary, formatShare, type FaceCoverage } from './scan';

export function FaceCoverageLine({ faces }: { faces: readonly FaceCoverage[] | undefined }) {
  const { open, hidden } = faceSummary(faces);
  if (open.length === 0 && hidden.length === 0) return null;
  return (
    <span className="small muted scan-faces" data-testid="scan-faces" title="Coverage of each face a scan can reach; faces touching other elements are left out">
      {open.map((f, i) => (
        <Fragment key={f.name}>
          {i > 0 && <span data-no-i18n> · </span>}
          <span data-face={f.name}><span>{faceLabel(f.name)}</span> <span data-no-i18n>{formatShare(f.coverage)}</span></span>
        </Fragment>
      ))}
      {hidden.length > 0 && (
        <>
          {open.length > 0 && <span data-no-i18n> · </span>}
          <span>touching other elements</span><span data-no-i18n>: </span>
          {hidden.map((name, i) => (
            <Fragment key={name}>{i > 0 && <span data-no-i18n>, </span>}<span data-face-hidden={name}>{faceLabel(name)}</span></Fragment>
          ))}
        </>
      )}
    </span>
  );
}
