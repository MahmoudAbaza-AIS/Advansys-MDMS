import { getApi } from '@/shared/api/createApi';
import { fetchAllPages } from '@/shared/download';
import type { OutboxDto, UsageTxn } from '@/shared/api/types';

/**
 * Bulk delivery actions through the existing per-item endpoints: queue each CALCULATED transaction
 * (POST /usage/{id}/queue) and retry each FAILED or DEAD outbox row (POST /outbox/{id}/retry).
 */
export interface BulkResult {
  done: number;
  failed: number;
  errors: string[];
}

export async function queueAllCalculated(): Promise<BulkResult> {
  const api = getApi();
  const all = await fetchAllPages<UsageTxn>((page, size) => api.listUsage({ page, size, status: 'CALCULATED' }));
  const result: BulkResult = { done: 0, failed: 0, errors: [] };
  for (const t of all.items.filter((x) => x.status === 'CALCULATED')) {
    try {
      await api.queueUsage(t.id);
      result.done++;
    } catch (e) {
      result.failed++;
      result.errors.push(`${t.txnNo}: ${e instanceof Error ? e.message : String(e)}`);
    }
  }
  return result;
}

export async function retryAllFailedDeliveries(): Promise<BulkResult> {
  const api = getApi();
  const rows: OutboxDto[] = [];
  for (const status of ['FAILED', 'DEAD']) {
    const all = await fetchAllPages<OutboxDto>((page, size) => api.listOutbox({ page, size, status }));
    rows.push(...all.items.filter((o) => o.status === status));
  }
  const result: BulkResult = { done: 0, failed: 0, errors: [] };
  for (const o of rows) {
    try {
      await api.retryOutbox(o.id);
      result.done++;
    } catch (e) {
      result.failed++;
      result.errors.push(`#${o.id}: ${e instanceof Error ? e.message : String(e)}`);
    }
  }
  return result;
}
