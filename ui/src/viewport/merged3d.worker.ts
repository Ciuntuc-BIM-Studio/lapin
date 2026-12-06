/**
 * The merged drawing's merge, away from the page's thread (merged3d.ts, mergeArrays.ts; decision 1207): a chunk's parts in,
 * its batches' arrays out, transferred.
 */

import { handleMerge, type MergeRequest } from './mergeArrays';

self.onmessage = (e: MessageEvent<MergeRequest>) => {
  const { reply, transfer } = handleMerge(e.data);
  (self as unknown as Worker).postMessage(reply, transfer);
};
