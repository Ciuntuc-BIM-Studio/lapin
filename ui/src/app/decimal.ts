/**
 * A decimal number typed in a field, in any locale: '.' or ',' is the decimal mark and there are no thousands separators
 * ('0.5', '0,5' and ' 0.5 ' are all 0.5). Null when the text is not a number. Used by the render dialogs' fields, which are
 * text inputs because a number input takes '0.5' as 0.0015 where the locale's decimal mark is a comma.
 */
export function parseDecimal(text: string): number | null {
  const t = text.trim().replace(',', '.');
  if (!/^[+-]?(\d+\.?\d*|\.\d+)$/.test(t)) return null;
  return Number(t);
}
