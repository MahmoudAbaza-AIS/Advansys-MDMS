import type { Router } from 'vue-router';
import { hasDialog, useDialogs } from './dialogs';

/**
 * Opens a detail dialog on the stack when that kind is registered; otherwise navigates to the module list
 * filtered to the record (screens of later groups register their dialogs as they land).
 */
export function openDetail(router: Router, kind: string, key: string, title: string, fallback: { path: string; query: Record<string, string> }): void {
  if (hasDialog(kind)) useDialogs().open(kind, key, title);
  else {
    useDialogs().closeAll();
    void router.push(fallback);
  }
}

export const openMeter = (router: Router, meterNo: string) => openDetail(router, 'meter', meterNo, meterNo, { path: '/master/meters', query: { q: meterNo } });
export const openServicePoint = (router: Router, spNo: string) =>
  openDetail(router, 'service-point', spNo, spNo, { path: '/master/service-points', query: { q: spNo } });
export const openMeasurement = (router: Router, mcId: number, date: string, title: string, meterNo: string) =>
  openDetail(router, 'measurement', `${mcId}|${date}`, title, { path: '/measurements', query: { q: meterNo, date } });
export const openException = (router: Router, exceptionNo: string) =>
  openDetail(router, 'exception', exceptionNo, exceptionNo, { path: '/exceptions', query: { q: exceptionNo } });
export const openUsage = (router: Router, txnNo: string) => openDetail(router, 'usage', txnNo, txnNo, { path: '/usage', query: { q: txnNo } });
