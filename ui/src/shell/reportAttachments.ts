/**
 * Multi-file and multi-screenshot attachments for in-app issue reports (in-app report #317).
 */

export interface ReportAttachment {
  id: string;
  name: string;
  mime: string;
  size: number;
  dataBase64: string;
}

export const MAX_REPORT_ATTACHMENTS = 8;
export const MAX_REPORT_TOTAL_BYTES = 15 * 1024 * 1024; // 15 MB

export function addReportAttachments(
  existing: readonly ReportAttachment[],
  incoming: readonly Omit<ReportAttachment, 'id'>[],
): { items: ReportAttachment[]; rejected: string[] } {
  const items = [...existing];
  const rejected: string[] = [];
  let totalBytes = items.reduce((sum, a) => sum + a.size, 0);

  for (const file of incoming) {
    if (items.length >= MAX_REPORT_ATTACHMENTS) {
      rejected.push(`${file.name}: limit of ${MAX_REPORT_ATTACHMENTS} attachments reached`);
      continue;
    }
    if (totalBytes + file.size > MAX_REPORT_TOTAL_BYTES) {
      rejected.push(`${file.name}: exceeds 15 MB total attachment limit`);
      continue;
    }
    const dup = items.some((a) => a.name === file.name && a.size === file.size);
    if (dup) {
      rejected.push(`${file.name}: already attached`);
      continue;
    }
    items.push({ ...file, id: `att-${items.length + 1}-${file.name}` });
    totalBytes += file.size;
  }

  return { items, rejected };
}

export function removeReportAttachment(
  existing: readonly ReportAttachment[],
  id: string,
): ReportAttachment[] {
  return existing.filter((a) => a.id !== id);
}
