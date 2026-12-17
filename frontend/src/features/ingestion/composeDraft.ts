import { shallowRef } from 'vue';
import type { ManualMessage } from '@/shared/api/types';

/** Message handed from "Correct and resend" to the Compose tab. */
export const composeDraft = shallowRef<ManualMessage | null>(null);

export function setComposeDraft(message: ManualMessage): void {
  composeDraft.value = message;
}

/**
 * Parses an upload like the prototype (parseUpload): JSON (object or array) or CSV with header
 * msg_id, meter_id, date, channel, uom and either values (separated by ;) or reading. Rows with the same msg_id form one message.
 */
export function parseUpload(text: string): ManualMessage[] {
  const txt = text.trim();
  if (!txt) throw new Error('Nothing to process');
  if (txt.startsWith('{') || txt.startsWith('[')) {
    const o = JSON.parse(txt) as ManualMessage | ManualMessage[];
    return Array.isArray(o) ? o : [o];
  }
  const lines = txt.split(/\r?\n/).filter((l) => l.trim());
  const header = (lines.shift() ?? '').split(',').map((s) => s.trim().toLowerCase());
  const missing = ['msg_id', 'meter_id', 'date', 'channel', 'uom'].filter((n) => !header.includes(n));
  if (missing.length) throw new Error(`CSV header missing: ${missing.join(', ')}`);
  const ix = (n: string) => header.indexOf(n);
  const messages = new Map<string, ManualMessage>();
  for (const line of lines) {
    const c = line.split(',');
    const id = c[ix('msg_id')] ?? '';
    const m = messages.get(id) ?? { msgId: id, meterId: c[ix('meter_id')] ?? '', date: c[ix('date')] ?? '', channels: [] };
    messages.set(id, m);
    const values = ix('values') >= 0 ? (c[ix('values')] ?? '').trim() : '';
    if (values) {
      m.channels.push({ code: c[ix('channel')] ?? '', uom: c[ix('uom')] ?? '', values: values.split(';').map((v) => (v.trim() === '' ? null : Number.isNaN(Number(v)) ? v : Number(v))) });
    } else {
      const reading = ix('reading') >= 0 ? (c[ix('reading')] ?? '').trim() : '';
      m.channels.push({ code: c[ix('channel')] ?? '', uom: c[ix('uom')] ?? '', reading: reading === '' ? null : Number(reading) });
    }
  }
  return [...messages.values()];
}

/** Template files (prototype "templates"): one meter-day for yesterday. */
export function csvTemplate(meterNo: string, date: string): string {
  const values = Array.from({ length: 96 }, () => '0.25').join(';');
  return `msg_id,meter_id,date,channel,uom,values,reading\nFILE-${meterNo}-${date},${meterNo},${date},E_AI,kWh,${values},\nFILE-${meterNo}-${date},${meterNo},${date},E_AI_REG,kWh,,1000.000\n`;
}

export function jsonTemplate(meterNo: string, date: string): string {
  const msg: ManualMessage = {
    msgId: `FILE-${meterNo}-${date}`,
    meterId: meterNo,
    date,
    channels: [
      { code: 'E_AI', uom: 'kWh', values: Array.from({ length: 96 }, () => 0.25) },
      { code: 'E_AI_REG', uom: 'kWh', reading: 1000 },
    ],
  };
  return JSON.stringify([msg], null, 2);
}
