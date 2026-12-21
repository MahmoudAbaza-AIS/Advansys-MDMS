/** Browser download of a blob or generated text. */
export function downloadBlob(blob: Blob, fileName: string): void {
  const a = document.createElement('a');
  a.href = URL.createObjectURL(blob);
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(a.href), 1000);
}

/** RFC 4180 quoting with the same formula-injection guard as the backend CSV export; UTF-8 BOM for spreadsheets. */
export function csvCell(value: unknown): string {
  let v = value === null || value === undefined ? '' : String(value);
  if (v.length > 0 && '=+-@\t\r'.includes(v[0]!) && Number.isNaN(Number(v))) v = `'${v}`;
  return /[",\r\n]/.test(v) ? `"${v.replace(/"/g, '""')}"` : v;
}

export function toCsv(header: string[], rows: unknown[][]): string {
  return `\uFEFF${[header, ...rows].map((r) => r.map(csvCell).join(',')).join('\r\n')}\r\n`;
}

export function downloadCsv(fileName: string, header: string[], rows: unknown[][]): void {
  downloadBlob(new Blob([toCsv(header, rows)], { type: 'text/csv;charset=utf-8' }), fileName);
}

/** Reads every page of a server-paged list (page size at most 500), stopping at `maxPages`. */
export async function fetchAllPages<T>(
  load: (page: number, size: number) => Promise<{ items: T[]; total: number }>,
  maxPages = 40,
): Promise<{ items: T[]; total: number; complete: boolean }> {
  const size = 500;
  const items: T[] = [];
  let total = 0;
  for (let page = 1; page <= maxPages; page++) {
    const r = await load(page, size);
    total = r.total;
    items.push(...r.items);
    if (items.length >= r.total || r.items.length === 0) return { items, total, complete: true };
  }
  return { items, total, complete: false };
}
